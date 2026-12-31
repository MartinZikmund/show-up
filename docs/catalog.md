# Program catalog

How the bundled workout programs are checked, what the files look like, and how to fix a mistake.

## Verification levels

- **official**: every day matches a calendar the program publisher released (PDF, coaching guide, NHS page).
- **community**: no usable official calendar exists, so at least two independent public pages agree on every day.

Each program file lists its sources and the date it was verified. The per-program table, with fixes the verifier made, is in [`catalog/VERIFICATION.md`](../catalog/VERIFICATION.md). When sources conflict, we hold the program rather than guess.

## Product choices

These are ours, not the source's:

- **7-Minute Workout** repeats the same circuit for 30 days.
- **10 Rounds** has two rest days after each five-workout week; the official calendar only says "rest two days a week".
- **Couch to 5K** is our weekday layout of the NHS plan: Run, Rest, Run, Rest, Run, Rest, Rest.
- **P90X2** uses the official minimum phase lengths.
- **80 Day Obsession** has ten Sundays the calendar leaves unnumbered (after Day 20), so its 80 numbered days run over 90 calendar days. Most workout lengths change by more than five minutes from week to week, so those workouts carry none.
- **21 Day Fix Real Time** encodes the calendar's "Bonus" 10-minute ab workouts as optional sessions.
- **Ab Maximizer** and **Hybrid** are extra tracks on Insanity MAX:30 and Core De Force. Where the calendar says to do Ab Attack:10 if you lack a workout, that is an alternate.
- **22 Minute Hard Corps** offers the Deluxe kit's Special Ops workouts as alternates. Hell Week is a track of its own, to do after the eight weeks.
- **Transform :20** starts on Day 1; the calendar's Day 0 is only for photos. Its bonus workouts with weights "can be added to any day", so they are not in the schedule.
- **Hal Higdon** plans use the miles tables. His "rest or run/walk", "run or cross" and "rest or easy run" days are the first option with the other as an alternate. Cross-training days are a generic "Cross-training" workout.
- **Names** of programs and workouts are shown as the publisher wrote them, in every language. The one exception is the `rest` workout: `CatalogService` gives it the app's own word ("Rest", "Volno").
- **Caroline Girvan EPIC** plans have one workout per scheduled day (named as printed in her guide). "Rest day / active rest day" is rest with an active rest alternate.

## File format

- `catalog/workouts.json`: every workout (`id`, `name`, `durationMinutes`, `kind`, `family`, optional `metrics`), described by [`catalog/schema/workouts.schema.json`](../catalog/schema/workouts.schema.json).
- **Running workouts** need "Run", "Race", a distance like "10K" or intervals like "8 x 400 m" in their name: that is how the Programs page tells running plans from other cardio ([programs.md](./programs.md#a-programs-type)).
- **Metrics** are the numbers a program asks you to write down: `{ "id": "power-jacks", "name": "Power Jacks", "unit": "reps" }`. Units: `reps`, `count`, `seconds`, `duration` (typed `mm:ss`, stored as seconds), `weight`, `distance`, `text`. `higherIsBetter` (default `true`) colours the deltas in the results table. Ids must be unique within a workout. Only add metrics an official worksheet asks for, with the source in `catalog/VERIFICATION.md`.
- `catalog/programs/<id>.json`: one program, validated by [`catalog/schema/program.schema.json`](../catalog/schema/program.schema.json) and by `CatalogValidator` in `ShowUp.Core.Catalog`.
- A program has tracks, tracks have phases, phases have weeks, weeks have days, days have sessions. A session is `{ "workoutId": "...", "alternates": [...], "optional": true, "streamUrl": "https://..." }`; everything but `workoutId` can be left out.
- **Optional sessions** (for example T25's second Friday workout) can be crossed off but never count toward completing the day, streaks or missed days. A day with only optional sessions behaves like a rest day.

- **Workout ids are append-only.** Custom programs and enrollments pin them. `catalog/workout-ids.lock` lists every id, sorted; `CatalogFolderTests` fails if one disappears from `workouts.json`, and also if a new one isn't appended to the lock. If a program is saved with an id that later vanishes anyway, it still loads and shows an "Unknown workout" placeholder (logged as a warning).

`CatalogFolderTests.CatalogFolder_AllFiles_AreValid` parses and validates the whole folder on every test run.

## Publisher and links

Show Up is independent of the companies behind the programs, and points people to them.

- `publisher` (required on every catalog program): who makes it, e.g. `BODi`, `Hal Higdon`, `Caroline Girvan`, `NHS`. Custom programs have none. Where nobody owns the program (the 30-day squat challenge) it is `Public challenge`. The tile shows it right above the name, so the name must not repeat it (`EPIC III`, not `EPIC III (Caroline Girvan)`).
- `links` (optional): `official` (the program's own page), `stream` (where to watch it) and `buy` (where to buy it). Each key is optional and leaving one out beats guessing. For BODi programs the program page is both official and streaming, so only `official` is set.
- Workouts can carry `streamUrl`: that exact workout on the publisher's own channel. The Today cards and the day sheet show a "Watch" link when it is set.
- Sessions can carry `streamUrl` too, and it wins over the workout's. Use it when a program films the same workout anew each week (LIIFT4, 80 Day Obsession, 9 Week Control Freak, the 10 Rounds lifts, 21 Day Fix Real Time, 4 Weeks for Every Body, Transform :20, Morning Meltdown 100), and leave the workout's own empty so nobody lands on the wrong week.
- BODi workout links are what its Share button gives: the program page plus `?slug=<workout>`. They need a BODi membership to play; an unknown slug opens the plain program page.
- **Rules**, all in `LinkRules` and enforced by `CatalogValidator`: absolute `https` only; no affiliate or tracking query keys (`ref`, `tag`, `aff*`, `utm_*`); the publisher's own or an authorized store or streaming service, never an affiliate.
- **Every URL is checked and logged.** It must answer HTTP 200 after redirects, and the check date and notes go in the Links section of [`catalog/VERIFICATION.md`](../catalog/VERIFICATION.md) (`CatalogFolderTests` fails if a program link is missing there). Some sites (BODi) answer 200 for any path, so also check the page title names the program.
- Changing links (a session's `streamUrl` included) is a program change: bump `revision` (see [catalog-delivery.md](./catalog-delivery.md)). A changed workout `streamUrl` rides along in the next publish.

## Intensity

`intensity` (required on every catalog program) is `easy`, `moderate`, `hard` or `veryHard`. Where the publisher states a
level, it decides: "Beginner" is at most `moderate`, "Intermediate" is `hard`. Hal Higdon is the only one who does. The
rest are **our own rating**, for someone who exercises now and then:

- `easy`: starts from walking or a first run, with a rest day after nearly every workout.
- `moderate`: short or low-impact sessions, or ones where you set the pace and the weight.
- `hard`: regular lifting or interval training that assumes you already train.
- `veryHard`: all-out intervals, or an hour or more nearly every day. Sold as an extreme program.

Changing a rating is a program change: bump `revision`.

## Proposing a correction

Open an issue with the [bug report template](https://github.com/MartinZikmund/show-up/issues/new?template=bug-report.yml) and link the source that shows the right day. Official calendars win over community pages.

## Programs

Official: Insanity, Insanity MAX:30 (Max Out, Ab Maximizer), Insanity Asylum Vol. 1 and 2, Insanity Unhinged (100 and 50 day), P90X2, P90X3 (Classic, Lean, Mass, Doubles, Elite), 21 Day Fix (Standard, Doubles), 21 Day Fix Extreme, 21 Day Fix Real Time (Standard, Doubles), 80 Day Obsession, Body Beast (Huge, Lean), Focus T25 (Alpha + Beta, Gamma, Gamma: Pure Strength Hybrid), LIIFT4, 9 Week Control Freak, Hip Hop Abs, Core De Force (Original, Hybrid, Deluxe), 10 Rounds, PiYo (Classic, Strength, P90X3 Hybrid, T25 Hybrid), Shift Shop (Proving Grounds, Hybrid), 22 Minute Hard Corps (8 Weeks, Hell Week), 4 Weeks for Every Body, Transform :20, Morning Meltdown 100 (100 Days, with doubles, 60 Days), Couch to 5K, Hal Higdon (Novice 5K, Intermediate 5K, Novice 10K, Intermediate 10K, Novice 1 Half Marathon, Novice 1 Marathon), Caroline Girvan (EPIC Heat, EPIC I, EPIC III, EPIC Endgame).

Community: Shaun Week, P90X (Classic), 30-Day Squat Challenge, 7-Minute Workout (30 days).

## Held programs

Tracked as issues labelled `catalog`:

- P90X Lean: sources disagree on Day 5 of the recovery weeks and the official PDF is blank.
- P90X Doubles and P90X3 Elite Doubles: no official week-by-week source.
- Insanity (original) Ab Maximizer and Deluxe swaps.
- 30-day plank and push-up challenges: sources disagree.
- Hip Hop Abs 30-day calendar.
- EPIC II (Caroline Girvan): Week 10 Friday is printed "to be confirmed" ([#109](https://github.com/MartinZikmund/show-up/issues/109)).
