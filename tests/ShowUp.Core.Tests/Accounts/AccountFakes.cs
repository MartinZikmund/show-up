using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization.Metadata;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using MZikmund.Toolkit.WinUI.Services;
using ShowUp.Core.Accounts;
using ShowUp.Core.Messages;
using ShowUp.Core.Storage;
using ShowUp.Core.Supabase;
using ShowUp.Core.Sync;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Tests.Entitlements;
using ShowUp.Core.Tests.Tracking;
using ShowUp.Core.Tests.ViewModels;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Dialogs;

namespace ShowUp.Core.Tests.Accounts;

/// <summary>Code "123456" signs in; the user id is derived from the email, so the same email is the same account.</summary>
internal sealed class FakeSupabaseAuth : ISupabaseAuth
{
    public const string GoodCode = "123456";

    public Session? Current { get; private set; }

    public string? EndReason { get; private set; }

    public Session? Saved { get; set; }

    public SupabaseException? SendError { get; set; }

    public List<string> CodesSentTo { get; } = [];

    public event EventHandler<Session?>? SessionChanged;

    public static string UserIdOf(string email) => $"user-{email.ToLowerInvariant()}";

    public Task RestoreAsync(CancellationToken ct = default)
    {
        Current = Saved;
        return Task.CompletedTask;
    }

    public Task SendCodeAsync(string email, CancellationToken ct = default)
    {
        if (SendError is not null)
        {
            throw SendError;
        }

        CodesSentTo.Add(email);
        return Task.CompletedTask;
    }

    public Task<Session> VerifyCodeAsync(string email, string code, CancellationToken ct = default)
    {
        if (code != GoodCode)
        {
            throw new SupabaseException(SupabaseErrorKind.InvalidCode, "Token has expired or is invalid", 403, "otp_expired");
        }

        Session session = new("access", "refresh", DateTimeOffset.MaxValue, UserIdOf(email), email);
        Current = session;
        EndReason = null;
        SessionChanged?.Invoke(this, session);
        return Task.FromResult(session);
    }

    public Task<Session?> RefreshAsync(CancellationToken ct = default) => Task.FromResult(Current);

    public Exception? SignOutError { get; set; }

    public Task SignOutAsync(CancellationToken ct = default)
    {
        if (SignOutError is not null)
        {
            throw SignOutError;
        }

        Current = null;
        EndReason = null;
        SessionChanged?.Invoke(this, null);
        return Task.CompletedTask;
    }

    public int ForgetCalls { get; private set; }

    public Task ForgetSessionAsync(CancellationToken ct = default)
    {
        ForgetCalls++;
        Current = null;
        EndReason = null;
        SessionChanged?.Invoke(this, null);
        return Task.CompletedTask;
    }

    /// <summary>What a refresh token the server revoked does: signed out without anyone asking.</summary>
    public void ForceSignOut(string? reason = "refresh_token_not_found")
    {
        Current = null;
        EndReason = reason;
        SessionChanged?.Invoke(this, null);
    }

    /// <summary>A refresh the server accepted: proof the account still exists.</summary>
    public void Refreshed()
    {
        Current = Current! with { AccessToken = "access-2" };
        SessionChanged?.Invoke(this, Current);
    }

    public Task<string?> GetAccessTokenAsync(CancellationToken ct = default) => Task.FromResult(Current?.AccessToken);

    public Task<string?> RefreshAfterRejectionAsync(string rejectedToken, CancellationToken ct = default) => Task.FromResult(Current?.AccessToken);
}

/// <summary>Only the RPC the account flow makes; sync isn't part of these tests.</summary>
internal sealed class FakeAccountRest : ISupabaseRest
{
    public List<string> Calls { get; } = [];

    public Exception? CallError { get; set; }

    /// <summary>The server commits the call, then <see cref="CallError"/> or <see cref="Hang"/> decide what the app hears.</summary>
    public bool CommitsBeforeFailing { get; set; }

    /// <summary>A response that never arrives (the app is killed while waiting).</summary>
    public TaskCompletionSource? Hang { get; set; }

    public List<string> Committed { get; } = [];

    public Task CallAsync(string function, CancellationToken ct = default)
    {
        Calls.Add(function);
        if (CommitsBeforeFailing || (CallError is null && Hang is null))
        {
            Committed.Add(function);
        }

        if (Hang is not null)
        {
            return Hang.Task;
        }

        return CallError is not null ? Task.FromException(CallError) : Task.CompletedTask;
    }

    public Task<IReadOnlyList<T>> UpsertAsync<T>(string table, IReadOnlyList<T> rows, JsonTypeInfo<T> typeInfo, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<T>> SelectPageAsync<T>(string table, DateTimeOffset? cursor, Guid? lastId, int limit, JsonTypeInfo<T> typeInfo, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<T>> SelectAsync<T>(string table, string? filter, string order, int offset, int limit, JsonTypeInfo<T> typeInfo, CancellationToken ct = default) =>
        throw new NotSupportedException();
}

internal static class AccountTestFactory
{
    public static AccountService CreateService(
        ISupabaseAuth? auth = null,
        ILocalDataClaim? claim = null,
        IEntitlementService? entitlements = null,
        UserScope? scope = null,
        ISupabaseRest? rest = null,
        IPreferences? preferences = null)
    {
        WeakReferenceMessenger messenger = new();
        FakeCatalogService catalog = new();
        var enrollments = TestEnrollments.Create(new FakeTrackingRepository(TimeProvider.System), catalog, messenger);
        return new(
            auth ?? new FakeSupabaseAuth(),
            rest ?? new FakeAccountRest(),
            scope ?? new UserScope(),
            entitlements ?? new FakeEntitlementService(),
            claim ?? new NoProgressClaim(),
            preferences ?? new MemoryPreferences(),
            new SyncedPersonalization(new FakeSyncedSettings(), new MemoryPreferences(), messenger, NullLogger<SyncedPersonalization>.Instance),
            new DataChangeAnnouncer(enrollments, catalog, messenger),
            TimeProvider.System,
            NullLogger<AccountService>.Instance,
            () => true);
    }

    public static AccountViewModel CreateViewModel(
        AccountService? account = null,
        ISyncStatus? sync = null,
        IConfirmationDialogService? confirmation = null,
        TimeProvider? time = null) =>
        new(account ?? CreateService(), sync ?? new FakeSyncStatus(), confirmation ?? new FakeConfirmationDialogService(), new FakeStringLocalizer(), time ?? TimeProvider.System, NullLogger<AccountViewModel>.Instance);

    private sealed class NoProgressClaim : ILocalDataClaim
    {
        public Task<AnonymousProgress> GetAnonymousProgressAsync() => Task.FromResult(new AnonymousProgress(0, 0, 0));

        public Task<int> ClaimAsync(string userId) => Task.FromResult(0);

        public Task<int> DeleteAccountRowsAsync(string userId) => Task.FromResult(0);
    }
}

internal sealed class FakeSyncStatus : ISyncStatus
{
    public bool HasUnsynced { get; set; }

    public SyncState State { get; set; } = SyncState.Idle;

    public DateTimeOffset? LastSyncedAt { get; set; }

    public int SyncNowCalls { get; private set; }

    /// <summary>What "Sync now" leaves behind: true when everything went up.</summary>
    public bool SyncNowSucceeds { get; set; } = true;

    public event EventHandler? Changed;

    public Task<bool> HasUnsyncedChangesAsync() => Task.FromResult(HasUnsynced);

    public Task SyncNowAsync()
    {
        SyncNowCalls++;
        if (SyncNowSucceeds)
        {
            HasUnsynced = false;
            LastSyncedAt = DateTimeOffset.UnixEpoch;
        }

        State = SyncNowSucceeds ? SyncState.Idle : SyncState.Offline;
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public void Raise(SyncState state, DateTimeOffset? lastSyncedAt = null)
    {
        State = state;
        LastSyncedAt = lastSyncedAt;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

internal sealed class MemoryPreferences : IPreferences
{
    public Dictionary<string, object> Values { get; } = [];

    public T Get<T>(string key, T defaultValue) => Values.TryGetValue(key, out var v) ? (T)v : defaultValue;

    public bool TryGet<T>(string key, [MaybeNullWhen(false)] out T value)
    {
        if (Values.TryGetValue(key, out var v))
        {
            value = (T)v;
            return true;
        }

        value = default;
        return false;
    }

    public void Set<T>(string key, T? value) => Values[key] = value!;

    public T GetComplex<T>(string key, T defaultValue) => Get(key, defaultValue);

    public bool TryGetComplex<T>(string key, [MaybeNullWhen(false)] out T value) => TryGet(key, out value);

    public void SetComplex<T>(string key, T? value) => Set(key, value);

    public bool ContainsKey(string key) => Values.ContainsKey(key);

    public void Remove(string key) => Values.Remove(key);

    public void Clear() => Values.Clear();
}
