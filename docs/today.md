# Today and bonus workouts

What is on today, how to cross it off, and how to log a workout that is not in your program.

## The panel

There is no Today tab: the bottom bar and the nav pane have Calendar, Programs, History and Settings, and Calendar
is the landing page (cold start, reminder taps and notification clicks all open it). `ProgramCalendarView` hosts
`TodayPanel` (`src/ShowUp/Controls/TodayPanel.xaml`), a self-contained control bound to `TodayViewModel`, next to
`ProgramCalendarControl`. The page resolves `TodayViewModel` itself and forwards its load, unload and
date-change refresh, since `ViewBase` only drives the calendar's view model. See [calendar.md](./calendar.md).

- **Narrow:** the panel sits above the grid and takes at most 60% of the page height before it scrolls on its
  own; the grid fills the rest and opens on the current week.
- **Wide** (the page itself 1120 px or more, not the window: the nav pane takes some, and it keeps calendar
  cells at 84 px or more): the panel (400 px) sits beside the grid.
- **No program:** the panel is hidden and the calendar's empty state shows alone.

The panel shows a greeting by time of day, the program and day ("Day 12 of 60"), the streak, and one card
per session today: name, kind chip, duration, an "Optional" badge, and a **Cross it off** button. A crossed
session shows the day's marks on a paper square. Other states:

- **Rest day** (`DayStatus.CountsAsRest`): a calm card; rest sessions can still be crossed.
- **Nothing scheduled** (before the start, after the end, or a gap from a shift): a short note.
- **No program**: an invitation to Programs. Bonus workouts still work.

## Today's photo

`TodayViewModel.Hero` (`TodayHeroViewModel`) is what the big photo says about the selected program; the other
programs are in `OtherPrograms` and keep their cards. The same program keeps its hero across refreshes, so an
animation is never cut short.

| `State` | Shows |
| --- | --- |
| `Ready` | the next workout, its length and what it gave last time |
| `PartlyDone` | the next workout and "1 of 2" |
| `Done` | what was done and today's logged number; `OptionalText` offers a workout that is still open |
| `Rest`, `OffSchedule`, `ReadOnly` | `MessageText` |

`CrossCommand` takes required workouts first, then optional ones. `UndoCommand` takes the latest cross back and asks
with the same words as the calendar (`UncrossPrompt`). `ToGoText` counts open workout days from today on, so a missed
day isn't "to go". The logged numbers come from `IJournalService.GetHeadlineResultsAsync` ([results.md](./results.md))
and refresh on `JournalChangedMessage`.

## One crossing flow

`ICrossingCoordinator` (`CrossingCoordinator` in Core) runs the draw-or-auto choice, writes through
`IActiveEnrollmentService.CrossAsync` with a completion id made up front, and plays the cross moment. The
calendar and Today both call it with a `CrossTarget` and `CrossHooks` (their own write guard and refresh).

## Bonus workouts

`IBonusWorkoutDialog` opens `BonusWorkoutDialog` (a `ContentDialog`) over `BonusWorkoutDialogViewModel`:

- Search every catalog workout by name (case and diacritics ignored, family shown, at most 20), or type a
  custom title.
- Duration is prefilled from the workout; the day defaults to today, past days are allowed, future days
  are not.
- Log stays disabled until the title and day are valid.

Today lists the last seven days of bonuses with a remove button (confirmation first). The calendar cell's
"Log bonus workout here" opens the same dialog. Writes go through `IActiveEnrollmentService`
(`LogBonusAsync`, `RemoveBonusAsync`, `GetBonusWorkoutsAsync(from, to)`), which need no enrollment.
`SqliteTrackingRepository.LogBonusAsync` throws `ArgumentException` for blank titles and future dates.

## Streak

Each program group on Today shows its own streak from `StreakCalculator.Current` over that
enrollment's days (same as the calendar header). With several programs running, Today lists one group
per program from `IScheduleQuery.GetDueAsync(today)`, the selected one first; see
[multiple-programs.md](./multiple-programs.md). Bonus workouts never count toward it.
