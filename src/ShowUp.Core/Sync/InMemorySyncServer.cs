using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using ShowUp.Core.Storage;
using ShowUp.Core.Supabase;

namespace ShowUp.Core.Sync;

/// <summary>
/// The user tables of docs/supabase.md in memory, for tests and the debug build's simulated sign-in: row level security by
/// user, <c>keep_newest_row</c> (an older <c>updated_at</c> keeps the stored row but still bumps <c>server_updated_at</c>),
/// <c>server_updated_at</c> = the transaction's start time in whole microseconds, keyset paging by <c>(server_updated_at, id)</c>.
/// </summary>
public sealed class InMemorySyncServer(TimeProvider clock)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Dictionary<Guid, Stored>> _tables = [];

    /// <param name="transactionStart">A transaction that began then and commits now (late commit); null starts it now.</param>
    public ISupabaseRest ClientFor(Func<string?> userId, Func<DateTimeOffset>? transactionStart = null) =>
        new Client(this, userId, transactionStart);

    /// <summary>Every stored row of a table, any user, as the server holds it.</summary>
    public IReadOnlyList<JsonObject> Rows(string table)
    {
        lock (_gate)
        {
            return _tables.TryGetValue(table, out var rows) ? [.. rows.Values.Select(r => (JsonObject)r.Json.DeepClone())] : [];
        }
    }

    private IReadOnlyList<T> Upsert<T>(string table, string? userId, IReadOnlyList<T> rows, JsonTypeInfo<T> typeInfo, DateTimeOffset at)
    {
        string uid = userId ?? throw new SupabaseException(SupabaseErrorKind.NotSignedIn, "Sign in to sync.");
        List<JsonObject> incoming = [.. rows.Select(r => JsonSerializer.SerializeToNode(r, typeInfo)!.AsObject())];
        if (incoming.Select(r => string.Join(',', r.Select(p => p.Key).Order(StringComparer.Ordinal))).Distinct().Count() > 1)
        {
            throw new SupabaseException(SupabaseErrorKind.Validation, "All object keys must match.", 400, "PGRST102");
        }

        // The check constraints of the server migrations that the client could break.
        foreach (var row in incoming)
        {
            if (Violates(table, row) is { } constraint)
            {
                throw new SupabaseException(SupabaseErrorKind.Validation, $"new row violates check constraint \"{constraint}\"", 400, "23514");
            }
        }

        lock (_gate)
        {
            var stored = Table(table);
            // RLS fails the whole statement: nothing of the batch is written.
            foreach (var row in incoming)
            {
                Guid id = row["id"]!.GetValue<Guid>();
                if (row["user_id"]?.GetValue<string>() != uid || (stored.TryGetValue(id, out var existing) && existing.UserId != uid))
                {
                    throw new SupabaseException(SupabaseErrorKind.Forbidden, "new row violates row-level security policy", 403, "42501");
                }
            }

            string stamp = MicrosecondTimestampConverter.Format(at);
            List<T> result = [];
            foreach (var row in incoming)
            {
                Guid id = row["id"]!.GetValue<Guid>();
                DateTimeOffset updatedAt = UpdatedAt(row);
                if (stored.TryGetValue(id, out var existing) && updatedAt < existing.UpdatedAt)
                {
                    existing = existing with { ServerUpdatedAt = at };
                }
                else
                {
                    existing = new(row, uid, updatedAt, at);
                }

                existing.Json["server_updated_at"] = stamp;
                stored[id] = existing;
                result.Add(existing.Json.Deserialize(typeInfo)!);
            }

            return result;
        }
    }

    private IReadOnlyList<T> Select<T>(string table, string? userId, DateTimeOffset? cursor, Guid? lastId, int limit, JsonTypeInfo<T> typeInfo)
    {
        string uid = userId ?? throw new SupabaseException(SupabaseErrorKind.NotSignedIn, "Sign in to sync.");
        lock (_gate)
        {
            var from = cursor is { } c ? Timestamps.Truncate(c) : (DateTimeOffset?)null;
            string? after = lastId?.ToString("D");
            return
            [
                .. Table(table).Values
                    .Where(r => r.UserId == uid)
                    .Where(r => from is not { } f
                        || (after is null ? r.ServerUpdatedAt >= f : r.ServerUpdatedAt > f || (r.ServerUpdatedAt == f && string.CompareOrdinal(r.IdText, after) > 0)))
                    .OrderBy(r => r.ServerUpdatedAt)
                    .ThenBy(r => r.IdText, StringComparer.Ordinal)
                    .Take(limit)
                    .Select(r => r.Json.Deserialize(typeInfo)!),
            ];
        }
    }

    /// <summary>The RPCs of supabase/migrations the app calls; <c>delete_my_account</c> is the <c>auth.users</c> cascade.</summary>
    private void Call(string function, string? userId)
    {
        string uid = userId ?? throw new SupabaseException(SupabaseErrorKind.NotSignedIn, "Sign in first.");
        if (function != Accounts.AccountService.DeleteAccountFunction)
        {
            throw new SupabaseException(SupabaseErrorKind.NotFound, $"Could not find the function public.{function}", 404, "PGRST202");
        }

        lock (_gate)
        {
            foreach (var rows in _tables.Values)
            {
                foreach (var id in rows.Where(r => r.Value.UserId == uid).Select(r => r.Key).ToList())
                {
                    rows.Remove(id);
                }
            }
        }
    }

    private Dictionary<Guid, Stored> Table(string table)
    {
        if (!_tables.TryGetValue(table, out var rows))
        {
            _tables[table] = rows = [];
        }

        return rows;
    }

    private static DateTimeOffset UpdatedAt(JsonObject row) =>
        Timestamps.Truncate(DateTimeOffset.Parse(row["updated_at"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture));

    private DateTimeOffset Now() => Timestamps.Truncate(clock.GetUtcNow());

    private sealed record Stored(JsonObject Json, string UserId, DateTimeOffset UpdatedAt, DateTimeOffset ServerUpdatedAt)
    {
        public string IdText => Json["id"]!.GetValue<string>();
    }

    private sealed class Client(InMemorySyncServer server, Func<string?> userId, Func<DateTimeOffset>? transactionStart) : ISupabaseRest
    {
        public Task<IReadOnlyList<T>> UpsertAsync<T>(string table, IReadOnlyList<T> rows, JsonTypeInfo<T> typeInfo, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            var at = transactionStart is null ? server.Now() : Timestamps.Truncate(transactionStart());
            return Task.FromResult(rows.Count == 0 ? [] : server.Upsert(table, userId(), rows, typeInfo, at));
        }

        public Task<IReadOnlyList<T>> SelectPageAsync<T>(
            string table,
            DateTimeOffset? cursor,
            Guid? lastId,
            int limit,
            JsonTypeInfo<T> typeInfo,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(server.Select(table, userId(), cursor, lastId, limit, typeInfo));
        }

        public Task<IReadOnlyList<T>> SelectAsync<T>(string table, string? filter, string order, int offset, int limit, JsonTypeInfo<T> typeInfo, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<T>>([]);

        public Task CallAsync(string function, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            server.Call(function, userId());
            return Task.CompletedTask;
        }
    }

    private static string? Violates(string table, JsonObject row)
    {
        static int? Int(JsonObject row, string column) => row[column] is JsonValue value ? value.GetValue<int>() : null;

        return table switch
        {
            "enrollments" when Int(row, "end_reason") is { } reason && reason is < 0 or > 2 => "enrollments_end_reason_valid",
            "enrollments" when Int(row, "mode") is { } mode && mode is < 0 or > 1 => "enrollments_mode_valid",
            "enrollments" when Int(row, "week_start") is { } week && week is < 0 or > 6 => "enrollments_week_start_valid",
            "enrollments" when row["strikes_carried"] is JsonValue carried && System.Text.Encoding.UTF8.GetByteCount(carried.GetValue<string>()) > 1024 => "enrollments_strikes_carried_size",
            "enrollments" when row["strikes_at_end"] is JsonValue atEnd && System.Text.Encoding.UTF8.GetByteCount(atEnd.GetValue<string>()) > 1024 => "enrollments_strikes_at_end_size",
            "completions" when Int(row, "completed_offset_minutes") is { } offset && offset is < -1080 or > 1080 => "completions_completed_offset_valid",
            _ => null,
        };
    }
}
