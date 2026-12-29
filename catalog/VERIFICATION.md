# Catalog verification

Adversarial pass on 2026-11-21 (Hal Higdon and Caroline Girvan programs added and checked on 2026-12-11): each program was re-checked cell by cell against its source (official PDFs rendered and compared, community pages saved and cross-read). Programs with `official` verification match a published calendar; `community` ones match at least two independent public pages. Held programs are listed in [docs/catalog.md](../docs/catalog.md).

| Program | Tracks (days) | Level | Primary sources | Verifier notes / fixes |
|---|---|---|---|---|
| insanity | classic (63) | official | [Calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2017/12/INSANITY-Workout-Calendar.pdf) | All 63 cells match. Ab Maximizer page and Deluxe swaps not encoded |
| insanity-max-30 | max-out (56), ab-maximizer (56) | official | [Calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2024/10/insanity-max30-workout-calendar.pdf) | All 8 weeks match on both pages. Ab Maximizer (verified 2026-12-11): Ab Attack:10 on Mon/Wed/Sat of weeks 2-4, Max Out Abs and 360 Abs on Mon/Wed of weeks 3-4, Pulse every Saturday, Cardio Challenge on the last Saturday. The calendar says to do Ab Attack:10 when you lack Max Out Abs or 360 Abs, encoded as alternates. The Insanity (original) Ab Maximizer page is still not encoded |
| insanity-asylum-vol-1 | classic (30) | official | [Calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2024/10/Insanity-the-asylum-workout-calendar-pdf.pdf) | Matches. "Game Day / Overtime" kept as 2 sessions |
| insanity-asylum-vol-2 | classic (28) | official | [Calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2024/10/the-asylum-volume-2-workout-calendar.pdf) | Matches. Week 1 Monday is Agility Tutorial + X Trainer |
| insanity-unhinged | 100-day, 50-day | official | [BODi program materials](https://www.bodi.com/app/programs/insanity-unhinged/program-materials) | Both PDFs match every day. 50-day "Part 1/2" phase names are ours |
| shaun-week | classic (7) | community | [Sorey](https://soreyfitness.com/fitness/shaun-t-week-insane-focus), [Best of Life](https://bestoflifemag.com/?p=24826) | Three sources agree |
| p90x | classic (91) | community | [Sorey](https://soreyfitness.com/fitness/p90x-workout-schedule), [workoutscheduler](https://workoutscheduler.net/calendar/p90x-classic/) | Classic confirmed. Lean held (conflicting sources, official PDF is blank) |
| p90x2 | classic (63) | official | [Schedule PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2024/11/P90X2-workout-schedule-pdf.pdf) | Matches. Phase lengths use the official minimum (3 weeks each) |
| p90x3 | classic, lean, mass, doubles (91), elite (28) | official | [Schedule PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2024/11/P90X3-workout-schedule-pdf.pdf) | All 5 tracks match. Final Fit Test placed as day 91. Doubles "or" days allow either reading |
| 21-day-fix | standard, doubles (21) | official | [Calendar PDF](https://bod-cms-assets.prod.cd.beachbodyondemand.com/bod-cms/wp-content/uploads/2017/03/21D_Calendar.pdf) | Matches, including the doubles table |
| 21-day-fix-extreme | standard (21) | official | [Daily coaching guide](https://images.beachbody.com/coach-office/downloads/toolkit/21DFX/21DFX_DCG_MCT.pdf) | Fixed: weeks 1-2 had plain 21 Day Fix workouts, replaced with the Extreme rotation |
| body-beast | huge, lean (84) | official | [Calendar PDF](https://bod-cms-assets.prod.cd.beachbodyondemand.com/bod-cms/wp-content/uploads/2016/10/BE_Calendar.pdf) | Fixed: Lean week 10 Day 2 is Build: Legs |
| t25 | alpha-beta (70), gamma (28), gamma-hybrid (28) | official | [Alpha/Beta PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2017/12/Focus-T25-Alpha-Workout-Calendar.pdf) | Matches. Friday's second workout is printed optional, encoded `optional: true`. Gamma and its Pure Strength Hybrid (verified 2026-12-29 against the [Gamma PDF](https://cdn.sanity.io/files/eonsdgcj/production/0e6ac8928816e84b99b3c15344ca1f372c115c53.pdf) in BODi's program materials, every cell compared with the PDF text) |
| liift4 | main (56) | official | [Calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2017/12/LIIFT4-Workout-Calendar.pdf) | Matches |
| 9-week-control-freak | main (63) | official | [Calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2017/12/9-Week-Control-Freak-Workout-Calendar.pdf) | Matches the 2020 calendar |
| hip-hop-abs | 8-week (56) | official | [Coaching guide](https://images.beachbody.com/coach-office/downloads/toolkit/hha/hha_weekly_coaching_guide.pdf) | All 8 weekly lists match |
| core-de-force | original (30), hybrid (30), deluxe (30) | official | [Calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2017/12/CORE-DE-FORCE-Calendar-Workout-Schedule.pdf), [Hybrid PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2017/12/CORE-DE-FORCE-Hybrid-Workout-Calendar.pdf) | Days 1-30 match. Hybrid (verified 2026-12-11, rendered and read cell by cell) reuses catalogued Insanity, Asylum, T25, P90X, P90X2 and P90X3 workouts; seven Core De Force exclusives and Master's Hammer and Chisel workouts are new ids. The nightly 5-minute Relief routine is not encoded. Deluxe verified 2026-12-29 against the [Deluxe PDF](https://cdn.sanity.io/files/eonsdgcj/production/a29639e2d431ce869426ac80207ca809778c347d.pdf) in BODi's program materials, every cell compared with the PDF text |
| 10-rounds | main (42) | official | [Calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2017/12/10-Rounds-Workout-Calendar.pdf) | Fixed: two rest days added after each 5-workout week (PDF: "rest two days a week"); their placement is our choice |
| 21-day-fix-real-time | standard, doubles (21) | official | [Real Time calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2017/12/21-Day-Fix-REAL-TIME-Workout-Calendar.pdf) | Verified 2026-12-11 against the rendered PDF. Bonus 10-Minute Fix for Abs on Days 3, 5, 9, 12 encoded `optional`. Doubles Days 15-21 match. Own workout ids (the Real Time order differs from 21 Day Fix; TheTVDB's order is not the official one) |
| 80-day-obsession | main (90 calendar days: 80 numbered + 10 unnumbered rest Sundays) | official | [Calendar PDF](https://bodiblog.wpenginepowered.com/wp-content/uploads/2017/12/80-Day-Obsession-Workout-Calendar.pdf) | Verified 2026-12-11 against the rendered 4-page PDF (Phase 1-3 and Peak Week). Sundays after Day 20 carry no day number on the calendar, so the 80 days span 90 calendar days; Day 7 and 14 are Roll & Release and Stretch & Release. Lengths differ every week (27-62 min), so only the two recovery workouts have a `durationMinutes` |
| couch-to-5k | main (63) | official | [NHS plan](https://www.nhs.uk/better-health/get-active/get-running-with-couch-to-5k/couch-to-5k-running-plan/) | Every interval matches. Weekday layout (Run/Rest/Run/Rest/Run/Rest/Rest) is ours |
| squat-challenge-30 | main (30) | community | [lattelounge](https://www.lattelounge.co.uk/the-30-day-squat-challenge/), [checkli](https://www.checkli.com/checklists/30dayfitness/30-day-squat-challenge) | Three sources agree on all 30 days |
| seven-minute-workout-30 | main (30) | community | [Cleveland Clinic](https://health.clevelandclinic.org/7-minute-workout), [Top End Sports](https://www.topendsports.com/fitness/programs/7min-workout.htm) | Circuit sourced. The 30-day daily repetition is a product decision |
| higdon-novice-5k | main (56) | official | [Hal Higdon Novice 5K](https://www.halhigdon.com/training-programs/5k-training/novice-5k/) | Miles table read from the page HTML, 2026-12-11. "Rest or run/walk" is rest with the run/walk as alternate |
| higdon-intermediate-5k | main (56) | official | [Hal Higdon Intermediate 5K](https://www.halhigdon.com/training-programs/5k-training/intermediate-5k/) | Miles table, all 8 weeks. Week 4 Sunday is the printed "5K Test" |
| higdon-novice-10k | main (56) | official | [Hal Higdon Novice 10K](https://www.halhigdon.com/training-programs/10k-training/novice-10k/) | Miles table, all 8 weeks. Final Sunday is "10K Run" |
| higdon-intermediate-10k | main (56) | official | [Hal Higdon Intermediate 10K](https://www.halhigdon.com/training-programs/10k-training/intermediate-10k/) | Miles table, all 8 weeks. Monday is a run in this plan |
| higdon-novice-1-half-marathon | main (84) | official | [Hal Higdon Novice 1 Half Marathon](https://www.halhigdon.com/training-programs/half-marathon-training/novice-1-half-marathon/) | Miles table, all 12 weeks. "N mi run or cross" is the run with cross-training as alternate; "Rest or easy run" is rest with the easy run as alternate |
| higdon-novice-1-marathon | main (126) | official | [Hal Higdon Novice 1 Marathon](https://www.halhigdon.com/training-programs/marathon-training/novice-1-marathon/) | Miles table, all 18 weeks. Saturday cells are bare numbers (long run in miles); Sunday is "Cross" |
| piyo | classic, strength, p90x3-hybrid, t25-hybrid (56 each) | official | [Calendar PDF](https://cdn.sanity.io/files/eonsdgcj/production/429893785e89b0743ab4713097c4e9254803d870.pdf), [P90X3 hybrid PDF](https://cdn.sanity.io/files/eonsdgcj/production/894100a10bee207b4dbe8ef03fb863453e617a68.pdf), [T25 hybrid PDF](https://cdn.sanity.io/files/eonsdgcj/production/2039d49d9fe433a14b3704661c8309593f184ef3.pdf) | Verified 2026-12-29, every cell compared with the PDF text. All four match. "Core or Hardcore on the Floor" and the like are the first option with the other as alternate |
| shift-shop | main (28), hybrid (21) | official | [Calendar PDF](https://cdn.sanity.io/files/eonsdgcj/production/4e4db2ff926e829fb4685aec34686148db8d56fb.pdf), [Hybrid PDF](https://cdn.sanity.io/files/eonsdgcj/production/9b0b7e4818b4c8a44a3eeb7587e39a1f8a1f7d6d.pdf) | Verified 2026-12-29, every cell compared with the PDF text. Both match. The main track starts with the prep week. The maintenance week ("any speed", "any strength") is not encoded. "Speed :50" and "Strength :50" are BODi's Super Speed :50 and Super Strength :50 |
| 22-minute-hard-corps | main (56), hell-week (7) | official | [Calendar PDF](https://cdn.sanity.io/files/eonsdgcj/production/521c934e6b26e85d68d6084fe8356c9296bda898.pdf), [Hell Week PDF](https://cdn.sanity.io/files/eonsdgcj/production/a7a2e6fbba35267e8c04ba87ef94cc108c320ae8.pdf) | Verified 2026-12-29, every cell compared with the PDF text. Both match. Starred core workouts are `optional: true`; "or Special Ops" is an alternate. The PT Fit Test sits on the two Sundays it is printed on |
| 4-weeks-for-every-body | main (28) | official | [Calendar PDF](https://cdn.sanity.io/files/eonsdgcj/production/9bfa730e0deb243ad6ff67a8e1a4f9f903c45a07.pdf) | Verified 2026-12-29, every cell compared with the PDF text. Matches |
| transform-20 | main (42) | official | [Hybrid Wall Calendar/Tracker PDF](https://cdn.sanity.io/files/eonsdgcj/production/cdf42caa8f28336a5b7032ec329d78afc2923a3f.pdf) | Verified 2026-12-29, every cell compared with the PDF text. Days 1-42 match (Day 0 is photos only). Bonus workouts with weights (Built Stronger, Rip 'N Cut) name no day and are not encoded |
| morning-meltdown-100 | 100-day (100), 100-day-doubles (100), 60-day-doubles (60) | official | [Wall calendar PDF](https://cdn.sanity.io/files/eonsdgcj/production/30a4d33c730d6fccd66b3c5c57d49e6be761ba7b.pdf), [100 days with doubles PDF](https://cdn.sanity.io/files/eonsdgcj/production/a5a560ede645cf8e96392d293b269cab457968a3.pdf), [60 days with doubles PDF](https://cdn.sanity.io/files/eonsdgcj/production/5250f37c8452ba64d752acf63b90aab06d538927.pdf) | Verified 2026-12-29, every cell compared with the PDF text. The two doubles calendars match. The wall calendar prints numbers only; the names are those of the numbered videos |
| epic-heat | main (70) | official | [EPIC Heat guide, p. 39](https://carolinegirvan.com/epic-heat-program.pdf) | All 10 weeks. Cell text read by position from the PDF (week labels sit under each row). Thursday "Rest day / active rest day" is rest with an active rest alternate. 30 minutes each, per the guide cover |
| epic-i | main (70) | official | [EPIC program guide, p. 25](https://carolinegirvan.com/epic-program.pdf) | All 10 weeks, Monday to Sunday. Source typo "ISOMETIRC", "DYMANIC" fixed in workout names |
| epic-iii | main (70) | official | [EPIC III guide, p. 41](https://carolinegirvan.com/epic3guide.pdf) | All 10 weeks. Thursday "Active / rest day" is rest with an active rest alternate |
| epic-endgame | main (70) | official | [EPIC Endgame guide, p. 43](https://carolinegirvan.com/endgame-guide.pdf) | All 10 weeks. Thursday "Active / rest day" is rest with an active rest alternate |

## Durations (workout lengths)

Added 2026-12-11 for #88. Official source, or two independent sources that agree; everything else stays empty. 180 of 270 non-rest workouts had none; coverage was 126 of 294 after that pass. Since 2026-12-24 the EPIC lengths are in too, and since 2026-12-29 the BODi ones: 79 of 630 workouts have none, rest and the running and squat sessions among them.

| Workouts | Minutes | Level | Sources |
|---|---|---|---|
| Asylum Vol. 1: Fit Test, Speed & Agility, Vertical Plyo, Relief, Strength, Game Day, Overtime, Back to Core | 25, 45, 40, 25, 50, 60, 15, 45 | official | [Asylum fitness guide](https://cdn.sanity.io/files/eonsdgcj/production/5a06a17beb16dd99df1145539f5d9ecd2c27898f.pdf) ("Approx. min.") |
| MAX:30 Pulse | 20 | official | [Max Out guide](https://cdn.sanity.io/files/eonsdgcj/production/540d8e66e9d573cf70867c4f1d5d86bbbaf95ba0.pdf) ("TRT 20 min.") |
| P90X3 X3 Ab Ripper, Fit Test | 15, 40 | official | [P90X3 Fitness Guide](https://res.cloudinary.com/beachbody/image/upload/v1421088101/P90X3_FitnessGuide_P90X3FitnessGuide_ofpctw.pdf) ("15-minute trunk burner"; Fit Test "takes approximately 40 minutes") |
| P90X2: all 12 workouts | 53-68 | community | [Sorey](https://soreyfitness.com/fitness/p90x2) and [TheTVDB](https://thetvdb.com/series/p90x2/seasons/dvd/2) agree on every one |
| EPIC I, III and Endgame: all 150 (added 2026-12-24) | 32-68 | official | The length YouTube shows in Caroline Girvan's own playlists ([EPIC I](https://www.youtube.com/playlist?list=PLhu1QCKrfgPW3VAMHM-wefcO4ZyXf6cwt), [EPIC III](https://www.youtube.com/playlist?list=PLhu1QCKrfgPXAMz4TJv5Ub4IFvdXjuFXy), [Endgame](https://www.youtube.com/playlist?list=PLhu1QCKrfgPUj7yv484Qhtm-mLZvilnbL)), rounded to the nearest minute. Matched on the day number in the video title, and every title compared with our name for that day. EPIC Heat keeps the 30 minutes its guide states; its videos run about 38 with warm-up and cool-down |
| Insanity Cardio Power & Resistance, Max Interval Plyo | 40, 55 | community | [Healthline](https://www.healthline.com/health/insanity-workout), [Sorey](https://soreyfitness.com/fitness/insanity-calendar-schedule), SquatWolf |
| T25 Gamma: 4 workouts (added 2026-12-29) | 25 | official | The 25 minutes the program states; the videos run 28 to 31 with intro and cool-down |
| Core De Force Deluxe: Agility Strength, Agility Power, MMA Kick Butt (added 2026-12-29) | 37, 27, 38 | official | The length of the video on BODi's program page |
| PiYo, Shift Shop, 22 Minute Hard Corps, 4 Weeks for Every Body, Transform :20, Morning Meltdown 100: 64 workouts (added 2026-12-29) | 10-66 | official | The length of the video on BODi's program page; the median where the videos change but stay within 5 minutes. Shift Shop's names count the work only: Speed :25 runs 30 minutes with its warm-up and cool-down |
| BODi: 137 workouts that had no length (added 2026-12-29) | 13-94 | official | The length of the video on the program's own BODi page (needs a membership), rounded to the nearest minute, read from the same video each workout links to. Where the video changes from week to week and the lengths are at most 5 minutes apart, the median |
| Insanity Cardio Abs, Cardio Recovery, Fit Test, Plyometric Cardio Circuit (corrected 2026-12-29) | 18, 34, 27, 43 | official | The same BODi pages. They replace 20, 40, 30 and 40 from earlier reference data |

Left empty on purpose: nine workouts whose weekly videos are more than 5 minutes apart (Transform :20 Balanced, 10 Rounds Lift Lower and Upper Body, 9 Week Control Freak Total Body Tone, and 80 Day Obsession AAA, Booty, Cardio Core, Cardio Flow and Legs), the Unhinged and 22 Minute Hard Corps fit tests (no video), and squat challenge sets (not workouts with a length).

Where a program states a length, that one stays even if the video runs a few minutes longer with its intro and cool-down: 25 for T25, 30 for P90X3, MAX:30 and 21 Day Fix.

Pure Cardio is the last older Insanity id whose length comes from earlier reference data; the BODi video agrees with it.

## Tracked results (workout metrics)

Verified on 2026-11-21 against the official program materials on BODi (`/app/programs/<slug>/program-materials`). Every metric below is `official`; anything a worksheet tracks that is granular or subjective (body measurements, dumbbell weight per move, energy, soreness) is skipped.

| Workout | Metrics | Source | Notes |
|---|---|---|---|
| insanity-fit-test | 8 moves, reps: Switch Kicks, Power Jacks, Power Knees, Power Jumps, Globe Jumps, Suicide Jumps, Push-up Jacks, Low Plank Oblique | [Fit Test card (SAN_FitTest.pdf)](https://cdn.sanity.io/files/eonsdgcj/production/422a773669fc8108161ec14b7cf2ab5e0355e656.pdf), [program materials](https://www.bodi.com/app/programs/insanity/program-materials) | As many reps as you can in 1 minute, recorded after every move. Switch Kicks: 2 kicks = 1 rep; Globe Jumps: 4 jumps = 1 rep. The card's Day 1/15/36/50/63 are column headers only |
| insanity-max-30: cardio-challenge, tabata-power, sweat-intervals, tabata-strength, friday-fight-round-1, friday-fight-round-2, max-out-cardio, max-out-power, max-out-sweat, max-out-strength | Max Out Time (mm:ss) | [Max Out Guide (IM_FitnessGuide)](https://cdn.sanity.io/files/eonsdgcj/production/540d8e66e9d573cf70867c4f1d5d86bbbaf95ba0.pdf) pp. 3, 9-10, 14; [Bodi blog](https://www.bodi.com/blog/insanity-workout-calendars) | "The first time you stop or fail during the workout is your MAX OUT TIME", "do this every day for every workout". Friday Fight is included (the guide's own example). Pulse and Ab Attack get no metric |
| insanity-asylum-fit-test | 9 moves, reps (Agility Heisman ... Agility Bear Crawl; "Pull-ups/Push-ups" is one row, as printed) | [ASY_Worksheet.pdf](https://cdn.sanity.io/files/eonsdgcj/production/db0240ba7e65de064b72a68c87e021ad3b7ed6f8.pdf) p. 17, [fitness guide](https://cdn.sanity.io/files/eonsdgcj/production/5a06a17beb16dd99df1145539f5d9ecd2c27898f.pdf) | "Mark down the number of reps you can do for each exercise", Day 1/15/30 |
| insanity-asylum-2-championship-fit-test | Number of Sudden Death Rotations (count) | [A2_Worksheets.pdf](https://cdn.sanity.io/files/eonsdgcj/production/3e4f1a465807b4c6239bdc3438581b1e19466b8f.pdf) p. 2 | 3-minute Sudden Death OT after Championship each week; "record the number of rounds you complete" |
| insanity-unhinged-fit-test | 6 moves: Hand Release Push Ups, Halo Reverse Lunges, Burpee, Single-Leg V-Ups (reps); Renegade Row and Thrusters (weight + reps each) | [Unhinged Fit Test PDF](https://cdn.sanity.io/files/eonsdgcj/production/2397ad92b72c378f92b6947b84115c10f22f807f.pdf) | Taken at the start, the end of each phase and the end. The calendar has no Fit Test day, so the workout is not scheduled: log it as a bonus workout and it joins the results table |
| transform-20: burn, faster, stronger, powerful, cut, balanced, cut-shaun-a-thon | The three Transformers of each workout (nine for the Shaun-A-Thon), reps | [Hybrid Wall Calendar/Tracker](https://cdn.sanity.io/files/eonsdgcj/production/cdf42caa8f28336a5b7032ec329d78afc2923a3f.pdf) | Added 2026-12-29. One-minute moves. Printed abbreviations written out: "OBL" is Oblique, "HAND REL" is Hand Release |

Not researched yet: Focus T25, P90X3, 21 Day Fix.

## Links

Publisher and official links per program, checked on 2026-12-12: every URL answered HTTP 200 after redirects (`curl -L`, plain browser User-Agent). Only the publisher's own site or an authorized streaming service; no affiliate or tracking parameters (`CatalogValidator` rejects `ref`, `aff*`, `utm_*`, `tag`). A key is left out rather than guessed, and `CatalogFolderTests` fails if a link in `catalog/programs/` is missing from this table.

For BODi programs the program page is both the official page and where it streams, so only `official` is set. Hal Higdon and the NHS publish the plan, not a video library or shop that fits `stream` or `buy`; Caroline Girvan's EPIC cycles stream free on YouTube (her CGX subscription app is a different product and is not linked). No program has a `buy` link yet.

| Program | Publisher | Link | URL | Check notes |
|---|---|---|---|---|
| 10-rounds | BODi | official | <https://www.bodi.com/app/us/en/programs/10-rounds> | BODi answers 200 for any slug, so the page title was checked to name the program |
| 21-day-fix-extreme | BODi | official | <https://www.bodi.com/app/us/en/programs/21-day-fix-extreme> | BODi answers 200 for any slug, so the page title was checked to name the program |
| 21-day-fix-real-time | BODi | official | <https://www.bodi.com/app/us/en/programs/21-day-fix-real-time> | BODi answers 200 for any slug, so the page title was checked to name the program |
| 21-day-fix | BODi | official | <https://www.bodi.com/app/us/en/programs/21-day-fix> | BODi answers 200 for any slug, so the page title was checked to name the program |
| 80-day-obsession | BODi | official | <https://www.bodi.com/app/us/en/programs/80-day-obsession> | BODi answers 200 for any slug, so the page title was checked to name the program |
| 9-week-control-freak | BODi | official | <https://www.bodi.com/app/us/en/programs/9-week-control-freak> | BODi answers 200 for any slug, so the page title was checked to name the program |
| body-beast | BODi | official | <https://www.bodi.com/app/us/en/programs/body-beast> | BODi answers 200 for any slug, so the page title was checked to name the program |
| core-de-force | BODi | official | <https://www.bodi.com/app/us/en/programs/core-de-force> | BODi answers 200 for any slug, so the page title was checked to name the program |
| couch-to-5k | NHS | official | <https://www.nhs.uk/better-health/get-active/get-running-with-couch-to-5k/> |  |
| epic-endgame | Caroline Girvan | official | <https://carolinegirvan.com/programs/epic> | EPIC family page; lists the cycles and their playlists |
| epic-endgame | Caroline Girvan | stream | <https://www.youtube.com/playlist?list=PLhu1QCKrfgPUj7yv484Qhtm-mLZvilnbL> | Official playlist linked from carolinegirvan.com/programs/epic; title is the program name |
| epic-heat | Caroline Girvan | official | <https://carolinegirvan.com/programs/epic> | EPIC family page; lists the cycles and their playlists |
| epic-heat | Caroline Girvan | stream | <https://www.youtube.com/playlist?list=PLhu1QCKrfgPUcupe9O1IKpC_GhHuHW96r> | Official playlist linked from carolinegirvan.com/programs/epic; title is the program name |
| epic-i | Caroline Girvan | official | <https://carolinegirvan.com/programs/epic> | EPIC family page; lists the cycles and their playlists |
| epic-i | Caroline Girvan | stream | <https://www.youtube.com/playlist?list=PLhu1QCKrfgPW3VAMHM-wefcO4ZyXf6cwt> | Official playlist linked from carolinegirvan.com/programs/epic; title is the program name |
| epic-iii | Caroline Girvan | official | <https://carolinegirvan.com/programs/epic> | EPIC family page; lists the cycles and their playlists |
| epic-iii | Caroline Girvan | stream | <https://www.youtube.com/playlist?list=PLhu1QCKrfgPXAMz4TJv5Ub4IFvdXjuFXy> | Official playlist linked from carolinegirvan.com/programs/epic; title is the program name |
| higdon-intermediate-10k | Hal Higdon | official | <https://www.halhigdon.com/training-programs/10k-training/intermediate-10k/> |  |
| higdon-intermediate-5k | Hal Higdon | official | <https://www.halhigdon.com/training-programs/5k-training/intermediate-5k/> |  |
| higdon-novice-1-half-marathon | Hal Higdon | official | <https://www.halhigdon.com/training-programs/half-marathon-training/novice-1-half-marathon/> |  |
| higdon-novice-1-marathon | Hal Higdon | official | <https://www.halhigdon.com/training-programs/marathon-training/novice-1-marathon/> |  |
| higdon-novice-10k | Hal Higdon | official | <https://www.halhigdon.com/training-programs/10k-training/novice-10k/> |  |
| higdon-novice-5k | Hal Higdon | official | <https://www.halhigdon.com/training-programs/5k-training/novice-5k/> |  |
| hip-hop-abs | BODi | official | <https://www.bodi.com/app/us/en/programs/hip-hop-abs> | BODi answers 200 for any slug, so the page title was checked to name the program |
| insanity-asylum-vol-1 | BODi | official | <https://www.bodi.com/app/us/en/programs/insanity-the-asylum-vol-1> | BODi answers 200 for any slug, so the page title was checked to name the program |
| insanity-asylum-vol-2 | BODi | official | <https://www.bodi.com/app/us/en/programs/insanity-the-asylum-vol-2> | BODi answers 200 for any slug, so the page title was checked to name the program |
| insanity-max-30 | BODi | official | <https://www.bodi.com/app/us/en/programs/insanity-max30> | BODi answers 200 for any slug, so the page title was checked to name the program |
| insanity-unhinged | BODi | official | <https://www.bodi.com/app/us/en/programs/insanity-unhinged> | BODi answers 200 for any slug, so the page title was checked to name the program |
| insanity | BODi | official | <https://www.bodi.com/app/us/en/programs/insanity> | BODi answers 200 for any slug, so the page title was checked to name the program |
| liift4 | BODi | official | <https://www.bodi.com/app/us/en/programs/liift4> | BODi answers 200 for any slug, so the page title was checked to name the program |
| p90x | BODi | official | <https://www.bodi.com/app/us/en/programs/p90x> | BODi answers 200 for any slug, so the page title was checked to name the program |
| p90x2 | BODi | official | <https://www.bodi.com/app/us/en/programs/p90x2> | BODi answers 200 for any slug, so the page title was checked to name the program |
| p90x3 | BODi | official | <https://www.bodi.com/app/us/en/programs/p90x3> | BODi answers 200 for any slug, so the page title was checked to name the program |
| seven-minute-workout-30 | Chris Jordan and Brett Klika | official | <https://doi.org/10.1249/FIT.0b013e31828cb1e8> | DOI of the original ACSM Health & Fitness Journal article (Klika and Jordan, 2013); resolves to the journal's full text |
| shaun-week | BODi | official | <https://www.bodi.com/app/us/en/programs/shaun-week> | BODi answers 200 for any slug, so the page title was checked to name the program |
| squat-challenge-30 | Unknown (public challenge) | none | none | No identifiable owner of the challenge, so no links |
| t25 | BODi | official | <https://www.bodi.com/app/us/en/programs/focus-t25> | BODi answers 200 for any slug, so the page title was checked to name the program |
| piyo | BODi | official | <https://www.bodi.com/app/us/en/programs/piyo> | Added 2026-12-29. BODi answers 200 for any slug, so the page title was checked to name the program |
| shift-shop | BODi | official | <https://www.bodi.com/app/us/en/programs/shift-shop> | Added 2026-12-29. BODi answers 200 for any slug, so the page title was checked to name the program |
| 22-minute-hard-corps | BODi | official | <https://www.bodi.com/app/us/en/programs/22-minute-hard-corps> | Added 2026-12-29. BODi answers 200 for any slug, so the page title was checked to name the program |
| 4-weeks-for-every-body | BODi | official | <https://www.bodi.com/app/us/en/programs/4-weeks-for-every-body> | Added 2026-12-29. BODi answers 200 for any slug, so the page title was checked to name the program |
| transform-20 | BODi | official | <https://www.bodi.com/app/us/en/programs/transform-20> | Added 2026-12-29. BODi answers 200 for any slug, so the page title was checked to name the program |
| morning-meltdown-100 | BODi | official | <https://www.bodi.com/app/us/en/programs/morning-meltdown-100> | Added 2026-12-29. BODi answers 200 for any slug, so the page title was checked to name the program |

### Workout links

A workout's optional `streamUrl` is that exact workout on the publisher's own channel. Checked 2026-12-12.

| Program | Workouts linked | How it was checked |
|---|---|---|
| EPIC I | 50 of 50 | Official playlist (see above); video titled "Day N of EPIC" matched to the N-th training day of the schedule |
| EPIC Heat | 50 of 50 | Same, "EPIC Heat - Day N" |
| EPIC III | 50 of 50 | Same, "EPIC III Day N"; Day 50 is the video titled "Finale" |
| EPIC Endgame | 50 of 50 | Same, "EPIC Endgame Day N" |

Each of the 200 URLs is a `youtube.com/watch?v=` address with no playlist or tracking parameters. Every video answered YouTube's oEmbed endpoint with HTTP 200, author "Caroline Girvan" and a title equal to the playlist entry it was taken from. Warm-up videos in the playlists are not scheduled workouts and are not linked.

BODi, added 2026-12-29. The links are the ones BODi's own Share button gives, `<program page>?slug=<workout>`, read from the program pages while signed in as a member. Each was matched by workout name, and in the second table by week and day as well. "No Music" and mirrored versions are not used.

| Program | Workouts linked | Notes |
|---|---|---|
| Insanity | 11 of 11 | |
| Insanity MAX:30 | 14 of 14 | |
| Insanity: The Asylum Vol. 1, Vol. 2 | 8 of 8, 9 of 9 | Vol. 1 Fit Test is BODi's "Sports Performance Assessment" ("this is your fit test") |
| Insanity Unhinged | 45 of 46 | No video of the Fit Test is listed |
| Shaun Week | 7 of 7 | |
| Focus T25 | 15 of 15 | |
| P90X, P90X2 | 12 of 12, 12 of 12 | |
| P90X3 | 20 of 21 | No video of the Fit Test is listed |
| 21 Day Fix, 21 Day Fix Extreme | 10 of 10, 7 of 7 | |
| Body Beast | 14 of 14 | |
| Core De Force | 19 of 19 | The Hybrid track's borrowed workouts open on the Core De Force page too |
| Hip Hop Abs | 4 of 4 | |
| 10 Rounds (boxing) | 18 of 18 | |
| 80 Day Obsession (Day 7 and Day 14 recovery) | 2 of 2 | |
| PiYo | 12 of 12 | |
| Shift Shop | 20 of 20 | The Hybrid track's five borrowed workouts open on the Shift Shop page too |
| 22 Minute Hard Corps | 11 of 12 | No video of the PT Fit Test is listed |

These programs film the same workout anew each week, so the link sits on the session (`streamUrl` in the program file):

| Program | Sessions linked | Matched on |
|---|---|---|
| LIIFT4 | 32 of 32 | "Week N Day N" and the name |
| 80 Day Obsession | 78 of 78 | "Day N" and the name |
| 9 Week Control Freak | 45 of 45 | Phase, week, workout number and the name. The Control Track videos, not the "Off the Wall" ones |
| 10 Rounds (lifting) | 12 of 12 | The order on BODi's week-by-week page |
| 4 Weeks for Every Body | 16 of 16 | Week, day and the name |
| Transform :20 | 36 of 36 | "Week N" and the name |
| Morning Meltdown 100 | 100 of 100 | "Workout N" and the name |
| 21 Day Fix Real Time | 51 of 56 | "Day N" and the name. The second workout on Doubles days 15 and 17-20 is not linked: BODi doesn't say which day's video to repeat |

Links that were opened one by one landed on the right workout; the rest come from the same page data. Without a membership BODi shows its home page instead, as it does for the program links above.

Not linked, and why: Hal Higdon and the NHS plans (no video per day), the two community challenges. Left empty rather than guessed.
