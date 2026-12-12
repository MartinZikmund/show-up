namespace ShowUp.Core.Sync;

/// <summary>How fresh this device's copy of the account's data is, for decisions another device's rows could change.</summary>
public interface ISyncFreshness
{
    /// <summary>This device syncs with an account, so another device may hold rows it hasn't pulled yet.</summary>
    bool Applies { get; }

    /// <summary>When the last successful sync pass started: everything pushed before it is here. Null before the first.</summary>
    DateTimeOffset? LastPassStartedAt { get; }
}
