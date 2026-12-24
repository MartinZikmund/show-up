namespace ShowUp.Core.Sync;

/// <summary>How fresh this device's copy of the account's data is, for decisions another device's rows could change.</summary>
public interface ISyncFreshness
{
    /// <summary>This device syncs with an account, so another device may hold rows it hasn't pulled yet.</summary>
    bool Applies { get; }

    /// <summary>When the last successful sync pass started: everything pushed before it is here. Null before the first.</summary>
    DateTimeOffset? LastPassStartedAt { get; }
}

/// <summary>
/// Resolves the real <see cref="ISyncFreshness"/> on first use, so a service that needs it can be built before sync is
/// (sync's own graph reaches back to the enrollments through <c>DataChangeAnnouncer</c>).
/// </summary>
public sealed class DeferredSyncFreshness(Func<ISyncFreshness> resolve) : ISyncFreshness
{
    private readonly Lazy<ISyncFreshness> _inner = new(resolve);

    public bool Applies => _inner.Value.Applies;

    public DateTimeOffset? LastPassStartedAt => _inner.Value.LastPassStartedAt;
}
