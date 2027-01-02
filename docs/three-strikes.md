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

Only days on or after the day it was turned on count (`EnrollmentEntity.StrikesSince`). Switching it off works like a pause
(Martin's ruling): the strike days so far are carried (`StrikesCarried`; off is only allowed at no strikes, so normally there
are none), the days while it's off never count, and switching it back on counts from that day. The mode dialog's note says so.
The side effect is accepted: switching off and on again before noon lets a missed strict yesterday go. Switching strikes or the
mode also stores a missing week start (programs from before week starts were stored).

## What counts

A training day is a strike when it **closes without being crossed off**, and it stays a strike for good:

- **When a day closes:** at 12:00 local time the next day, in **both** modes (`TrackingRules.StrikeCloseOf`). Strict already
  closes yesterday at noon; lenient gets the same "forgot to tick it last night" buffer.
- **Crossed in time** means every required session has a cross made at or before that close **on the crossing device's wall
  clock**: each cross stores its device's UTC offset (`CompletionEntity.CompletedOffsetMinutes`), so a cross made in New York at
  11:30 the next day is in time wherever the strikes are counted. A cross at 11:59 the next day is in time, 12:01 isn't
  (`TrackingRules.CrossedInTime`). The noon is local, so it moves with daylight saving. A cross from before offsets were stored
  gets the benefit of the doubt: in time when it was made by the next day.
- **Strikes are permanent.** Lenient still lets you cross a past day: that marks it done (the X, the streak, statistics), but
  the strike stays. Uncrossing a day after it closed makes it a strike, and crossing it again doesn't take that back (the new
  cross is late). Uncrossing a day that is still open (today, or yesterday before noon) doesn't.
- **Lenient:** the week's grace day absorbs the first such miss of the week; a further miss that week is a strike. Only days
  the rule counts spend it: a miss before strikes were on, or while the program was read-only, counts for nothing. The week
  starts on the day the program stored when it began (`EnrollmentEntity.WeekStart`, the culture's first day then), so a
  Czech phone and a US laptop agree, for strikes and for the streak's grace. Programs from before it fall back to the culture.
- Rest days and all-optional days never count, and half of two required sessions isn't done.
- Every day keeps the mode it had: a lenient day before a switch to strict keeps its grace, a strict miss before a switch to
  lenient stays a strike.
- **Backfilled crosses never strike.** Catch-up at start and an added finished program stamp `CompletedAt` when they're made,
  long after the day, but they record days done before the app, so they count as in time. (Catch-up days are before the day
  strikes start anyway, and an added finished program is already ended.)
- **Shift schedule doesn't clear strikes.** It only moves days from today on; a missed day behind today stays missed.
- **A break does.** Days off for being sick or away aren't training days, so strikes on them go away, but only while the
  program is still running ([breaks.md](./breaks.md)).
- **Read-only days never count.** When Pro lapses and a program goes read-only it can't be crossed, so strikes pause: the first
  check that sees it read-only stores `StrikesPausedOn` (today) and the strike days so far in `StrikesCarried`; nothing counts
  while it stays read-only, and it is never struck out. Once it can be crossed again, strikes count from that day
  (`StrikesSince`) and the carried ones stay. At most one pause or resume a day: no pause on the day counting started, no
  resume on the day it paused, so two devices that disagree about Pro settle within a day instead of writing on every sync.

Strikes never expire, and there are always three.

The strikes themselves aren't stored: `StrikeCalculator.Of(statuses, completions, rules)` works them out from the crosses,
their times and the rules every time. Lateness is judged on the crossing device's clock and the week on the program's own
start, so two devices with the same rows get the same count; a device that hasn't pulled everything yet may count more (see
[Several devices](#several-devices)). `TrackingRules.For(enrollment, time)` carries the week start and the `StrikeState`
(since, pause, carried).

```csharp
using ShowUp.Core.Tracking;

var rules = TrackingRules.For(active, timeProvider);   // active: an ActiveEnrollment
StrikeTally strikes = StrikeCalculator.Of(statuses, completions, rules);
bool isOut = strikes.IsStruckOut;                       // three or more
int which = strikes.NumberOf(dayIndex);                 // 1-3, 0 when the day isn't a strike
```

## What you see

- **Counter.** ●●○ and "2 of 3 strikes" in the Calendar header and on the cards of other programs (`StrikeCounter`). The dots are
  `StrikeBrush`: the Fluent caution colour, so a strike never reads as the red marker X; window text in high contrast.
- **Struck days.** The day number gets a ring in the same colour, and the cell's accessible name
  adds "strike 2 of 3".
- **Two strikes.** A warning `InfoBar` on the Calendar: one more missed training day ends the program (in lenient it adds
  to cross each day off by noon the next day).
- **Uncrossing into a strike.** The Calendar's uncross confirmation says which strike the day becomes and that crossing it
  again won't take it back, or that it's the third and the program ends. The day sheet shows the same note under a session marked to uncross
  (`IActiveEnrollmentService.StrikesAfterUncrossAsync`).

## The third strike

`IActiveEnrollmentService.StrikeOutAsync` ends every active program with three strikes as `EnrollmentEndReason.Failed`.
`StrikeWatcher` runs it app-wide, whatever page is open: at start, at noon and midnight, when the window comes back, after a
sync and after any tracking change; the Calendar also runs it on each refresh. A failing check is logged and never stops the
Calendar from showing. A read-only program is skipped (its strikes are paused, above).

Then the calm **Struck out** moment: the cross moment overlay (no new overlay) with the third strike's day, three dots
where the X would be, "Struck out" and a line that the crosses stay in History. No party popper, no paper bits, no tick;
with animations off it just appears. Its main button is **Start again**; like a finished program it waits for an answer, and
a tap or Esc dismisses it. There is no "keep going" without a reason.

**I was sick or away** is the second button, for someone who was too sick to tell the app. It opens the break dialog
([breaks.md](./breaks.md)) with the missed days filled in and the same rules: a real reason, the user's word, a week back at
most. *Keep my program* (`KeepStruckOutAsync`) takes the break and the program goes on:

- The strikes are counted again on the calendar with the break in it, as of the day the program ended. Three left, and it stays
  ended; the dialog says so. The ones that are left stay for good, and counting goes on from today.
- The break and the reopening are stored together, so a crash or a full disk never leaves one without the other.
- It can't be undone. Undo would put the missed days back without their strikes.
- Cancelling brings the moment back, unless a sync reopened the program or started it again meanwhile.
- The button is there only while a break can help (`GetStruckOutBreakOfferAsync`): not when the strikes are more than a week
  old, after *Start again*, during a break, or on Free with another program running.

**Start again** (`StartAgainAsync`) starts the same program and track (latest revision) from day 1 today, with the same
mode and three strikes on, and selects it. Free with another program running can't, and goes to Programs instead.

Whoever looks at an ended program (the moment, History, its calendar) counts its strikes through `TrackingRules.AtEnd`, which
treats the last stored strike day as closed in every time zone: 12:05 in Prague is still 6:05 in New York.

The moment shows once per program for the user, not per device. `GetStruckOutAsync` finds it; once it's dismissed or Start
again is taken, `MarkStruckOutShownAsync` writes the synced setting `struck-out-shown:{enrollmentId}` (`seen`, or `start-again`,
which a later dismissal doesn't overwrite). A moment closed by a crash shows again. A program already started again (or the
same program started anew after it ended) never shows it. A device that's offline may show it once more (accepted).

## Several devices

The principle: **a user must never lose a program unfairly.**

- **A stale device waits.** With sync on and signed in, a program is struck out only once a sync pass that *started* at least
  five minutes after the third strike's cut-off has finished (`ISyncFreshness.LastPassStartedAt`, recorded by `SyncService`;
  `ActiveEnrollmentService.SyncMargin`): until then this device may simply not have the crosses another device made in time.
  Meanwhile the Calendar says so: the counter reads "3 of 3 strikes, the third pending sync" and an `InfoBar` says the third
  strike confirms after the next sync. Signed out, or in a build without sync, local data is all there is and it decides at once.
- **Reopened on evidence.** Ending is not strictly one-way any more. Striking out stores the strike days that did it
  (`StrikesAtEnd`, `"0;1;2"`). A device reopens the program when a **recount** differs: every day counted again as of the
  cut-off of the latest stored strike day, with the crosses there are now (each judged on its own device's clock, so it doesn't
  matter where it's counted), gives a different strike set with fewer than three. That covers an on-time cross from an offline
  phone on a strike day, and one on a lenient day whose grace then moves onto a strike day. The same crosses always recount
  the same, so with no new cross it never happens, and it can happen on the very pull that brings the proof. And never when:
  - the user moved on: any program they started at or after the end (Free or Pro, *Start again* included). A program added as
    finished before the app (created already ended, every cross backfilled) doesn't count, even when it ends today;
  - *Start again* was taken (the `start-again` marker, written only once the restart succeeded).

  Accepted: a cross that another device has already uncrossed, but whose uncross hasn't been pulled yet, can reopen it; the next
  check after the pull counts three again and ends it again.

  A program about to be reopened never offers the struck-out moment. A reopen works like a resume after a pause: the strike
  days that still stand are carried and counting starts today, so the days it spent wrongly ended (when it couldn't be
  crossed) never count. Its marker turns to `reopened`, so a later third strike shows the moment again.
- **Idempotent.** `ITrackingRepository.FailEnrollmentAsync` re-reads the row inside its write and ends it only while it's
  active with strikes on. Two devices that both count three strikes each end it; the newer end wins on the server (last writer
  wins) and both agree it failed. Evaluating again changes nothing, so nothing is pushed again.
- **Never fights another end.** A program another device finished or stopped stays as that device left it.
- **Stale edits.** Last writer wins applies to the whole enrollment row, so an offline device that edits the program (a mode
  switch) after another one struck it out can make it active again on the server. If it was started again meanwhile, the next
  check ends it again, read-only or not; otherwise the next check counts three strikes again and ends it again.
- **Start again on two devices** gives one program: the new enrollment's id is `EnrollmentIds.RestartOf(failedId)`, derived
  from the failed one, so both devices write the same row. A device that hasn't pulled that row yet and starts it again writes
  over it (accepted: rare, same program, same day).
- **Read-only pauses** are written by whichever device sees it first; a second pause keeps the first, and either device
  resumes it. Pro is per account, so both see the same.
- A device clock that is far off can stamp a cross early or late.

## Where it shows up elsewhere

- **History**: a *Struck out* chip and "Ended on day 14 of 60", next to the crosses and best streak, like any ended program
  ([history.md](./history.md)).
- **Statistics**: an ended program, counted up to the day it ended, never as finished ([statistics.md](./statistics.md)).
- **Achievements**: a failed program never earns *Program finished*; its weeks and phases still count
  ([achievements.md](./achievements.md)).

## Storage and sync

Storage v9 adds, on `EnrollmentEntity`, `StrikesSinceDayNumber` (null while off), `StrikesAtEnd`, `StrikesPausedOnDayNumber` and `StrikesCarried`
(day indexes, `"3;5"`) for the read-only pause, and `WeekStart` (null on older programs); and on `CompletionEntity`,
`CompletedOffsetMinutes` (null on older rows). They sync as `enrollments.strikes_since_day_number`, `strikes_at_end`,
`strikes_paused_on_day_number`, `strikes_carried`, `week_start` and `completions.completed_offset_minutes`, and `end_reason`
gains 2 (Failed). Server migration `20261212160000_enrollments_three_strikes.sql` adds the columns and checks `end_reason`
(0, 1 or 2), `week_start` (0-6), `strikes_carried` (1 KB) and the offset (±18 h); `InMemorySyncServer` mirrors these checks
and `mode`'s. It must be live before a client that sends the columns ships ([supabase.md](./supabase.md)). An older client
never sends the columns, so its pushes keep the stored values; it shows a struck-out program as finished and never strikes out
itself.
