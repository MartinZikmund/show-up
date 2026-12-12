# Three strikes

An optional rule for a program: every missed training day is a strike, and the third strike ends the program. It is
accountability, not a paywall: Free and Pro both have it. It works with either tracking mode
([tracking-modes.md](./tracking-modes.md)).

## Turning it on

- **At start.** The program page's *Tracking* picker (`TrackingModePicker`) has a *Three strikes* check box under strict
  and lenient. It's off by default. `ProgramDetailViewModel.SelectedStrikes` goes to `EnrollAsync`/`ReplaceAsync`.
- **Later.** The Calendar's mode button opens the same picker in a dialog (`ICalendarPrompts.AskTrackingAsync`). Turning
  it on counts from that day. It can be turned off again only while there's no strike: once a day has struck, the check
  box is disabled with a note, and `IActiveEnrollmentService.SetStrikesAsync(id, on: false)` throws. Otherwise turning it
  off would be the way out of the third strike.

Only days on or after the day it was turned on count (`EnrollmentEntity.StrikesSince`). Turning it on again keeps the
first day; turning it off clears it.

## What counts

A training day is a strike when it **closes without being crossed off**, and it stays a strike for good:

- **When a day closes:** at 12:00 local time the next day, in **both** modes (`TrackingRules.StrikeCloseOf`). Strict already
  closes yesterday at noon; lenient gets the same "forgot to tick it last night" buffer.
- **Crossed in time** means every required session has a cross whose time (`CompletionEntity.CompletedAt`, on the local wall
  clock) is at or before that close. A cross at 11:59 the next day is in time, 12:01 isn't (`TrackingRules.CrossedInTime`).
  The noon is local, so it moves with daylight saving.
- **Strikes are permanent.** Lenient still lets you cross a past day: that marks it done (the X, the streak, statistics), but
  the strike stays. Uncrossing a day after it closed makes it a strike, and crossing it again doesn't take that back (the new
  cross is late). Uncrossing a day that is still open (today, or yesterday before noon) doesn't.
- **Lenient:** the week's grace day absorbs the first such miss of the week; a further miss that week is a strike. The grace is
  spent by a week's first miss even if that was before strikes were on, the same as for the streak.
- Rest days and all-optional days never count, and half of two required sessions isn't done.
- Every day keeps the mode it had: a lenient day before a switch to strict keeps its grace, a strict miss before a switch to
  lenient stays a strike.
- **Backfilled crosses never strike.** Catch-up at start and an added finished program stamp `CompletedAt` when they're made,
  long after the day, but they record days done before the app, so they count as in time. (Catch-up days are before the day
  strikes start anyway, and an added finished program is already ended.)
- **Shift schedule doesn't clear strikes.** It only moves days from today on; a missed day behind today stays missed.

Strikes never expire, and there are always three.

Nothing is stored: `StrikeCalculator.Of(statuses, completions, rules)` works them out from the crosses, their times and the
rules every time, so every device gets the same count. `TrackingRules.For(enrollment, time)` carries `StrikesSince` and the
local time zone.

```csharp
using ShowUp.Core.Tracking;

var rules = TrackingRules.For(active, timeProvider);   // active: an ActiveEnrollment
StrikeTally strikes = StrikeCalculator.Of(statuses, completions, rules);
bool isOut = strikes.IsStruckOut;                       // three or more
int which = strikes.NumberOf(dayIndex);                 // 1-3, 0 when the day isn't a strike
```

## What you see

- **Counter.** ●●○ and "2 of 3 strikes" in the Calendar header and on the Today panel (`StrikeCounter`). The dots are
  `StrikeBrush`: the Fluent caution colour, so a strike never reads as the red marker X; window text in high contrast.
- **Struck days.** The day number gets a ring in the same colour, over the missed-day hatch, and the cell's accessible name
  adds "strike 2 of 3".
- **Two strikes.** A warning `InfoBar` on the Calendar: one more missed training day ends the program (in lenient it adds
  to cross each day off by noon the next day).
- **Uncrossing into a strike.** The Calendar's uncross confirmation says which strike the day becomes and that crossing it
  again won't take it back, or that it's the third and the program ends. The day sheet shows the same note under a session marked to uncross
  (`IActiveEnrollmentService.StrikesAfterUncrossAsync`).

## The third strike

`IActiveEnrollmentService.StrikeOutAsync` ends every active program with three strikes as
`EnrollmentEndReason.Failed`. The Calendar page calls it on every refresh: app start, noon and midnight, coming back to
the window, after any cross or uncross, and after a sync pull. A read-only program (Pro lapsed) is skipped: it can't be
crossed, so it can't be held to it.

Then the calm **Struck out** moment: the cross moment overlay (no new overlay) with the third strike's day, three dots
where the X would be, "Struck out" and a line that the crosses stay in History. No party popper, no paper bits, no tick;
with animations off it just appears. Its one button is **Start again**; like a finished program it waits for an answer, and
a tap or Esc dismisses it. There is no "keep going": a struck-out program stays ended.

**Start again** (`StartAgainAsync`) starts the same program and track (latest revision) from day 1 today, with the same
mode and three strikes on, and selects it. Free with another program running can't, and goes to Programs instead.

The moment shows once per program for the user, not per device: `TakeStruckOutAsync` writes the synced setting
`struck-out-shown:{enrollmentId}` before showing it, and skips a program that was already started again (or the same
program started anew after it ended). So a device that pulls a program another device struck out shows the moment only if
nobody has seen it.

## Several devices

- **Idempotent.** `ITrackingRepository.FailEnrollmentAsync` re-reads the row inside its write and ends it only while it's
  active with strikes on. Two devices that both count three strikes each end it; the newer end wins on the server
  (last writer wins) and both agree it failed. Evaluating again changes nothing, so nothing is pushed again.
- **Never fights another end.** A program another device finished or stopped stays as that device left it.
- **Evaluating after a pull is safe**: the local database is this device's rows plus everything pulled, so it knows at least
  as much as either device. Ending is one-way (nothing ever un-fails a program), so a pull can't make two devices flip it
  back and forth.
- **Stale edits.** Last writer wins applies to the whole enrollment row, so an offline device that edits the program (a mode
  switch) after another one struck it out can make it active again on the server. The next refresh counts three strikes
  again and ends it again. The moment isn't shown twice: the marker is already there.
- **Start again on two devices** gives one program: the new enrollment's id is `EnrollmentIds.RestartOf(failedId)`, derived
  from the failed one, so both devices write the same row.
- **Late crosses.** A cross is judged by its own time, not by when it syncs: a day crossed in time on an offline phone is not a
  strike once the cross arrives, even if another device had already counted it as the third strike and ended the program.
  The program stays failed (ending is one-way); the cross is kept in its history. A device clock that is far off can stamp a
  cross early or late.

## Where it shows up elsewhere

- **History**: a *Struck out* chip and "Ended on day 14 of 60", next to the crosses and best streak, like any ended program
  ([history.md](./history.md)).
- **Statistics**: an ended program, counted up to the day it ended, never as finished ([statistics.md](./statistics.md)).
- **Achievements**: a failed program never earns *Program finished*; its weeks and phases still count
  ([achievements.md](./achievements.md)).

## Storage and sync

Storage v9 adds `EnrollmentEntity.StrikesSinceDayNumber` (`integer`, null = off). It syncs as
`enrollments.strikes_since_day_number`, and `end_reason` gains 2 (Failed). Server migration
`20261212160000_enrollments_three_strikes.sql` adds the column and checks `end_reason` is 0, 1 or 2. It must be live before
a client that sends the column ships ([supabase.md](./supabase.md)). An older client never sends the column, so its pushes
keep the stored value; it shows a struck-out program as finished and never strikes out itself.
