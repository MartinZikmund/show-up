# Achievements

Badges for showing up: a grid under History (next to Statistics), free for everyone. Nothing is stored or synced: the badges are
worked out from your crosses and bonus workouts every time, so uncrossing something takes its badge back.

## The badges

| Badge | Earned when |
| --- | --- |
| First cross | A first session crossed off live in the app |
| First full week | Every training day of a week crossed |
| First phase | A whole phase of a program with more than one phase crossed |
| Program finished | Every session of a program crossed; never a struck-out one ([three-strikes.md](./three-strikes.md)) |
| 7 / 30 / 100-day streak | That many training days in a row |
| Never missed | A phase of a multi-phase program finished with every training day crossed live and in time |
| 10 / 50 / 100 / 500 workouts | That many workouts in total, bonus ones included |
| 10 bonus workouts | Ten workouts logged outside a program |

Each badge has an icon (a Segoe Fluent Icons glyph), a title and a "how to earn it" line, in English and Czech. Locked badges are
dimmed, and say "Locked" in text so the state never rests on dimming alone. Every card carries one accessible name: title, state
and how to earn it.

## What counts

- **Backfilled crosses** ("already done", an added finished program) count toward the workout totals, weeks, phases and finished
  programs, but never toward a streak badge, First cross or Never missed. A backfilled day inside a run breaks that run.
- **Earned date** is the local day the badge was first met: for a streak, the day it reached the length; for a week, phase or
  program, the day of the cross that completed it (not the scheduled date, so a late finish is dated late); for a total, the day
  of the Nth workout.
- **In time** follows the day's tracking mode: a lenient day is on time when crossed on its own date or before, a strict day
  until it closed (yesterday before noon still counts), judged by `TrackingRules`.
- **Rest sessions** are not workouts: crossing one earns nothing, in the grid or in the preview.
- **Streaks** come from `StreakCalculator.Longest` (the one Statistics uses), run on the crosses made up to each day with the rules
  (strict or lenient grace days) as they stood then, so streak badges follow any change to how streaks are counted.
- **Several programs**: the earliest date across all programs ever started wins.

## In the cross moment

A cross that earns a badge gets a line in the cross moment's caption, "Badge earned: 7-day streak", and the screen reader
announcement ends with it. A new badge also brings the moment up on a past day (unless moments are Never), like a finished week.

`CrossingCoordinator` asks `IAchievementService.NewlyEarnedByCrossAsync` before it writes: the real history, plus this one
cross, against the history without it. Only a cross the user makes through the coordinator gets here, so a sync or a backfill
never announces anything, and once the cross is written the badge is part of the history and is not announced again. A failing
lookup is logged and ignored: the cross itself always goes through. The history and what it has earned are cached until tracking or data changes, and the calculation runs off the UI thread. Two crosses in flight at once can both announce the same badge (rare, accepted). Uncross and cross again and the badge is announced again, because the
uncross took it away.

## Code

- `Achievements/AchievementCalculator` is pure and linear: an `AchievementInput` (crosses, week and phase spans, bonus dates) in, dates out.
- `Achievements/AchievementService` reads the history and builds that input (rest sessions are not workouts).
- `ViewModels/AchievementsViewModel` and `Views/AchievementsView` are the grid. Strings are `Achievement_<Id>_Title` and
  `Achievement_<Id>_Description`.

See also [statistics.md](./statistics.md), [history.md](./history.md) and [marking.md](./marking.md).
