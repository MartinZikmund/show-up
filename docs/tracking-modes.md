# Strict and lenient tracking

Each program runs in one of two modes, picked when it starts and changeable later. Lenient is the
default and is how every program ran before modes existed. Either mode can add the optional
[three strikes](./three-strikes.md) rule: a training day not crossed off by noon the next day is a strike for good, in
either mode (lenient's weekly grace day still absorbs the first one).

| | Lenient | Strict |
|---|---|---|
| Crossing past days | any day up to today | today, and yesterday until 12:00 local time; older days say why they are closed, like future ones |
| Shift schedule | always | not while a strict training day behind today is missed for good (a yesterday before noon doesn't count: it can still be crossed) |
| *Already done* catch-up at start ([programs.md](./programs.md#starting-a-program-already-under-way)) | offered | not offered |
| Streak | one missed training day per calendar week is forgiven | any missed training day breaks it |

## Choosing and changing the mode

- **At start.** The program page has a *Tracking* picker (`TrackingModePicker`, a `RadioButtons` with a one-line
  explanation per mode) above Start. `ProgramDetailViewModel.SelectedMode` goes to `EnrollAsync`/`ReplaceAsync`.
  Strict skips the catch-up prompt.
- **Later.** The Calendar header has a mode button (a lock for strict, an open lock for lenient). It opens
  `ICalendarPrompts.AskTrackingModeAsync`, the same picker in a dialog, and calls
  `IActiveEnrollmentService.SetModeAsync`. A read-only program (Pro lapsed) can't switch.

## Every day keeps the mode it had

A switch applies from the day it is made. Days before it keep the mode that was on for their date, for crossing
and for the streak:

- lenient → strict: earlier days stay crossable and their graced misses stay graced;
- strict → lenient: an earlier strict day that was missed stays missed and still broke the streak, but it no longer
  blocks Shift schedule: that block only applies while today's mode is strict.

Starting a strict program with a start date in the past is the same thing: strict governs from today, and the days
before today are lenient (they can be crossed by hand; the bulk catch-up is still not offered). Otherwise every
past day would be missed on day one and the schedule could never shift.

## When a strict day closes

- **Noon.** The Calendar refreshes at noon and midnight. The timer is set from the time zone's real offset, so a
  daylight saving change doesn't make it fire an hour late, and coming back to the window after noon refreshes too.
- **Drawing across noon.** A cross started at 11:59 and finished at 12:01 isn't saved; a dialog says strict mode closed
  yesterday at noon instead of the drawing just disappearing.
- **Uncrossing.** A strict day past its cut-off can't be crossed off again, so the Calendar's uncross confirmation says
  so, and the day sheet shows the same note under a session marked to uncross.

Switching back and forth on one day leaves no trace. Switching on or before the start date replaces the mode outright.

## Where it lives

All in `src/ShowUp.Core/Tracking`:

- `TrackingMode` (`Lenient` = 0, `Strict` = 1) and `ModeTimeline`: the current mode plus the earlier periods
  (`ModePeriod(Mode, Until)`: that mode governed every date before `Until`). `On(date)`, `SwitchTo(mode, from, startDate)`,
  `Starting(mode, startDate, today)`.
- `TrackingRules`: the one policy type. Calendar, the Today panel, the cross moment, shifting, History and Statistics all ask it.
  `For(enrollment, timeProvider)` takes the local wall clock from the injected `TimeProvider` and the week start from
  `CultureInfo.CurrentCulture`.
  - `CanCross(date)`, `IsOpen(date)` (today, or a strict yesterday before noon), `CanShift(statuses)`, `OffersCatchUp`,
    `HasGrace(date)`, `WeekOf(date)`.
- `StreakCalculator.Of(statuses, rules)` returns `Streaks(Current, Longest)`; `Current` and `Longest` are shortcuts.
  This is the only place a streak is computed.

```csharp
using ShowUp.Core.Tracking;

var rules = TrackingRules.For(active, timeProvider); // active: an ActiveEnrollment
Streaks streaks = StreakCalculator.Of(statuses, rules);
bool canCross = rules.CanCross(day.Date);
```

`IActiveEnrollmentService` enforces the rules too: `CrossAsync` on a closed day, `ShiftAsync` in strict with a missed
day behind today, and `CatchUpAsync` in strict all throw `InvalidOperationException` and write nothing.

## The streak, exactly

Training days up to today, in date order. Rest days (and all-optional days) are skipped.

1. A complete day adds one.
2. An open day (today, or a strict yesterday before noon) is skipped: it can still be crossed.
3. A missed lenient day is forgiven if its week hasn't used its grace yet. The week starts on the culture's first day
   (Monday in Czech, Sunday in US English), so a Sunday and the Monday after it are one week or two depending on the
   language. Grace isn't carried over: a clean week doesn't give the next one two.
4. Anything else resets the run to zero.

A forgiven day keeps the run alive but doesn't count, so "xx.x" in one week is a 3-day streak. Weeks are counted in
`DateOnly`, so a week across New Year or a daylight saving change is still seven days; the noon cut-off is the local
wall clock, so it moves with daylight saving.

Backfilled crosses ([programs.md](./programs.md#starting-a-program-already-under-way)) count like any other, in either mode.

## Storage and sync

Storage v8 adds `EnrollmentEntity.Mode` (`integer not null default 0`) and `ModeHistory` (text, null when the mode
never changed: `"untilDayNumber:mode;…"`, unreadable entries are skipped). Both sync as `enrollments.mode` and
`enrollments.mode_history` (server migration `20261212100000_enrollments_tracking_mode.sql`: `mode` is checked to be
0 or 1, `mode_history` is capped at 4 KB). An older client never sends the columns, so its pushes keep the stored mode;
it just runs every program as lenient. See [storage.md](./storage.md), [sync.md](./sync.md) and
[supabase.md](./supabase.md).
