using Microsoft.Extensions.Logging;
using MZikmund.Toolkit.WinUI.Services;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Messages;
using ShowUp.Core.Storage;
using ShowUp.Core.Supabase;

namespace ShowUp.Core.Accounts;

/// <summary>
/// Signing in and out, and what follows: the repositories' user scope, the store's user and one <see cref="DataChangedMessage"/>.
/// A sign-in on a device with signed-out progress offers to bring it into the account; accounts never see each other's rows.
/// </summary>
public sealed class AccountService
{
    /// <summary>A store that doesn't answer must not hold the switch (and the UI) hostage.</summary>
    public static readonly TimeSpan StoreUserTimeout = TimeSpan.FromSeconds(10);

    /// <summary>The server function that deletes the caller's account; supabase/migrations, docs/accounts.md.</summary>
    public const string DeleteAccountFunction = "delete_my_account";

    /// <summary>Accounts deleted (or maybe deleted) on the server whose local rows still have to go.</summary>
    public const string PendingPurgeKey = "AccountPendingPurge";

    private readonly ISupabaseAuth _auth;
    private readonly ISupabaseRest _rest;
    private readonly UserScope _scope;
    private readonly IEntitlementService _entitlements;
    private readonly ILocalDataClaim _claim;
    private readonly IPreferences _preferences;
    private readonly SyncedPersonalization _personalization;
    private readonly DataChangeAnnouncer _announcer;
    private readonly TimeProvider _time;
    private readonly ILogger<AccountService> _logger;
    private readonly Func<bool> _isAvailable;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;
    private readonly SemaphoreSlim _switchGate = new(1, 1);
    private readonly Lock _purgeGate = new();
    private int _interactive;
    private string? _deleting;

    public AccountService(
        ISupabaseAuth auth,
        ISupabaseRest rest,
        UserScope scope,
        IEntitlementService entitlements,
        ILocalDataClaim claim,
        IPreferences preferences,
        SyncedPersonalization personalization,
        DataChangeAnnouncer announcer,
        TimeProvider time,
        ILogger<AccountService> logger,
        Func<bool> isAvailable)
    {
        _auth = auth;
        _rest = rest;
        _scope = scope;
        _entitlements = entitlements;
        _claim = claim;
        _preferences = preferences;
        _personalization = personalization;
        _announcer = announcer;
        _time = time;
        _logger = logger;
        _isAvailable = isAvailable;
        _auth.SessionChanged += OnSessionChanged;
    }

    /// <summary>False when this build has no account server (no Supabase project configured).</summary>
    public bool IsAvailable => _isAvailable();

    public Session? Current => _auth.Current;

    /// <summary>The server ended the session (e.g. a revoked refresh token): the card says "sign in again" until the next sign-in or <see cref="DismissSessionEnded"/>.</summary>
    public bool SessionEnded { get; private set; }

    public void DismissSessionEnded()
    {
        SessionEnded = false;
        Raise(() => Changed?.Invoke(this, EventArgs.Empty));
    }

    /// <summary>Signed in or out, on the thread that built this service when it had one.</summary>
    public event EventHandler? Changed;

    /// <summary>Picks the saved session back up before the first page loads. No network, no message: nothing has loaded yet.</summary>
    public async Task RestoreAsync()
    {
        await _auth.RestoreAsync();
        if (_auth.Current is { } session && _scope.Set(session.UserId))
        {
            await SetStoreUserAsync(session.UserId);
        }

        // A delete the app was killed in the middle of.
        await PurgePendingAsync();
    }

    public Task SendCodeAsync(string email) => _auth.SendCodeAsync(email.Trim());

    /// <param name="confirmClaim">Asked when this device has signed-out progress: true brings it into the account.</param>
    public async Task SignInAsync(string email, string code, Func<AnonymousProgress, Task<bool>> confirmClaim)
    {
        Interlocked.Increment(ref _interactive);
        try
        {
            var session = await _auth.VerifyCodeAsync(email.Trim(), code);
            try
            {
                await OfferClaimAsync(session.UserId, confirmClaim);
            }
            catch (Exception ex)
            {
                // All or nothing: signed out again, so the next attempt asks again. The claim's failure is the one to report.
                try
                {
                    await _auth.SignOutAsync();
                }
                catch (Exception signOut)
                {
                    _logger.LogWarning(signOut, "Undoing the sign-in after a failed claim failed too.");
                }

                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(ex);
            }

            // The session, not the one verified: a revocation meanwhile already ended it.
            await SwitchToAsync(_auth.Current?.UserId);
        }
        finally
        {
            await EndInteractiveAsync();
        }
    }

    /// <summary>Keeps every local row; the signed-out view comes back.</summary>
    public async Task SignOutAsync()
    {
        Interlocked.Increment(ref _interactive);
        try
        {
            await _auth.SignOutAsync();
            await SwitchToAsync(null);
        }
        finally
        {
            await EndInteractiveAsync();
        }
    }

    /// <summary>
    /// Deletes the account on the server (every synced row goes with it), then this account's rows on this device; the
    /// signed-out rows stay. If the server call fails, nothing local is touched and the error is thrown.
    /// </summary>
    /// <remarks>
    /// The purge is recorded before the server call, so a kill or a lost response can't leave the rows behind: it runs
    /// at the next start, or once the dead session ends. Cleared when the server answers with an error, or when a later
    /// refresh proves the account still exists.
    /// </remarks>
    public async Task DeleteAccountAsync()
    {
        Interlocked.Increment(ref _interactive);
        try
        {
            var userId = _auth.Current?.UserId
                ?? throw new SupabaseException(SupabaseErrorKind.NotSignedIn, "Sign in to delete the account.");
            Volatile.Write(ref _deleting, userId);
            MarkPurge(userId);
            try
            {
                await _rest.CallAsync(DeleteAccountFunction);
            }
            catch (SupabaseException ex) when (ex.StatusCode is { } status && status is not (502 or 503 or 504))
            {
                // The server answered, so the transaction rolled back: the account is still there.
                UnmarkPurge(userId);
                throw;
            }
            finally
            {
                Volatile.Write(ref _deleting, null);
            }

            _logger.LogInformation("The account was deleted on the server.");

            // No network logout: the session died with the account.
            await _auth.ForgetSessionAsync();
            // The switch flushes pending settings into the account first, then purges it.
            await SwitchToAsync(null);
        }
        finally
        {
            await EndInteractiveAsync();
        }
    }

    private async Task OfferClaimAsync(string userId, Func<AnonymousProgress, Task<bool>> confirmClaim)
    {
        var progress = await _claim.GetAnonymousProgressAsync();
        if (progress.IsEmpty || !await confirmClaim(progress))
        {
            return;
        }

        var claimed = await _claim.ClaimAsync(userId);
        _logger.LogInformation("Claimed {Count} signed-out rows for the account.", claimed);
    }

    private async Task SwitchToAsync(string? userId)
    {
        await _switchGate.WaitAsync();
        try
        {
            if (userId is not null)
            {
                SessionEnded = false;
            }

            if (_scope.CurrentUserId != userId)
            {
                // Pending writes belong to the account that made them.
                await _personalization.FlushAsync();
                _scope.Set(userId);
                // Together with the scope: a read or write meanwhile must not use the previous account's cached rows.
                _announcer.InvalidateCaches();
                try
                {
                    await SetStoreUserAsync(userId);
                }
                finally
                {
                    _announcer.Announce();
                }

                await PurgePendingAsync();
            }
        }
        finally
        {
            _switchGate.Release();
        }

        Raise(() => Changed?.Invoke(this, EventArgs.Empty));
    }

    // Every account marked for purge but the signed-in one. A failure is logged and retried at the next switch or start.
    private async Task PurgePendingAsync()
    {
        foreach (var userId in PendingPurges())
        {
            if (userId == _scope.CurrentUserId)
            {
                continue;
            }

            try
            {
                var deleted = await _claim.DeleteAccountRowsAsync(userId);
                UnmarkPurge(userId);
                _logger.LogInformation("Deleted {Count} local rows of a deleted account.", deleted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Deleting the local rows of a deleted account failed; retrying later.");
            }
        }
    }

    private string[] PendingPurges()
    {
        lock (_purgeGate)
        {
            return ReadPurges();
        }
    }

    private string[] ReadPurges() => _preferences.Get(PendingPurgeKey, "").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private void MarkPurge(string userId)
    {
        lock (_purgeGate)
        {
            var pending = ReadPurges();
            if (!pending.Contains(userId))
            {
                _preferences.Set(PendingPurgeKey, string.Join('\n', pending.Append(userId)));
            }
        }
    }

    private void UnmarkPurge(string userId)
    {
        lock (_purgeGate)
        {
            var pending = ReadPurges();
            if (!pending.Contains(userId))
            {
                return;
            }

            var rest = pending.Where(id => id != userId).ToArray();
            if (rest.Length == 0)
            {
                _preferences.Remove(PendingPurgeKey);
            }
            else
            {
                _preferences.Set(PendingPurgeKey, string.Join('\n', rest));
            }
        }
    }

    private async Task SetStoreUserAsync(string? userId)
    {
        try
        {
            await _entitlements.SetUserAsync(userId).WaitAsync(StoreUserTimeout, _time);
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("The store didn't take the new user within {Timeout}; carrying on.", StoreUserTimeout);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The store failed to take the new user; carrying on.");
        }
    }

    // A session change that arrived during our own sign-in or sign-out (e.g. a revocation) is applied once it's done.
    private async Task EndInteractiveAsync()
    {
        if (Interlocked.Decrement(ref _interactive) == 0 && _auth.Current?.UserId != _scope.CurrentUserId)
        {
            await SwitchToAsync(_auth.Current?.UserId);
        }
    }

    // Our own sign-in and sign-out switch themselves; this catches the rest, e.g. a refresh token the server revoked.
    private void OnSessionChanged(object? sender, Session? session)
    {
        // A refresh the server accepted: the account exists, whatever a lost delete response left behind.
        if (session is not null && session.UserId != Volatile.Read(ref _deleting))
        {
            UnmarkPurge(session.UserId);
        }

        // Deleted elsewhere (another device, or a delete whose response never arrived): its rows go too.
        if (session is null && _auth.EndReason == "user_not_found" && _scope.CurrentUserId is { } gone)
        {
            MarkPurge(gone);
        }

        if (Volatile.Read(ref _interactive) > 0)
        {
            return;
        }

        if (session is null && _scope.CurrentUserId is not null)
        {
            SessionEnded = true;
        }

        Raise(async () =>
        {
            try
            {
                await SwitchToAsync(_auth.Current?.UserId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Switching the account after a session change failed.");
            }
        });
    }

    private void Raise(Action action)
    {
        if (_context is null || _context == SynchronizationContext.Current)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }
}
