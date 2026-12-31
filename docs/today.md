# Today and bonus workouts

What is on today, how to cross it off, and how to log a workout that is not in your program.

## The page

There is no Today tab: the bottom bar and the nav pane have Calendar, Programs, History and Settings, and Calendar
is the landing page (cold start, reminder taps and notification clicks all open it). `ProgramCalendarView` hosts
`ProgramCalendarControl`, one scrolling page, at most 1200 px wide, at every width:

1. a greeting by time of day, the program's name and the commands (all in the "…" menu below 640 px; [Stop program](./calendar.md#stopping-a-program) is always there),
2. today's photo (`TodayHero`),
3. today's cards of the other running programs (`TodayPanel`),
4. the week or the whole calendar ([calendar.md](./calendar.md)),
5. the bonus workouts of the last seven days (`BonusList`).

The page resolves `TodayViewModel` itself and forwards its load, unload and date-change refresh, since `ViewBase`
only drives the calendar's view model. Without a program only the empty state shows, which invites to Programs.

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

`CrossCommand` takes required workouts first, then optional ones; with more than one open, `SwitchCommand` ("Abs first")
offers another one instead. `UndoCommand` takes the latest cross back and asks
with the same words as the calendar (`UncrossPrompt`). `ToGoText` counts open workout days from today on, so a missed
day isn't "to go". The logged numbers come from `IJournalService.GetHeadlineResultsAsync` ([results.md](./results.md))
and refresh on `JournalChangedMessage`.

`TodayHero` lays itself out by its own width: from 600 px the buttons sit beside the text, below that under it. The
streak is hidden at 0.

**Cross it off** turns the photo into the drawing area: the workout's name dims and one X, or any scribble that counts,
takes the day. Then the X moves to its place, the photo floods with the program's colour, the streak rolls up and a copy
of the X flies into the day below (`InkFlight`). With animations off in the system everything is simply in its place.
Esc, **Cancel**, leaving the page, switching the program and resizing across 600 px cancel the drawing. So does a refresh
after which the photo no longer offers that workout (`TodayHeroViewModel.Offers`): midnight, or a cross from another device. How the photo
stands in for the big drawing dialog is in [marking.md](./marking.md#drawing-on-todays-photo).

## One crossing flow

`ICrossingCoordinator` (`CrossingCoordinator` in Core) runs the draw-or-auto choice, writes through
`IActiveEnrollmentService.CrossAsync` with a completion id made up front, and plays the cross moment. The
calendar and Today both call it with a `CrossTarget` and `CrossHooks` (their own write guard and refresh).

## Bonus workouts

`IBonusWorkoutDialog` opens `BonusWorkoutDialog` (a `ContentDialog`) over `BonusWorkoutDialogViewModel`:

- Search every catalog workout by name (every typed word, in any order; case, diacritics and punctuation ignored, family shown, at most 20), or type a
  custom title.
- Duration is prefilled from the workout; the day defaults to today, past days are allowed, future days
  are not.
- Log stays disabled until the title and day are valid.

Today lists the last seven days of bonuses with a remove button (confirmation first). The calendar cell's
"Log bonus workout here" opens the same dialog. Writes go through `IActiveEnrollmentService`
(`LogBonusAsync`, `RemoveBonusAsync`, `GetBonusWorkoutsAsync(from, to)`), which need no enrollment.
`SqliteTrackingRepository.LogBonusAsync` throws `ArgumentException` for blank titles and future dates.

## Streak

The photo and each card of another program show that program's own streak from `StreakCalculator.Current` over that
enrollment's days. With several programs running, Today lists one group
per program from `IScheduleQuery.GetDueAsync(today)`, the selected one first; see
[multiple-programs.md](./multiple-programs.md). Bonus workouts never count toward it.
