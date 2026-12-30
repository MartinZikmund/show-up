# The program calendar

The Calendar page is the program calendar: one row per program week, tap a day to cross off its
next workout. This page covers how it's put together and where to hook in.

## Crossing goes through one service

`IActiveEnrollmentService` (`src/ShowUp.Core/Tracking`) is the only path that writes tracking data.
Several programs can run at once (Pro), so every write names its enrollment:

```csharp
using ShowUp.Core.Tracking;

ActiveEnrollment? active = await enrollments.GetSelectedAsync(); // the one Calendar shows
await enrollments.CrossAsync(active.Id, dayIndex, sessionIndex, inkJson); // dayDate comes from active.Calendar
await enrollments.UncrossAsync(active.Id, dayIndex, sessionIndex);
await enrollments.ShiftAsync(active.Id, today, days); // repository clamps: crossed days never move
await enrollments.LogBonusAsync(null, "Evening run", date, null); // bonus workouts belong to no enrollment
```

Callers never pass a date for a cross, so a shifted schedule can't cross the wrong day. Every write
sends `TrackingChangedMessage` (`ShowUp.Core.Messages`) on the injected `IMessenger`
(`WeakReferenceMessenger.Default` in the app). An enrollment whose pinned revision has left the
catalog uses the latest revision of that program (logged as a warning). Selection, the program
switcher and read-only programs after a lapse are in [multiple-programs.md](./multiple-programs.md).

## The view model

`ProgramCalendarViewModel` builds `Weeks` (`CalendarWeekViewModel`: phase, week number, label,
up to seven `CalendarDayViewModel`s) from `ProgramTrack.Locate`. Gap days from shifts are not
drawn; each cell shows its day number big and its (shifted) date small.

`CalendarDayViewModel` is updated in place on every refresh, so only cells whose state changed
animate. `MarkStrokes` comes from `MarkerAppearance.StrokesFor` and drawn sessions are in `Inks`;
`Seed` is `MarkerGeometry.SeedFrom` of the day's earliest completion by `CompletedAt` (the day index
before that), so uncrossing and re-crossing a session never reshapes the others. `CrossNext`
generates the completion id before the write (`CrossAsync(..., completionId)`), so the cross moment
draws the same X the cell will.
All-optional days count as rest (`DayStatus.CountsAsRest`).

Tapping a day (`CrossNextCommand`):

| Day | What happens |
| --- | --- |
| Locked (`IsLocked`: future, or in strict mode older than yesterday, or yesterday after noon) | `ShakeRequested` is set, nothing is written |
| Nothing left (`CanCross` false) | the cell offers "Uncross last session" instead (a day detail sheet replaces this later) |
| Otherwise, Draw it yourself | `ICrossMoment.DrawAsync` with `MarkerAppearance.Outcomes`, then `CrossAsync` with the ink |
| Otherwise, Auto marker | `CrossAsync`, then the cross moment if `CrossMomentPolicy.ShouldShow(mode, isToday)`, else the X animates in the cell |

The lowest undone session is crossed, so a complete day still crosses a remaining optional
session. A second tap on a day while its write is in flight is ignored. When a cross moment shows
the X big, the cell lands it without animating. A shift with nothing left to move says so through
`IDialogService`.

Which days can be crossed, whether the schedule can shift and the streak all come from `TrackingRules`
(strict or lenient, see [tracking-modes.md](./tracking-modes.md)). In strict mode Shift schedule explains instead of
asking while a missed strict day sits behind today. The header's mode button switches the program's mode from today on.

The view model refreshes on `TrackingChangedMessage` (skipped while its own write is in flight,
since it refreshes itself right after), at local midnight and noon (when a strict yesterday closes; a `TimeProvider` timer,
so it's unit-tested with `FakeTimeProvider`) and when the window is activated after a midnight or noon passed.

## The control

`ProgramCalendarControl` (`src/ShowUp/Controls`) holds the header (program name, streak with the
vector flame, Shift schedule), the grid and the empty state, and takes the view model as
`ViewModel`. `ProgramCalendarView` hosts it together with the Today panel ([today.md](./today.md)): above the grid when narrow, beside it from 1120 px page width (intentional: below that the cells cramp).

- `CalendarWeekCells` is a panel of seven equal square columns, capped at 136 px per cell.
- `CalendarDayCell` is a `Button` filled from code (not x:Bind), so a recycled row lands its
  crosses instantly. It names itself for screen readers ("Day 5, Pure Cardio and Cardio Abs, 1 of
  2 done, today, Nov 21") and carries the `CalendarDay{N}` automation id. Right-click or
  long-press: Uncross, Log bonus workout here. A complete day is painted
  in the program's colour with the X in the middle ([marking.md](./marking.md)) and the day's one logged
  number (`ResultText`) at the bottom right. A missed day is a dashed outline that says "Missed". Below 64 px a cell shows only the day number or the X, session ticks and "Rest".

The grid opens scrolled to `ProgramCalendarViewModel.CurrentWeekIndex` (today's week; the first week before the
start, the last after the end) whenever the weeks are built, which only happens when the program changes.

The shift and bonus dialogs live behind `ICalendarPrompts`; the empty state's Browse programs
goes through `ISectionNavigator` (the window's `WindowShellViewModel`).
