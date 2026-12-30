# Programs: browse, detail and start

The Programs page lists the verified catalog; opening a card shows the program, and Start puts it
on the Calendar.

## Browsing

`ProgramsViewModel` (`src/ShowUp.Core/ViewModels`) turns `ICatalogService.GetCatalogAsync()` into
`ProgramCardViewModel`s. `Filter` matches the name case-insensitively; `SelectedFamily` narrows by
family (`FamilyOptions` adds the leading "All families" entry for the picker). `TotalDays` is the
longest track. Cards sit in an `ItemsRepeater` with a `UniformGridLayout` (`MinItemWidth` 280, so
phones get one column).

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

## ProgramHero

`ProgramHero` (`src/ShowUp/Controls`) draws `HeroImage` when set. Every catalog program has a bundled one:
original abstract art in `catalog/heroes/`, generated by [`tools/hero-art`](../tools/hero-art/README.md) and
shipped as `Assets/heroes/<id>.jpg`. A custom program has none, and an image that fails to load or decode is dropped:
both fall back to a diagonal gradient from `AccentColor` (darker to lighter). Either way the name is drawn in Barlow
Condensed, white over a soft shadow and a bottom scrim for contrast. In high contrast the gradient
is dropped for the system window and text colours with an outline.

## Back

The detail page has its own "Back to programs" button: the shell's back button isn't shown on the
non-Windows heads.
