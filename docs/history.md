# History

The History tab lists every program you have started and the bonus workouts you logged, so you can see what you actually showed up for.

## What it shows

- **Programs**: active ones first (newest first), then ended ones by when they ended. Each card has the program's accent strip, a status chip (Active, Finished, Stopped, Struck out: see [three-strikes.md](./three-strikes.md); a struck-out one says "Ended on day 14 of 60" instead of its length), `Day 23 of 63 · 21 crossed`, the longest streak (`StreakCalculator.Longest`), and the dates. Active programs link to their Calendar and, when any workout has metrics, to their Results. Ended programs have a menu instead: see [below](#opening-and-removing-an-ended-program). A program is ended by finishing, striking out, replacing or [stopping](./calendar.md#stopping-a-program) it; one stopped before its start date shows only the day it was stopped. An ended program whose crosses were all marked in bulk (backfilled) carries a small *Added later* note; a running program caught up on start never does.
- **Bonus workouts**: grouped by month (culture month names), newest first.
- **Layout**: one column below 1008 px, programs and bonus workouts side by side above it.

## Opening and removing an ended program

The **...** menu on an ended card has:

- **Open calendar** (`PastProgramViewModel`): every week as it stood when the program ended, with its program notes. A day
  opens its details to read, not to edit. Days after the end are neither missed nor upcoming.
- **Remove from history**: asks first and says how many workouts go. `IActiveEnrollmentService.RemoveFromHistoryAsync` marks
  the program, its crosses, shifts, notes and results as deleted, which syncs like any deletion. Bonus workouts stay.
  Statistics and achievements are computed from what is left. If a program had struck out before the removed one was
  started, it is marked as moved on from, so it doesn't reopen.

## Adding a program you finished

**Add a program you finished** (next to Statistics) records a program done before the app: pick the program, the
track (shown when there is more than one), the start and the finish date (`FinishedProgramDialogViewModel`). Picking a
track fits the start to its length before the finish, and so does changing the finish until the start is picked by hand.
The finish is never after today, and a finish before the start blocks saving. Dates that don't cover the track's length get
a warning but still save (no warning for a track with no days).

`IActiveEnrollmentService.AddFinishedAsync` writes it in one transaction (`ITrackingRepository.AddFinishedEnrollmentAsync`):
an enrollment already ended as `Finished` on the finish date (`EndedAt` = local noon of that day), and every required
session crossed as backfilled, dated start + day and clamped to the finish. It is never selected, never running, and never
counts against Free's one running program. The same program, track, start and finish twice is refused
(`DuplicateFinishedProgramException`, checked inside the write) and a dialog says it's already there.

After saving, a success `InfoBar` says *Added {program}.* Free can add one too, but it shows under the existing Free rule
below: while another program is current it stays behind the Pro gate, so the notice adds *Your full history is in Pro.*
instead of letting it seem to vanish (and get added twice).

## Free and Pro

Free sees the current program, which is the primary one (the most recent ended program when none is active), and the last 30 days of bonus workouts. When more exists, a Pro gate row (`ProGateHint`) opens the paywall. Pro sees everything (`ProFeature.FullHistory`).

## Where it lives

- `HistoryViewModel` (Core) builds the cards and months and reloads on `TrackingChangedMessage` and at midnight (`LiveRefresher`).
- `IActiveEnrollmentService.GetHistoryAsync()` returns every enrollment with its pinned program revision (ended ones included, via `ITrackingRepository.GetAllEnrollmentsAsync()`); `GetHistoryCompletionsAsync(id)` loads one enrollment's crossed sessions, so Free never loads the ones it hides.
- Dates follow the culture: short date for programs, `MonthDayPattern` and `YearMonthPattern` for bonus workouts and month headers.
- The **Statistics** button opens [statistics.md](./statistics.md).
