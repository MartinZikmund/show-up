namespace ShowUp.Core.Storage;

public sealed class SqliteSyncedSettings(ShowUpDatabase db, TimeProvider time, IUserScope user, IDeviceIdProvider device)
    : SqliteRepositoryBase(db, time, user, device), ISyncedSettings
{
    /// <summary>The version a seeded default carries.</summary>
    public static readonly DateTimeOffset SeedStamp = DateTimeOffset.UnixEpoch;

    public async Task<string?> GetAsync(string key)
    {
        string subject = SettingKeyOf(key);
        var connection = await ConnectAsync();
        var rows = await QueryAsync<SyncedSettingEntity>(connection, s => s.SubjectKey == subject);
        return NewestFirst(rows).FirstOrDefault()?.Value;
    }

    public async Task<IReadOnlyDictionary<string, string>> GetByPrefixAsync(string prefix)
    {
        var connection = await ConnectAsync();
        // StartsWith becomes LIKE in SQL, where % and _ in the prefix are wildcards; match the prefix in memory instead.
        var rows = await QueryAsync<SyncedSettingEntity>(connection, s => s.SubjectKey.StartsWith("k:"));
        return rows
            .Where(s => s.Key.StartsWith(prefix, StringComparison.Ordinal))
            .GroupBy(s => s.Key)
            .ToDictionary(g => g.Key, g => NewestFirst(g).First().Value);
    }

    public async Task SetAsync(string key, string value)
    {
        var connection = await ConnectAsync();
        await connection.RunInTransactionAsync(c => SetSetting(c, key, value));
    }

    public async Task SeedAsync(string key, string value)
    {
        string subject = SettingKeyOf(key);
        var connection = await ConnectAsync();
        await connection.RunInTransactionAsync(c =>
        {
            if (Query<SyncedSettingEntity>(c, s => s.SubjectKey == subject).Count > 0)
            {
                return;
            }

            var seed = Stamp(new SyncedSettingEntity { SubjectKey = subject, Key = key, Value = value });
            seed.CreatedAt = SeedStamp;
            seed.UpdatedAt = SeedStamp;
            Insert(c, seed);
        });
    }
}
