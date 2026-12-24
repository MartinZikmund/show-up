# Show Up — Plan 6: After the first play-test

> **For agentic workers:** implement your task with TDD (superpowers:test-driven-development), in your own worktree and branch, then open one PR per task. Record every decision you make on Martin's behalf as one line in your PR description under **Rulings** (`decision — why — cost if wrong`); the coordinator copies them into `docs/superpowers/handoff/plan6-rulings.md`.

**Goal:** Martin's play-test feedback (#101–#105), the two store blockers (#95, #96), more catalog (#107, #88, #36–#45), achievements (#21) and the SDK upgrade (#108).

**Martin's decisions (2026-12-11):** #105 strict and lenient, both combined (Task E); #58 merge Today into Calendar (Task F); #106 sync becomes Free (Task G); #23 design spec only, no code (Task H).

**Still waits on Martin:** #106's hosted Supabase project, SMTP and secrets.

## Global constraints

- Everything in `AGENTS.md` and `.claude/rules/*` applies: TDD in `ShowUp.Core.Tests`; **a fix and its test are separate commits (fix first)**; every user-facing string in **both** `src/ShowUp/Strings/en` and `cs` resw; feature docs in `docs/<topic>.md` plus one line in `docs/README.md`, never prose in `README.md`; no new Uno.Extensions / Uno Toolkit / Uno Themes dependency; Conventional Commits; branch `feature/<issue>-<name>` off `main`.
- .NET 11 SDK is the per-user install: set `DOTNET_ROOT=%LOCALAPPDATA%\Microsoft\dotnet` and put it first on `PATH` before any `dotnet` command. Run builds with `MSBUILDDISABLENODEREUSE=1` (other builds run in parallel on this machine). Never kill dotnet processes you didn't start.
- XAML changes: `dotnet xstyler -c Settings.XamlStyler -r -d ./src` before committing.
- A storage change is a **new numbered step** in `Migrations.cs` (never edit a shipped one) plus a row in `docs/storage.md`. A synced column also needs a new file in `supabase/migrations/`, the row class in `Sync/SyncRows.cs`, and the mapping in `SyncEngine`. Two tasks below add migrations: whoever merges second renumbers theirs.
- UI changes are seen running before the task is done: the Windows head through `/run-winui-app`, **in the Windows Sandbox** (`winapp run --on sandbox --detach`, `winapp ui ... --on sandbox`, `winapp target screenshot sandbox`); only fall back to the local desktop when the sandbox can't do it, and say so. Screenshots go in the PR (`gh pr create --attach`), after you have looked at every one: nothing but the app may be visible.
- Accountability is never paywalled. Reuse existing gates (`FeatureGate`, `ProFeature`) instead of adding new ones.

## Task U — Upgrade (#108)

Uno.Sdk `7.1.0-dev.36` → `7.1.0-dev.72`, .NET SDK `11.0.100` → `11.0.101` (install it user-local with `dotnet-install.ps1 -Channel 11.0 -InstallDir $env:LOCALAPPDATA\Microsoft\dotnet` if missing), bump packages in `src/Directory.Packages.props` that have newer compatible versions, and check `.claude/skills/upgrade-from-template` for template follow-ups. Done when the Core tests pass, the Desktop and Windows heads build, and the packaged Windows smoke launch (`docs/windows-packaging.md`) still runs. Merges first; the other branches rebase onto it.

## Task A — The pen: color in the dialog, sharper edges, thickness (#103, #104)

- **Color:** a compact swatch row in the drawing dialog (`CrossMomentOverlay` around `InkPad`) using the existing `MarkerColor` palette. It **changes the same global marker color setting** as Settings (synced personalization), so drawn and generated crosses always match. Respect `SettingsViewModel.CanChangeMarkerColor`'s gate the same way Settings does. Keyboard and screen reader reachable, and it must not steal the "Do it for me" default focus.
- **Thickness:** a new synced personalization setting `PenThickness { Thin, Medium, Thick }` (default Medium = today's width; Thin ≈ 0.6×, Thick ≈ 1.5×), applied at render time to drawn ink (`InkView`) and the generated X (`MarkerCrossControl.StrokeThicknessScale`). Chosen in the dialog next to the color and in Settings > Crossing off. No change to the `InkCodec` format.
- **Sharper:** drop the round felt-tip look: flat caps and bevel or miter joins, a tighter bleed. Tune by screenshot on paper and chalkboard themes, before and after in the PR. `InkScore` ("does it count") must not depend on thickness.
- Docs: `docs/marking.md`, `docs/theme.md`.

## Task B — Programs from before the app (#101, #102)

- **Storage v7:** `CompletionEntity.Backfilled` (bool, default false), synced (server migration: `completions.backfilled boolean not null default false`). A backfilled completion has no ink, never plays the cross moment, and never triggers a milestone celebration. Otherwise it counts like any cross (statistics, streaks, History).
- **#101 Start a program already in progress:** the start date may go back as far as the track is long (instead of 30 days). If the start is in the past, the Start flow asks how far you've got: *Mark days before today as done* (all), *Up to day N* (a number box, default yesterday's day), or *Leave them empty*. The bulk write is one repository call, in one transaction, crossing each required session (optional sessions stay empty) with `CompletedOn` = that day's scheduled date and `Backfilled = true`.
- **#102 Add a finished program:** History gets *Add a program you finished*: program, track, start date, end date (end ≥ start, end ≤ today; warn without blocking when the span doesn't match the track's length). It creates an enrollment that is already ended (`EndReason.Finished`, `EndedAt` = the end date) and crosses every required session as backfilled, dated start + day index, clamped to the end date. It never becomes the selected or running program and never counts against Free's one-running-program limit.
- Statistics and History treat both like any other crosses. History shows a small *Added later* note on a program whose completions are all backfilled.
- Docs: `docs/programs.md`, `docs/history.md`, `docs/statistics.md`, `docs/storage.md`, `docs/sync.md`.

## Task C — Delete account from inside the app (#95)

- **Server:** a new migration with `public.delete_my_account()` — `security definer`, `set search_path = ''`, deletes `auth.users where id = auth.uid()`, `execute` granted to `authenticated` only, revoked from `public`/`anon`. Every synced table already cascades on `user_id`. Add the matching storage cleanup if any bucket holds user files (none today: check).
- **Client:** `AccountService.DeleteAccountAsync`: call the RPC, then delete **this account's** local rows (signed-out rows stay), clear tokens and the sync cursors, switch to signed out through the existing switch sequence. Offline or failed: nothing local is touched and the error is shown.
- **UI:** Settings → Account → *Delete account*, a confirmation `ContentDialog` that says what goes (the account and everything synced to it, from every device) and that a store subscription has to be cancelled in the store. Destructive button not the default.
- `docs/accounts.md` section, and `docs/privacy.md`: deletion is in-app now (keep the email route as a fallback).

## Task R1 — More programs, including non-Beachbody ones (#107)

Follow `docs/catalog.md` exactly (verification levels, file format, ids locked in `catalog/workout-ids.lock`, sources and date in `catalog/VERIFICATION.md`, hero art through `tools/hero-art`). Aim for 8–12 new programs, non-Beachbody first, each with a clean day-by-day source. Hold any program whose sources conflict, with a GitHub issue per held program like #36. Names nominative only, no publisher art. Catalog tests green.

## Task R2 — Durations and the held programs (#88, #36–#45)

Add `durationMinutes` where an official source (or two independent sources that agree) states it; leave the rest empty. Re-search each held program (#36–#45) for an official or two agreeing sources; add the ones that now verify (Closes), comment with what was found on the ones that still don't. Touch only existing entries in `workouts.json` where possible, so R1 rebases cleanly.

## Task D — Achievements (#21), after Task B merges

Derived, not stored: a pure Core `AchievementCalculator` over completions, enrollments and bonus workouts (no new table, so nothing new to sync). First set: first cross, first full week, first phase, first program finished, 7/30/100-day streaks, a phase with no missed training day, 10/50/100/500 workouts, 10 bonus workouts. Backfilled crosses count toward totals but never toward streak achievements. A badge grid page under History (next to Statistics), Free. A newly earned badge is announced in the cross moment's caption (no second overlay). Docs `docs/achievements.md`.

## Task E — Strict and lenient tracking (#105), after Task B merges

Chosen per program when it starts (the Start flow from Task B), stored on the enrollment (`EnrollmentEntity.Mode`, storage step after B's, synced column + server migration), default **Lenient** (today's behaviour), changeable later from the program's Calendar menu.

- **Strict:** only today can be crossed, plus yesterday until 12:00 local; older days shake like future days do. Shift schedule is unavailable while a missed training day sits behind today. The *already done* backfill (#101) is not offered. Any missed training day breaks the streak.
- **Lenient:** cross any past day, shift, backfill, and **one grace day per calendar week** (culture's first day of week): one missed training day per week does not break the streak.
- The streak logic lives in Core (`Stats/` or `Tracking/`), tested for: grace used once per week, not carried over, DST/year boundary, switching mode mid-program (the new mode applies from that day on; past days keep the result they had).
- Docs: `docs/tracking-modes.md`, links from `docs/calendar.md` and `docs/statistics.md`.

## Task F — Today merges into Calendar (#58)

The bottom tab bar loses Today: 4 tabs (Calendar, Programs, History, Settings), Calendar is the landing page. The Calendar page hosts the existing `TodayPanel` pinned at the top (today's sessions, Cross it off, + Bonus workout), the grid below opens scrolled to the current week. Wide layouts: panel beside the grid instead of above it. No program running: the Calendar empty state, as now. Remove the Today page and its navigation registration; keep its view model logic where `TodayPanel` uses it. Deep links, reminders and notifications that opened Today now open Calendar. Docs: `docs/today.md`, `docs/calendar.md`, `docs/views.md`.

## Task G — Sync is Free (#106)

Remove `ProFeature.CloudSync` from the Pro set: signed-in users sync without Pro. Keep the enum value only if removing it breaks stored data; otherwise remove it. Update the paywall's feature list, the account card status text ("Paused · Sync is a Pro feature" goes), `docs/sync.md`, `docs/entitlements.md`, the store listing (`store/listing/`, both languages: sync stays out of the listing until the hosted project is live) and `docs/privacy.md` if it mentions Pro.

## Task H — Community design spec (#23), no code

`docs/superpowers/specs/2026-12-11-community-design.md`: goals (accountability, not a social network), 2–3 approaches with trade-offs (accountability buddy by invite code, small private groups on the same program, public shared progress), recommendation, data model and RLS on Supabase, privacy (what a buddy sees, opt-in, deleting the account removes it all), moderation and abuse (no free text at first?), notifications, Free vs Pro, store review implications (user-generated content rules), phased plan. For Martin to review.

## Task S — Store screenshots (#96), last

As described in #96, after A, B and D have merged, so the screenshots show the final pen and pages.
