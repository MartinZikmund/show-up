# The program calendar

The Calendar page is the program calendar: one week with tall days, or every week of the program at
once. Tap a day to cross off its next workout. This page covers how it's put together and where to hook in.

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

`ViewMode` (`CalendarViewMode`) picks what the page shows and is remembered per device in
`IAppPreferences.CalendarViewMode`:

- **Week** shows `ShownWeek`. `PreviousWeekCommand` and `NextWeekCommand` walk the weeks. It opens on today's week
  (`CurrentWeekIndex`: the first week before the start, the last after the end) and moves along when a new week
  starts, unless you're looking at another one.
- **Calendar** shows all `Weeks`. `OpenWeekCommand` switches to the Week view of one of them, and that counts as
  choosing Week.

`DoneText` ("2 of 5 done") exists for the week, the phase (`PhaseDoneText`) and the program; rest days and days with
only optional workouts don't count. `WeekdayHeaders` start on the program's first weekday and are empty once a shift
has moved days to other weekdays; the Week view uses the week's own `WeekdayLabels`, which are always right.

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
| Locked (`IsLocked`: future, or in strict mode older than yesterday, or yesterday after noon), or a read-only program | the cell shakes (`ShakeRequested`) and a flyout names the day, its workout and why it's locked (`LockReason`); nothing is written |
| Nothing left (`CanCross` false) | the cell offers "Uncross last session" instead (a day detail sheet replaces this later) |
| Otherwise, Draw it yourself | `ICrossMoment.DrawAsync` with `MarkerAppearance.Outcomes`, then `CrossAsync` with the ink |
| Otherwise, Auto marker | `CrossAsync`, then the cross moment if `CrossMomentPolicy.ShouldShow(mode, isToday)`, else the X animates in the cell |

The lowest undone session is crossed, so a complete day still crosses a remaining optional
session. A second tap on a day while its write is in flight is ignored. When a cross moment shows
the X big, the cell lands it without animating. A shift with nothing left to move says so through
`IDialogService`.

After a shift an InfoBar offers Undo (`UndoShiftCommand`), and the Shift schedule dialog lists earlier shifts with Remove
on the latest. Both call `IActiveEnrollmentService.RemoveLatestShiftAsync`, which deletes the shift's row (synced like any
deletion). `TrackingRules.CanRemoveLatestShift` allows it while no day the shift moved is crossed and none would land on a
closed date (strict mode), or past its cut-off with three strikes on, so taking a shift back never makes a strike.

Which days can be crossed, whether the schedule can shift and the streak all come from `TrackingRules`
(strict or lenient, see [tracking-modes.md](./tracking-modes.md)). In strict mode Shift schedule explains instead of
asking while a missed strict day sits behind today. The header's mode button switches the program's mode from today on.

The view model refreshes on `TrackingChangedMessage` (skipped while its own write is in flight,
since it refreshes itself right after), at local midnight and noon (when a strict yesterday closes; a `TimeProvider` timer,
so it's unit-tested with `FakeTimeProvider`) and when the window is activated after a midnight or noon passed.

## Stopping a program

`StopProgramCommand` ends the shown program. It sits in the header's "…" menu at every width, so one stray tap
can't reach it. The confirmation names the program; **Keep going** is the default. It then calls
`IActiveEnrollmentService.EndAsync(id, EnrollmentEndReason.Abandoned)`, the same end a replaced program gets:

- [History](./history.md) shows it as *Stopped*. Crosses, notes and results stay stored and keep syncing, but an
  ended program's notes and results can't be opened, and it can't be continued.
- The end syncs like any other change, and `TrackingChangedMessage` drops its reminders.
- Calendar shows the next running program, or the empty state.

It works on a read-only program too ([multiple-programs.md](./multiple-programs.md)). There's no way to delete a
program started by mistake, because enrollments have no deletion (locally or in sync).

## The control

`ProgramCalendarControl` (`src/ShowUp/Controls`) is the whole page: the header with the commands, today's photo and the
other programs ([today.md](./today.md)), the calendar and the empty state. It takes the view models as `ViewModel` and
`Today`. Pressing today in the calendar crosses the workout
named on the photo, and draws there.

- A `SelectorBar` switches the view. The Week view ends with a strip of all weeks, one dot per workout day.
- `CalendarWeekCells` is a panel of seven equal columns. Days are 84 px high, 44 px on phones (below 500 px); with
  `IsLarge` (the Week view) 152 and 84 px. `CalendarWeekdayRow` puts the weekday names in the same columns.
- Arrow keys, Home and End walk the days on screen and Tab lands on today, in both views. The week-number buttons of
  the Calendar view are no tab stops; by keyboard, weeks are opened from the strip (one tab stop, arrow keys).
- `CalendarDayCell` is a `Button` filled from code (not x:Bind), so a recycled row lands its
  crosses instantly. It names itself for screen readers ("Day 5, Pure Cardio and Cardio Abs, 1 of
  2 done, today, Nov 21") and carries the `CalendarDay{N}` automation id. Right-click or
  long-press: Uncross, Log bonus workout here. A complete day is painted
  in the program's colour with the X in the middle ([marking.md](./marking.md)) and the day's one logged
  number (`ResultText`) at the bottom right. A missed day is a dashed outline that says "Missed". Below 64 px wide a cell shows only the day number, the X or both, ticks for the sessions still open and "Rest"; a crossed day hides its date where the X would run through it (the tooltip has it).

The shift and bonus dialogs live behind `ICalendarPrompts`; the empty state's Browse programs
goes through `ISectionNavigator` (the window's `WindowShellViewModel`).
