# Programs: browse, detail and start

The Programs page lists the verified catalog; opening a card shows the program, and Start puts it
on the Calendar.

## Browsing

`ProgramsViewModel` (`src/ShowUp.Core/ViewModels`) turns `ICatalogService.GetCatalogAsync()` into
`ProgramCardViewModel`s. `TotalDays` is the longest track. Cards sit in an `ItemsRepeater` with a
`UniformGridLayout` (`MinItemWidth` 280, so phones get one column).

## Search, filters and sorting

`ProgramsViewModel.Filters` (`CatalogFiltersViewModel`) holds what the toolbar above the tiles binds to; `ProgramQuery`
(`src/ShowUp.Core/Browsing`) does the matching.

- **Search** needs every typed word somewhere in the name, the publisher or the family, in any order. Case,
  diacritics, punctuation and spacing don't matter, so "max30" and "max 30" both find "Insanity MAX:30" (`TextSearch`,
  which the workout search uses too). Numbers written as words ("seven") aren't understood.
- **Filters** are a flyout with five groups. Choices inside a group widen the result (OR), groups narrow it (AND). Only
  values that occur in the catalog are offered.

  | Group | Values |
  | :---- | :----- |
  | Type | Strength, Cardio, Running, Mixed |
  | Intensity | Easy, Moderate, Hard, Very hard |
  | Workout length (average, minutes) | up to 20, 21-30, 31-45, over 45 |
  | Program length (weeks of the longest track) | up to 4, 5-8, 9-12, over 12 |
  | Company or author | the programs' publishers |

  A program whose average length is unknown ("Length varies") matches no workout length.
- **Sort** by name (in the UI language's order), program length or workout length, either way round. Ties go by name,
  and unknown lengths come last in both directions.
- Every chosen value is a removable chip. "Clear all" drops the filters and the search but keeps the sort.

The choices live in `CatalogBrowseState`, registered per window, so they survive opening a program and going back.
They are not saved between runs.

### A program's type

`ProgramFacts.Type` works it out from the longest track, counting sessions that are neither optional nor rest:

1. **Running** when at least 60 % are cardio workouts whose name says they are a run: "Run", "Race", a distance
   like "10K", or intervals like "8 x 400 m".
2. else **Strength** when at least 60 % are strength workouts,
3. else **Cardio** when at least 60 % are cardio workouts,
4. else **Mixed**.

`BundledProgramTypeTests` pins the type of every bundled program, so a catalog change that moves one is noticed.

Day and track counts are pluralized through `PluralForms`: resource keys end in `_One`, `_Few` or
`_Other` (`ProgramDays_Few` is "2 dny" in Czech).

```csharp
using ShowUp.Core.Localization;

string days = localizer.Format("ProgramDays", 3); // looks up ProgramDays_One / _Few / _Other
```

## Detail and start

`ProgramDetailViewModel.OnNavigatedTo(programId)` loads the latest revision. The first track is
selected; a `SelectorBar` appears when there is more than one. The week preview shows each day's
workouts joined with " + ", optional sessions marked "(optional)". The start date defaults to today
and can go back as far as the selected track is long (so today is at most its last day): a program
already under way can be caught up.

`StartAsync` starts the program alongside the running ones for Pro. Free with a program running
(or anyone restarting a program that's already running) gets "End {current} and start {new}?" and
`IActiveEnrollmentService.ReplaceAsync` ends the old one as `Abandoned`; Free also sees an "Unlock Pro
to run several programs" link under Start. Either way the new program is selected and the page
switches to the Calendar section.
Declining changes nothing. The start date is clamped to the track's length back and a year ahead, and a failed
end or enroll logs and shows an error dialog instead of crashing. An unknown program id shows a
not-found message with Start disabled.

## Starting a program already under way

The *Tracking* picker above Start chooses strict or lenient for the program ([tracking-modes.md](./tracking-modes.md));
lenient is preselected. Strict never asks the question below.

A start date before today asks how far you've got (`ICatchUpPrompt`, `CatchUpDialogViewModel`), before anything is
written: **Mark every day before today as done**, **Up to day N** (a number box that starts at yesterday's day), or
**Leave them empty**. Cancel starts nothing. After the program starts, `IActiveEnrollmentService.CatchUpAsync(id, days)`
crosses every required session of the first `days` days in one repository call
(`ITrackingRepository.BackfillAsync`, one transaction); optional sessions stay empty and sessions already crossed are
kept. Each cross is dated by that day's place on the calendar and stored with `Backfilled = true`: no ink (the marker X
is drawn), no cross moment, no milestone. If that write fails the program still runs; a dialog says the days weren't
marked and they can be crossed by hand.

```csharp
using ShowUp.Core.Tracking;

var started = await enrollments.EnrollAsync(program, track, start);
await enrollments.CatchUpAsync(started.Id, days: 14); // days 1-14 done, today is day 15
```

Backfilled crosses count like any other in statistics, streaks and History.

Community-verified programs show a note and a "Report an issue" link that opens a prefilled GitHub
issue ("Calendar issue: <program>"). See [catalog.md](./catalog.md) for the verification levels.

Cards carry their item in `Tag` and read it in `Card_Click`, not from `DataContext`: Uno sets the
`DataContext` of `ItemsRepeater` items but WinUI does not, so clicks silently did nothing on the
Windows head (see the uno-issues finding `uno--itemsrepeater-sets-datacontext-on-items-unlike-winui`).

`PluralForms` reads `CultureInfo.CurrentUICulture`, the same culture the localizer resolves strings
with, so the plural form and the string always come from one language.

## Get the program

Below Start, a "Get the program" section lists the catalog's `links` (Official site, Stream, Buy) as buttons that open
in the browser through `ILauncherService`. Only the keys a program has appear, a repeated address shows once, and
the section is hidden when there are none. Under it, always, sits the independence line: "Show Up is not affiliated
with, endorsed by or connected to {publisher}. {program} is a trademark of its owner." Custom programs show neither.
The general `AboutDisclaimer` (Settings, Programs, here, and the store listing) says the same for every publisher and
that Show Up is meant to be used next to the original program, which you should own or stream from its publisher.

Where a workout, or that day's session, has a `streamUrl`, Today's session cards and the day sheet show a "Watch" link to it.
Link data and rules are in [catalog.md](./catalog.md#publisher-and-links).

## The cover

`ProgramHero` (`src/ShowUp/Controls`) is the top of a tile and of the detail page: the publisher and the name, in white capitals,
on a `TintedPhoto`. The photos are our own, not the publishers'. See [photos.md](./photos.md) for which program gets which photo,
how the picture is tinted, and how to add one.

Under the cover a tile shows the facts of the program's longest track, from `ProgramFacts`:

- **Days**, and the **average minutes per training day**. Optional sessions don't count. When fewer than half of the
  training days have a known length (plans in miles or reps) it says "Length varies".
- **Intensity**, four bars and a word. See [catalog.md](./catalog.md#intensity).

A people icon marks community-verified programs. The detail page shows the same for the selected track. A user's own
schedule has "My schedule" for its publisher and no intensity.

## Back

The detail page has its own "Back to programs" button: the shell's back button isn't shown on the
non-Windows heads.
