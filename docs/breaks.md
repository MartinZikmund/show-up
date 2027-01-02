# Breaks

For when you're sick, hurt or away: the programs wait, nothing on those days is missed or a strike, and the schedule goes on
the day you're back. Free and Pro both have it.

## What the user sees

- **Taking one.** *Take a break* in the calendar page's "…" menu opens `BreakDialog`: why, the first day off, and, if known,
  the first day back. Without that the break stays open.
- **During it.** The program is *paused*, and looks it: see below. The button is *I'm back*. Reminders stay quiet. Shifting the
  schedule is off.
- **Coming back.** *I'm back* ends the break yesterday, so the next workout is today's. A planned break ends by itself.
- **Undo** in the notice takes a new break back, until something is crossed off.
- **Too late to say so.** When three strikes ended a program meanwhile, its *Struck out* moment offers *I was sick or away*
  ([three-strikes.md](./three-strikes.md)).

## How paused looks

A break must never read like one more workout, so the program's colour drains out until the user is back. *I'm back* is the only
colour left.

- `PausedHero` takes over today's photo, which stays black and white: a pause sign where the streak counts, plain lettering
  instead of the workout capitals, the day of the break and the streak that's kept. Other programs on the page get a small card.
- Every day in the calendar is grey (`CalendarDayViewModel.IsPaused`, `DayInk.Paused`); the crosses stay. No day is today. While
  the break is open, the days to come have no date, because nobody knows it yet.
- `BreakBand` marks where a break is, or was, between the weeks. It stays after the break.

High contrast has no greys: there the pause sign and the words say it.

## Why cheating feels wrong

A break is trust, not a check. What keeps it honest:

- **The honest answer is on the list.** "I just don't feel like it" gets a kind word and no break. To misuse it, you have to
  pick an answer you know isn't true.
- **Workouts already missed take your word.** A break that would excuse them names those days and wants "I really was sick or
  injured on these days" ticked. Changing the days or the reason asks again.
- **It's all programs or none.** A person is sick, not a program, so you can't pause just the one you're behind on.
- **At most a week back** (`ScheduleBreak.MaxDaysBack`), and never over a crossed day.
- **It stays visible** in the calendar, in History and on an ended program. The dialog also says how many there were.

It must stay kind to people who really are sick: no guilt, no streak lost, no limit on how many or how long.

## The reason is never stored

"Sick" is health data. The reason lives in `BreakDialogViewModel` only; `BreakAnswer` carries just the dates.

## How it works

`ScheduleBreak` is the days off. `EnrollmentCalendar` moves every day from its start on by its length; an open break counts up
to today, so its programs move a day at midnight (`ActiveEnrollmentService` reloads when the date changes). `AfterShifts` keeps
the order of breaks and schedule shifts, because each moves the dates the other one left. A shift can't be taken back once a
break came after it.

A break starts in each program on the chosen day or later: after its last crossed day, its last break and the strikes carried
from a pause ([three-strikes.md](./three-strikes.md)). When today is crossed off already, it starts tomorrow. Strikes on days
the break covers go away with them. A program that has struck out only goes on through its *Struck out* moment
(`KeepStruckOutAsync`), never because of a break taken elsewhere.

Read-only programs ([multiple-programs.md](./multiple-programs.md)) are left alone; their strikes are paused anyway.

## Storage and sync

One synced setting per program and break, so there is no database change:

| Key | Value |
| --- | --- |
| `break:{enrollment id}:{first day number}` | `{last day number};{shifts before it}`, `-;{shifts}` while open, or `removed` |

Last writer wins per break ([sync.md](./sync.md)). Two devices that took overlapping breaks offline keep the one that starts
earlier (`ScheduleBreak.Merge`). An older app version ignores these settings and shows the days as missed until it's updated.

## Not there yet

A break can't be planned ahead: it starts today at the latest (tomorrow when today is done).
