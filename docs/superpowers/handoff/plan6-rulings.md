# Plan 6 rulings

Every decision made on Martin's behalf while Plan 6 ran, copied from the merged pull requests, each with what it costs
if wrong. The plan is `docs/superpowers/plans/2026-12-11-plan-6-playtest.md`. Pull requests without rulings are left out.

## #111 feat(catalog): Hal Higdon and Caroline Girvan EPIC programs

- Higdon "Rest or run/walk", "N mi run or cross" and "Rest or easy run" become the first option with the other as an `alternates` entry. Cross-training is one generic workout.
- Higdon miles tables only (the km tables are the same plan). Marathon Saturday cells are bare numbers, read as long-run miles.
- Girvan "Rest day / active rest day" is rest with an active-rest alternate. One workout per scheduled day, named as printed (source typos fixed). EPIC Heat workouts are 30 minutes, per the guide cover; the other guides print no durations.
- Hero art is original, from `tools/hero-art`.
- Licensing for Martin: these are free-to-follow plans but the publishers hold copyright on their pages and guides. We use only the schedule (facts) and nominative names, with no text, art or videos copied.

## #112 build: upgrade to Uno.Sdk 7.1.0-dev.72 and .NET SDK 11.0.101

- **Skip the already-latest packages and the dead test-package entries** - `Nerdbank.GitVersioning` 3.10.94 is the latest stable, and the test-package lines in `Directory.Packages.props` (Moq, MSTest.*, coverlet, Test.Sdk) are not used by the MSTest.Sdk test project, which pins its own versions. - Bumping unused lines would be churn with no effect. - If wrong, some stale pins stay stale; nothing breaks.
- **Take `Microsoft.Windows.SDK.BuildTools.WinApp` 0.3.1 -> 0.8.0** - it is a PrivateAssets build tool and newer matches the pinned winapp CLI v0.8.0 in CI. - The Windows head builds, publishes and launches packaged with it. - If wrong, a Windows packaging regression that the PR smoke build would show.
- **Skip the upgrade-from-template note `2026-11-26-google-play-publishing-guide`** (the only note newer than this app's bootstrap on 2026-11-21) - impact is optional and it is about the first Google Play publish, not the SDK. - Unrelated to this upgrade. - If wrong, the Play first-publish traps (draft-only release, AD_ID permission) are still open; worth a separate task. `.template-state.json` also still holds the template placeholder `__APPLIED_UPGRADES__`, so `mzuno-app upgrade` cannot compute a plan; I did not touch it.
- **Install .NET SDK 11.0.101 user-local** rather than machine-wide - matches the existing setup. - Nothing else on the box changes. - If wrong, the framework-dependent Debug build does not launch packaged here (no machine .NET 11 runtime); the self-contained publish layout does.

## #113 feat: delete account from inside the app

- Signed-out rows on this device stay; only the deleted account's rows go — why: they were never part of the account, and the issue left this open; the plan decided it — cost if wrong: a user expecting a full wipe still has their signed-out data until they uninstall.
- Local rows are deleted after the switch to signed out, not before — why: the switch flushes pending settings into the account, and once the scope has moved nothing can write to it any more — cost if wrong: none known; the order is pinned by a test.
- A failure deleting the local rows after the server delete succeeded is logged, not shown, and retried at the next start or account switch — why: the account is already gone and the leftover rows can't be seen by any account; showing an error after a successful delete would confuse people — cost if wrong: none lasting; the pending-purge list retries until it works.
- The purge is recorded before the RPC and dropped only when the server answers with an error (other than 502/503/504) or a refresh proves the account alive — why: a kill or a lost response must not strand the rows — cost if wrong: if the delete didn't happen and no refresh succeeds before the user signs out, that account's local copy is purged, which the user asked for anyway (the server copy stays).
- Only `user_not_found` counts as "the account is gone"; other refresh rejections (revoked, expired) keep the rows — why: those also happen to accounts that still exist — cost if wrong: a deleted account whose refresh fails another way keeps a hidden local copy on another device.
- No re-authentication before deleting (M2 skipped) — why: neither store requires it, and one confirmation with Cancel as the default is enough for v1 — cost if wrong: someone holding an unlocked, signed-in device can delete the account.
- Per-account preference keys (last synced time, Pro cache, selected program) are not removed — why: a few bytes keyed by an id that never comes back — cost if wrong: harmless clutter in preferences.
- The new `ConfirmDestructiveAsync` dialog uses **Delete account** / **Cancel** instead of reusing Yes/No — why: a destructive action should name itself, and Cancel as the default button guards against Enter — cost if wrong: one more interface member (four fakes updated).
- Execute is revoked from `service_role` too, not just `public`/`anon` — why: "authenticated only" as the plan says, and `auth.uid()` is null for the service role anyway — cost if wrong: none; admin deletes go through the dashboard or the Auth admin API.
- The schema guard now allows exactly one security definer function in `public`, by exact signature — why: keeps the old "no privileged functions" guard strict for everything else — cost if wrong: a future definer function has to be added to the list on purpose.
- The `store/README.md` blockers list gains a note that Google Play also asks for a web deletion link: the privacy page's email route covers it once it is public — why: the Data safety form asks for one — cost if wrong: a console form field left blank.

## #114 feat(catalog): workout durations and newly verified programs (#88, #36-#45)

- 80 Day Obsession: Sundays after Day 20 carry no day number, so 80 numbered days run over 90 calendar days. Workout lengths change every week (27-62 min), so only Roll & Release (19) and Stretch & Release (16) have a `durationMinutes`.
- 21 Day Fix Real Time gets its own workout ids; the order differs from 21 Day Fix. The calendar's Bonus 10-minute abs are `optional` sessions. TheTVDB's different order is not the official one.
- Ab Maximizer: "do Ab Attack:10 if you lack Max Out Abs / 360 Abs" is an alternate. Max:30 and Core De Force bumped to revision 2 (new tracks).
- Hybrid reuses existing Insanity, Asylum, T25, P90X, P90X2 and P90X3 workout ids; the nightly 5-minute Relief routine is not encoded.
- Two sources count as independent only when they are not copies of each other; SquatWolf was not counted for Insanity Core Cardio & Balance, Max Cardio Conditioning or Max Recovery (conflicts).
- Hero art generated with `tools/hero-art`; `docs/statistics.md` coverage sentence updated.

## #115 feat: sync is Free (#106)

- Paywall: the sync row is removed, not relabelled. It is no longer a Free-vs-Pro difference.
- Enum value removed outright: it was never stored, so nothing breaks.
- Store listing text is unchanged (sync was already out of it); store/README now says to add it as a plain feature line once the hosted project is live.
- Privacy table row now says "You are signed in" instead of "signed in and have Pro".

## #116 feat(marking): pen color in the dialog, sharper pen, thickness choice

- Arrowing through the color row writes the setting on each step (same as Settings): consistent, and a write is cheap; cost if wrong: extra sync writes while browsing.
- Picking a color in the dialog changes the global marker color, not a per-cross color: same setting everywhere, no `InkCodec`/server format change; cost if wrong: a user who wants one red cross among blue ones cannot, and it needs a format bump later.
- Thickness is global and applied at render time, not stored per cross: no format change and old crosses follow the setting; cost if wrong: changing it restyles history, and per-cross storage would need a new ink field plus sync.
- Thickness is not behind the Personalization gate: accountability and accessibility are never paywalled, and a thin pen is not decoration; cost if wrong: one more Pro feature to gate later.
- Generated X matches the new sharp pen (flat caps, bevel, same bleed): drawn and auto crosses must look the same; cost if wrong: revert the `Styles.xaml` caps.
- Bevel (not miter) joins: smoothed curves rarely show joins, and bevel never spikes; cost if wrong: swap one enum.
- Locked dialog shows a plain muted "Unlock with Pro" line, not the button: the button navigates away from a modal draw moment; cost if wrong: the user finds Pro through Settings.

## #117 feat: merge Today into Calendar

| Decision | Why | Cost if wrong |
| --- | --- | --- |
| Narrow: panel pinned above the grid, capped at 45% of page height then scrolls itself | Keeps "pinned" and "grid opens on the current week" both true; one scroll area would hide the panel on a mid-program open | Small phones lose some grid height; a single shared scroll is a layout-only change |
| No program: panel hidden, only the calendar empty state | Spec says empty state "as now" | Bonus workouts with no program are no longer reachable from there (they still are from a calendar cell's menu) |
| Scroll to the current week only when `ShouldScrollToCurrentWeek` (not week 0, no finish or read-only banner), once per weeks rebuild, 24 px lead; header scrolls with the content | The scroll hides everything above the grid, so never when a banner has something to say | Users with a banner open at the top of the calendar; in the middle weeks the switcher and streak start scrolled away |
| A section tap or reminder navigates when the frame has a back stack, even if the section matches | Sub-pages (Results, Pro) have no section, so they kept the old one and the tap was a no-op | Re-navigating the root loses the sub-page (intended) |
| Today panel heading is Level 2; name and streak stay duplicated | One Level 1 per page; the calendar header is often scrolled away | Minor redundancy |
| Android intent extra and Windows toast action stay "today" | Already-scheduled notifications carry them | None |
| Removed `TodayViewModel.PageTitle` and the `Today` string (en, cs) | Nothing uses them now | None |
| Removed `NavigationSection.Today` outright | Nothing persists it | None found |

## #118 feat: programs from before the app (#101, #102)

- Rest-day sessions are backfilled too (every non-optional session) — the plan says "every required session", and a rest session isn't optional; statistics and streaks already ignore rest, so it only makes the calendar look fully crossed like paper — cost if wrong: rest days show an X after a catch-up; skip `WorkoutKind.Rest` in `RequiredSessions`.
- Earliest start = today − (track days − 1), so today is at most the last day — a start further back would be a finished program, which is #102's flow — cost if wrong: one more day back; change `MinStartDate`.
- The catch-up question comes *before* the program starts, and Cancel starts nothing — no half-started program to undo — cost if wrong: a user who cancels has to press Start again.
- If the catch-up write fails after the program started, the program stays started and a dialog says the days weren't marked — enroll and backfill are two repository calls (the plan asks for the bulk write to be one call), and the days can still be crossed by hand — cost if wrong: a rare partial state; fold the backfill into the enroll transaction.
- A finished program's `EndedAt` is local noon on the finish date — it reads back as that local day in History/Stats and is never inside a DST gap — cost if wrong: none visible; the time of day isn't shown.
- Statistics clamp an ended program's session dates to its end date — keeps stats consistent with the clamped `CompletedOn` for a too-short span and changes nothing for live data — cost if wrong: such sessions would show after the end on the heatmap; revert the clamp in `StatsService.SessionEntries`.
- *Add a program you finished* is available to Free, not gated — accountability is never paywalled, and what Free sees afterwards follows the existing `FullHistory` rule (it sits behind the Pro gate row while another program is current) — cost if wrong: a Free user adds one and only sees the gate; hide the button for Free or show added programs to Free.
- Custom programs are offered in the finished-program picker even after a Pro lapse — it records history and starts nothing — cost if wrong: add `EnsureStartable` to `AddFinishedAsync`.
- *Added later* = all completions backfilled and at least one crossed — a caught-up program that was later crossed live has no note, as the plan describes — cost if wrong: copy only.
- Review item 5: `InMemorySyncServer` keeps whole-row upsert semantics (no per-column merge like PostgREST) — tests only and the debug simulated sign-in; nothing there pushes partial rows — cost if wrong: a future partial-row test would pass in memory and fail on the server.
- Review item 7: the stats end-date clamp applies to every ended program — live data can't have a cross after its end, so it only changes finished programs added with a short span — cost if wrong: none for live data.
- Review item 10: empty-track edge cases are accepted as they are, except that the span warning is now skipped for a track with no days (no "0 days").
- An older client that later upgrades keeps `Backfilled = 0` on rows it pulled before — only the *Added later* note is missing there — cost if wrong: cosmetic; a one-off re-pull would fix it.
- The duplicate rule is program + track + start + finish (any revision) among finished enrollments — a genuine second run on the very same dates is implausible — cost if wrong: such a user can't record it twice.
- The program picker is a `ComboBox` sorted by name (not an `AutoSuggestBox`) — it's keyboard type-ahead reachable, and the catalog is dozens of programs, not thousands — cost if wrong: swap in the bonus dialog's search box.

## #120 feat: achievements (derived badges, grid under History, cross moment announcement)

- **Streak badges call `StreakCalculator.Longest(statuses, TrackingRules)`, with rules built as of each day (end of day, the enrollment's mode timeline, the culture's first day)** - #121 owns streak logic, so strict and lenient grace days apply to badges automatically; backfilled crosses are filtered out before the call - cost if wrong: a streak badge date can differ from today's streak by the grace rules.
- **Backfilled crosses count for totals, weeks, phases and finished programs, but not First cross or streaks** (as specced) - cost if wrong: a user can unlock "Program finished" by adding a finished program; harmless in a single-player app.
- **"Never missed" = every required session of a multi-phase program's phase crossed live (backfill and catch-up never count) and in time** - strict day: before it closed (yesterday before noon counts); lenient day: on its own date or before, judged by `TrackingRules` - one-phase programs cannot earn it or "First phase" (same rule as the phase milestone) - cost if wrong: one-phase programs never get those two badges.
- **Earned date = the day of the cross that completed it (not the scheduled day)** - "the local date it was first met" - cost if wrong: a late finish is dated late.
- **New-badge detection is a preview before the write** (real history vs history plus this cross) - the draw flow shows the caption before the cross is saved, so it cannot be diffed after the write - cost if wrong: uncross then cross again announces the badge again, because uncrossing took it away.
- **A new badge brings the moment up on a past day unless moments are Never** (like a finished week) - cost if wrong: with Never the badge is only seen in the grid.
- **A failing badge lookup is swallowed in the coordinator** - the cross must never fail because of a badge - cost if wrong: a bug there is silent.
- **Rest sessions are not workouts, in the grid and in the preview** (the preview shares the filter with the history) - a rest cross must not announce a badge the grid never shows - cost if wrong: none visible.
- **The history and its earned set are cached until tracking or data changes, and calculated off the UI thread** - a cross used to recompute everything twice before the moment appeared - cost if wrong: a stale snapshot could mis-announce a badge until the next change message.
- **Two crosses in flight at once can both announce the same badge** - rare, not worth a lock around the whole cross - cost if wrong: a repeated caption line.
- **"Never missed" glyph is E8FB (Accept)**: F760 is missing from Uno.Fonts.Fluent; the new one is present in SegoeIcons, segmdl2 and the Uno font (checked with fontTools cmap).

## #121 feat: strict and lenient tracking modes (#105)

- Each day follows the mode that was on for its date (crossing and streak), stored as a mode history on the enrollment — "past days keep their result" means a missed strict day stays missed and a graced lenient day stays graced — cost if wrong: one string column and a small codec to drop for a single `Mode` column.
- Strict chosen with a start date in the past governs from today; earlier days are lenient (crossable by hand, no bulk catch-up) — otherwise every past day is missed on day one and shift is blocked forever — cost if wrong: change `ModeTimeline.Starting`.
- A strict yesterday before noon neither breaks the streak nor blocks Shift: it can still be crossed (changed in review; it used to block Shift, which made the "missed day" message wrong) — cost if wrong: one condition in `TrackingRules.CanShift`.
- Shift is blocked only while today's mode is strict, and only by misses on strict days: switching to lenient (as the dialog suggests) lifts it, and lenient-era misses never block (review fix: it used to ignore today's mode, so the block outlived the switch) — cost if wrong: one condition in `CanShift`.
- A graced day keeps the streak alive but doesn't add to it ("xx.x" is 3, not 4) — the streak counts days done — cost if wrong: one line in `StreakCalculator`.
- Lenient's new grace day also changes existing programs' streaks (they become lenient, which now includes grace) — that's the spec's "today's behaviour + one grace day" — cost if wrong: existing users see a longer flame; no data changes.
- Uncrossing is still allowed in strict, even on a day that then can't be re-crossed, but it now says so: the Calendar's confirmation reads "strict mode won't let you cross it off again", and the day sheet (already a ContentDialog, which can't open a second one) shows that note inline under a session marked to uncross — cost if wrong: add a `CanCross` check to uncross.
- A drawing finished after noon for a strict yesterday isn't saved; a dialog says strict closed the day ("Too late to cross off yesterday") instead of the drawing vanishing — cost if wrong: strings only.
- The noon/midnight refresh timer is computed through the time zone (real time to the next boundary), and window activation refreshes when a noon or midnight passed since the last refresh — cost if wrong: an hour-late lock on DST days, or a stale yesterday after resume.
- The mode history is part of the enrollment row, so two devices switching offline resolve by whole-row last writer wins, like every other column on that row — cost if wrong: one device's switch is lost; it can be switched again.
- `InMemorySyncServer` replaces whole rows while PostgREST's merge-duplicates updates only the columns sent; the only difference is an older client omitting `mode`, which the fake can't model — cost if wrong: none in tests; documented here.
- A time zone change while the app runs isn't picked up until the next refresh, same as the existing "today" — cost if wrong: the noon lock moves by the zone difference until then.
- A stray re-indent and encoding change in `CrossingCoordinator.cs` from the first commits was reverted (own `chore` commit) — cost if wrong: none.
- A fractional shift is coerced to whole days (half away from zero), not refused, so the value always equals what the box shows — refusing left the button disabled under a rounded number — cost if wrong: one method in `ScheduleShift`.
- In strict, Shift explains why it can't shift (a dialog) instead of being disabled — a disabled button can't say why — cost if wrong: bind `IsEnabled`.
- The mode picker is `RadioButtons` with a caption per option (per `/winui-design`: 2-3 exclusive options), the same control on the program page and in the Calendar's change dialog — cost if wrong: XAML only.
- Changing the mode is not paywalled and works for every active program except a read-only one after a lapse — accountability is never paywalled — cost if wrong: none expected.
- Older clients never send `mode`, so their pushes keep the stored mode and they run the program as lenient — acceptable for a transition window — cost if wrong: a strict program is lenient on a stale device until it updates.

## #126 fix: Today panel and Calendar header overlap on narrow screens

| Decision | Why | Cost if wrong |
| --- | --- | --- |
| 60% cap, not a content-sized panel | One session fits on 640 px; more than that scrolls inside the panel, and the grid keeps a usable height | Phones under about 560 px high clip the first card's bottom edge (the button stays visible) |
| Hairline under the panel | Cheapest cue that the cut is a scroll edge | Mild visual weight |
| Hide "Best" below 360 px window width | Better than a truncated number; the current streak stays | Longest streak not visible on tiny phones |

## #127 feat: publisher, official links and independence statement for programs (#125)

| Decision | Why | Cost if wrong |
|---|---|---|
| Reuse the existing `ILauncherService` instead of a new `ILinkLauncher` | It already is the small Core interface the head implements with `Launcher.LaunchUriAsync` | None |
| BODi programs get only `official` (the program page is also where it streams) | Two identical buttons would be noise; the VM also drops repeated URLs | If Martin wants a "Stream" label on BODi, add `stream` with the same URL and relabel |
| `publisher` is required by the validator, not by the model | Custom programs have none, and the record keeps a default so existing code compiles | An old cached revision without a publisher is dropped on load and the bundled one wins |
| 30-day squat challenge: publisher "Unknown (public challenge)", no links | No identifiable owner; I would not invent one | The line reads oddly there; replace the value if an owner turns up |
| 7-Minute Workout: publisher "Chris Jordan and Brett Klika", link is the DOI of the ACSM Health & Fitness Journal article | That is the origin of the circuit | Authors are not a company, so the "not affiliated" line is slightly pedantic |
| All 33 revisions bumped | The delivery rules refuse changed JSON under an old revision | Pinned enrollments keep their old revision; nothing else |
| Czech notice puts the publisher in parentheses | Czech would need the name declined ("s BODi", "s Halem Higdonem") | Reads a little formal |
| Did not add a notice to the Calendar header menu | Issue says "without cluttering daily use"; the Watch link plus the About text cover Today and the day sheet | Easy to add if wanted |

## #132 feat: playful animated emoji (Noto, CC BY 4.0) with credits

| Decision | Why | Cost if wrong |
|---|---|---|
| Noto animations only; Fluent Emoji approved but not bundled | One format, one player; Noto is the only verified-license *animated* set; Fluent is static and would need SVG support | A later PR adds Fluent icons; nothing to undo |
| Files kept byte-for-byte, only renamed | CC BY needs modifications disclosed; none is simplest, and the SHA-256 in the notices proves it | None |
| High contrast: hide the emoji; the streak flame falls back to the vector `Path` in system colours | Emoji colours ignore the user's palette; the flame carries meaning next to the streak, the others are pure decoration | An empty-state picture missing in HC, which the text covers anyway |
| Today panel keeps the static vector flame | It can list several programs; a column of looping flames is not "calm daily use". The Calendar header carries the one live flame | Martin may want it animated there too: one XAML swap |
| Milestone party popper *with* the existing confetti, not instead | Small (72 px), plays once, centered over the headline; with reduced motion confetti is off and the still popper is the only celebration left, which is the point | If it reads as noisy, drop the confetti or the popper in one line |
| A failed animation shows the static Noto emoji (player `FallbackContent`) and logs a warning; the `Fallback` element is for high contrast only | WinUI's own failure path; never an empty box, on any head | A still emoji where an animation should play, but visible in the log |
| Achievement badges skipped | #120 is not on `main` | Follow-up once it lands |
| Win2D pinned to 1.4.0 instead of Lottie-Windows' 1.0.5.1 | 1.0.5.1 only has `win10-*` RID natives, which `win-x64` builds never pick up | Lottie-Windows was built against 1.0.5.1's projection; the coordinator's WinUI run is the check. +1.7 MB native per architecture |

## #140 feat: three strikes

| Decision | Why | Cost if wrong |
|---|---|---|
| Can be turned **on** mid-program (counts from that day), **off only while there are zero strikes** | Off with a strike would be the escape hatch from the third strike | Someone at 0 strikes can still toggle off/on, which moves the start day to today (only frees a strict yesterday that's still open before noon) |
| **Strikes are permanent** (Martin, 2026-12-12): a day not crossed off by noon the next day is a strike for good, even if crossed later; judged by the cross's own `CompletedAt` | Accountability can't be undone by catching up | A device clock that is far off stamps crosses early or late |
| A day closes for strikes at 12:00 local the next day in **both** modes (coordinator) | Strict already closes then; lenient gets the same "forgot to tick it last night" buffer | Lenient users who tick days off a day later than that get strikes |
| Backfilled crosses count as in time though their `CompletedAt` is when they were made | They record days done before the app (catch-up days are before the strikes start anyway; an added finished program is already ended) | — |
| Only days the rule counts spend the lenient grace: a miss before strikes were on, or while read-only, counts for nothing (changed from "grace spent before stays spent") | A paused week mustn't cost the grace of the days around it (never lose unfairly) | Turning it on mid-week gives that week a fresh grace day |
| **Read-only days never count** (coordinator, C2): the first check that sees a strikes program read-only stores `StrikesPausedOn` = today and the strike day indexes so far in `StrikesCarried`; once writable, `StrikesSince` = today and the pause clears; total = carried + new | It can't be crossed, so it can't be held to it; earned strikes stay | A program read-only before the app noticed (app not opened) is paused from the day it noticed |
| The moment shows once **per user**, not per device (synced `struck-out-shown:{id}` marker, written on dismissal or *Start again*: `seen` / `start-again` / `reopened`), and never for a program already started again | The other device would otherwise see the program silently vanish | One extra synced settings row per struck-out program; an offline device may show it twice (M4, accepted) |
| *Start again* uses an id derived from the failed enrollment (`EnrollmentIds.RestartOf`) | Two devices both tapping Start again write one row, not two programs | None found; a tombstoned row with that id falls back to a fresh id |
| **Stale-device gate** (coordinator, C1a): signed in with sync, strike out only after a sync pass that *started* at or after the third strike's cut-off (`ISyncFreshness.LastPassStartedAt`, recorded by `SyncService`); signed out / no sync decides on local data | A device in a drawer must not end a program crossed on time elsewhere and spread it by LWW | Strike-out waits until the device has synced after the cut-off |
| **Reopen on evidence: recount** (coordinator, N1+N2 and the final review): striking out stores the strike days that did it (`strikes_at_end`); a device reopens when recounting every day as of the latest stored strike day's cut-off, with the crosses there are now (each on its own device's clock), gives a different strike set with fewer than three — zone-independent, on the very pull that brings the proof, never without a new cross; covers proof on a lenient day the grace covered. The struck-out moment is held back by the same recount. Never when the user **started** a program at/after the end (n4; a program added as finished — created ended, all crosses backfilled — doesn't count, even ending today: m-c) or took *Start again*. A reopen is a **resume** (R1): the recounted strike days are carried, `StrikesSince` = today | On-time crosses from an offline phone prove it didn't strike out | Ending is no longer strictly one-way; accepted (m-b): a cross already uncrossed elsewhere but not yet pulled can reopen it, and the next check after the pull re-ends it |
| **At most one read-only pause/resume flip per program per local day** (R2): no pause when `StrikesSince` == today, no resume when `StrikesPausedOn` == today | Two devices disagreeing on Pro settle within a day instead of writing on every sync | A real renewal on the lapse day resumes the next day (that day can't strike: it's paused) |
| The confirming sync pass must start **5 minutes** after the cut-off (m2); a held-back third strike says so: counter "3 of 3 strikes, the third pending sync" and an InfoBar (m1) | A cross pushed right at noon must be pulled; the user must know why it isn't over | Strike-out waits for the next sync |
| **Switching strikes off is a pause** (Martin, replaces m5 and the N3 confirmation): the strike days so far are carried (off is only allowed at 0 strikes, so normally none), the days while off never count, back on counts from that day; the mode dialog's note says so. `SetStrikesAsync`/`SetModeAsync` stamp `WeekStart ??= culture` (R3) | Leniency, Martin's call | Accepted side effect: off→on before noon lets a missed strict yesterday go |
| The `start-again` marker is written only after the restart succeeded (m3) | A failed restart must leave the moment and a reopen possible | — |
| Accepted: crosses without an offset (from v8) are in time until the end of D+1 (m4), m6, m7, n5 | — | — |
| Idempotent ending (`FailEnrollmentAsync` re-reads inside the write, only ends an active row with strikes on) | Two devices that both count three agree, nothing pushed again | — |
| A row revived by LWW after a restart exists is ended again, read-only or not (M1) | Otherwise a read-only revived row stays active forever | One extra end write |
| Lateness on the crossing device's clock: each completion stores `completed_offset_minutes`; rows without it are in time if `CompletedOn <= day + 1` (I1) | The answer mustn't depend on where it's counted | A far-off device clock stamps crosses early or late |
| The program stores its week start (`week_start`) at start; legacy programs fall back to the current culture; used for strikes **and** the streak grace (I2) | A cs-CZ phone and an en-US laptop must agree | Legacy programs can still differ across cultures |
| Start again on a device that hasn't pulled the restart row writes over it (M2) | Rare: same program, same day | Accepted |
| `end_reason` check added on the server | Mirrors `mode`'s check | A future reason needs a migration |
| Start again uses the program's latest revision | Same as starting it from Programs | — |

**Older clients** (storage v8) never send the new columns, so they don't clear them, but they show a struck-out program as *Finished* in History (their code maps anything but Abandoned to Finished) and never strike out themselves.
