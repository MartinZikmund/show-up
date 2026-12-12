using System.Text.Json;
using ShowUp.Core.Marking;
using ShowUp.Core.Storage;
using ShowUp.Core.Tracking;

// usage: SeedStoreData <showup.db> [yyyy-MM-dd]   (the date is "today" for the seed; default: today's UTC date)
if (args.Length < 1)
{
    Console.Error.WriteLine("usage: SeedStoreData <showup.db> [yyyy-MM-dd]");
    return 2;
}

string dbPath = Path.GetFullPath(args[0]);
DateOnly today = args.Length > 1 ? DateOnly.Parse(args[1]) : DateOnly.FromDateTime(DateTime.UtcNow);
string catalogDir = Path.Combine(FindRepoRoot(), "catalog", "programs");

Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
foreach (string leftover in new[] { dbPath, dbPath + "-wal", dbPath + "-shm", dbPath + "-journal" })
{
    File.Delete(leftover);
}

FakeClock clock = new();
await using ShowUpDatabase db = new(dbPath);
SqliteTrackingRepository repo = new(db, clock, new SignedOut(), new SeedDevice());

// Active: the 30-day squat challenge, 19 days in (today is day 18, not yet crossed).
// Two missed days, a live streak since, two drawn crosses, two bonus workouts.
ProgramShape squat = ProgramShape.Load(catalogDir, "squat-challenge-30");
int todayIndex = 18;
DateOnly squatStart = today.AddDays(-todayIndex);
clock.Set(squatStart);
var enrollment = await repo.EnrollAsync(squat.Slug, squat.Revision, squat.TrackId, squatStart);

HashSet<int> missed = [4, 9];
HashSet<int> drawn = [todayIndex - 1, todayIndex - 5];
for (int day = 0; day < todayIndex; day++)
{
    if (squat.RestDays.Contains(day) || missed.Contains(day))
    {
        continue;
    }

    DateOnly date = squatStart.AddDays(day);
    clock.Set(date);
    string? ink = drawn.Contains(day) ? InkCodec.Encode(Cross(day)) : null;
    await repo.CrossSessionAsync(enrollment.Id, day, 0, date, ink);
}

clock.Set(today);
await repo.LogBonusAsync(null, "Evening walk", today.AddDays(-2), 40);
await repo.LogBonusAsync(null, "Yoga flow", today.AddDays(-8), 25);

// History: a finished 7-minute program, every day crossed, ended three weeks ago.
ProgramShape seven = ProgramShape.Load(catalogDir, "seven-minute-workout-30");
DateOnly sevenEnd = today.AddDays(-23);
DateOnly sevenStart = sevenEnd.AddDays(-(seven.DayCount - 1));
List<BackfillSession> done = [];
for (int day = 0; day < seven.DayCount; day++)
{
    if (!seven.RestDays.Contains(day))
    {
        done.Add(new BackfillSession(day, 0, sevenStart.AddDays(day)));
    }
}

clock.Set(sevenEnd);
await repo.AddFinishedEnrollmentAsync(seven.Slug, seven.Revision, seven.TrackId, sevenStart, sevenEnd, done);

Console.WriteLine($"Seeded {dbPath} for today = {today:yyyy-MM-dd}");
return 0;

// A hand-drawn X, a little off-square so it doesn't look stamped; the day number varies it.
static IReadOnlyList<InkStroke> Cross(int seed)
{
    float j = (seed % 5 - 2) * 0.012f;
    return
    [
        new InkStroke([new(0.18f + j, 0.2f), new(0.4f, 0.42f - j), new(0.62f, 0.64f), new(0.82f - j, 0.82f)]),
        new InkStroke([new(0.8f, 0.18f + j), new(0.6f + j, 0.4f), new(0.38f, 0.62f - j), new(0.2f, 0.84f)]),
    ];
}

static string FindRepoRoot()
{
    for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "version.json")) && Directory.Exists(Path.Combine(dir.FullName, "catalog")))
        {
            return dir.FullName;
        }
    }

    throw new InvalidOperationException("Run from inside the repository.");
}

sealed record ProgramShape(string Slug, int Revision, string TrackId, int DayCount, HashSet<int> RestDays)
{
    public static ProgramShape Load(string dir, string id)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, id + ".json")));
        JsonElement root = doc.RootElement;
        JsonElement track = root.GetProperty("tracks")[0];
        int day = 0;
        HashSet<int> rest = [];
        foreach (JsonElement phase in track.GetProperty("phases").EnumerateArray())
        {
            foreach (JsonElement week in phase.GetProperty("weeks").EnumerateArray())
            {
                foreach (JsonElement d in week.GetProperty("days").EnumerateArray())
                {
                    if (d.GetProperty("sessions").EnumerateArray().All(s => s.GetProperty("workoutId").GetString() == "rest"))
                    {
                        rest.Add(day);
                    }

                    day++;
                }
            }
        }

        return new ProgramShape(id, root.GetProperty("revision").GetInt32(), track.GetProperty("id").GetString()!, day, rest);
    }
}

/// <summary>Noon UTC of the day it is set to: what the repositories stamp and judge "today" by.</summary>
sealed class FakeClock : TimeProvider
{
    private DateTimeOffset _now;

    public void Set(DateOnly day) => _now = new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

sealed class SignedOut : IUserScope
{
    public string? CurrentUserId => null;

    public event EventHandler? Changed
    {
        add { }
        remove { }
    }
}

sealed class SeedDevice : IDeviceIdProvider
{
    public string DeviceId => "store-screenshots";
}
