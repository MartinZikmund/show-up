# Grit Redesign Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.
>
> **REQUIRED for Tasks 1, 2, 3, 5, 6, 8 and 9:** load the `winui:winui-design` skill (`/winui-design`) before writing any XAML, and put that instruction in every subagent and reviewer brief. The rules under "Windows design rules" apply to all of them.

**Goal:** Give Show Up the Grit look: gym photos tinted with the program's colour, heavy lettering, a cross you draw on today's photo that lands in its day, and a choice of one week or the whole calendar.

**Architecture:** Rules (which photo, which colours, week or calendar, what today's photo says, where a cross is drawn) live in `ShowUp.Core` with tests. The head gets three new controls (`TintedPhoto`, `TodayHero`, `BrushInk`) and restyles the existing ones. Storage, sync and the crossing rules do not change: drawn crosses are already saved.

**Tech Stack:** Uno/WinUI single project, .NET 11, CommunityToolkit.Mvvm, MSTest on MTP, AwesomeAssertions.

**Spec:** [`docs/prototypes/grit.html`](../../prototypes/grit.html), approved by Martin on 2026-12-30. Open it in a browser. Where this plan and the mock-up differ, the plan wins.

## What ships

Two PRs, stacked with `gh stack`, on top of #156 (its lengths, intensity and publisher feed the new tiles):

1. **The look** (Tasks 1-3): neutral Windows surfaces, new lettering, photo tiles in Programs.
2. **The calendar page** (Tasks 4-10): today's photo, drawing on it, Week/Calendar.

## Decisions

| Decision | Why |
|---|---|
| Photos ship inside the app: 12 black-and-white JPEGs, at most 80 KB each | The Supabase project is not set up, so there is nowhere to serve them from. Under 1 MB, and it works offline. `heroImage` and its upload step stay for later per-program photos |
| A photo is chosen in code by program id, then by its main kind of workout | Putting it in the catalog JSON needs a new revision of 39 programs, and people already in a program stay on their old revision |
| No photo file: a gradient from the program's colour | Code can be finished before the photos are |
| Week/Calendar is remembered per device, default Week | A phone and a desktop often want different views. No new synced column |
| The paper and chalkboard backgrounds go | Grit sits on plain Windows surfaces |
| The page opens at today's photo; it no longer scrolls to the current week | Today is the photo |
| Past days, a second program and "Always" moments keep the existing draw screen | Only today's selected program has a photo to draw on |

## Global Constraints

- `AGENTS.md` and `.claude/rules/*` apply. No new Uno.Extensions, Uno Toolkit or Uno Themes dependency.
- TDD in `ShowUp.Core.Tests`. For a bug fix, the test and the fix are two commits, test first.
- Every user-facing string goes in both `Strings/en` and `Strings/cs` resw. Czech uses the same form of address as its neighbours.
- `global.json` pins SDK 11.0.101. If only 11.0.100 is installed, change it locally and never commit that.
- Run builds and tests with `MSBUILDDISABLENODEREUSE=1`. Run `dotnet xstyler -c Settings.XamlStyler -r -d ./src` before committing XAML.
- Run the app in Windows Sandbox (`--on sandbox`). Look at every screenshot before attaching it: the repo is public.
- High contrast: system colours only, no photo, no tint. Animations off: end states only.
- Body text stays Segoe UI. The display font is only for headings and numbers.
- White text on a photo or a filled day has contrast of at least 4.5.
- Photos show no recognisable faces, logos or readable text.

## Windows design rules

From `/winui-design`. A reviewer rejects XAML that breaks one.

- Look up the control with the skill's `winui-search.exe` before building one. Standard controls keep their own templates: `SelectorBar`, `CommandBar`, `InfoBar`, `Button`, `ItemsRepeater`.
- Colours come from `{ThemeResource}` brushes. Theme dictionaries define `Light`, `Dark` and `HighContrast`, with `StaticResource` redirects to `...Brush` keys. The only colours set from code are the program's colour, the ink, and black or white on top of them.
- High contrast uses only the eight `SystemColor...Brush` pairs, with no opacity.
- Text uses the built-in text styles. The display font is allowed only through the styles in `Styles.xaml`: page and section headings, day and week numbers, the streak, and the workout name on the photo. Nothing is smaller than 12.
- Margins, padding and fixed sizes are multiples of 4. Corners use `ControlCornerRadius` and `OverlayCornerRadius`.
- The page fills the window. Width changes go through `VisualStateManager`, at the app's existing 640 and 1008 breakpoints.
- `{x:Bind}` with an explicit mode, and commands instead of click handlers. Every interactive control has an `AutomationId`; icon-only ones also have a name and a tooltip.
- Hover, pressed, focus and disabled states stay visible on photos and filled days, and touch targets are at least 40 by 40 (calendar days on phones: full cell).

Before each PR, run `/winui-code-review` on the changed XAML and fix what it finds.

## Review Focus

1. **A shifted program:** weeks no longer start on the same weekday, so column headings would lie. They hide. (Task 6)
2. **Two sessions in one day:** the photo offers the next one and says "1 of 2"; it only floods when the day is complete. (Task 7)
3. **Leaving mid-drawing** (switching program or page, resizing across the phone width): nothing is saved and the page is not stuck in drawing. (Task 8)
4. **A pale program colour** such as yellow: text and ink stay readable. (Tasks 2, 5)
5. **Several results in one workout** (Fit Test): no single number is right, so the day shows none. (Task 4)

---

## PR 1: The look

### Task 1: Surfaces and lettering

**Files:**
- Modify: `src/ShowUp/Resources/Colors.xaml`, `src/ShowUp/Resources/Styles.xaml`, `src/ShowUp/WindowShell.xaml`, `src/ShowUp/WindowShell.xaml.cs`, `src/ShowUp/Controls/CrossMomentOverlay.xaml`, `src/ShowUp.Core/Marking/MarkerPalette.cs`
- Create: `src/ShowUp/Assets/Fonts/SofiaSansExtraCondensed-ExtraBold.ttf`
- Delete: `Controls/PaperBackground.xaml(.cs)`, `Assets/Paper/`, `tools/generate-paper-grain.py`, `BarlowCondensed-SemiBold.ttf`
- Test: the existing marker contrast tests in `tests/ShowUp.Core.Tests/Marking/`
- Docs: `docs/theme.md`

**Interfaces:** Produces `DisplayFontFamily` (new font, same key) and `HeroTitleTextBlockStyle` (104, line height 96), `HeroTitleNarrowTextBlockStyle` (72/68), `HeroStreakTextBlockStyle` (72/64). A name over 22 characters uses 64/60, or 48/44 on phones. XAML has no upper-case setting, so callers upper-case hero titles with the current culture and keep the original text as the accessible name.

- [ ] **Step 1:** Change `MarkerPalette.PaperCell` to `#FBFBFB` and `BoardCell` to `#2B2B2B` in the tests' expectations; run the marker tests; they fail.
- [ ] **Step 2:** Change the two constants. Every marker colour must keep its tested contrast; adjust the colour, not the threshold. Tests pass.
- [ ] **Step 3:** Make the font: a static weight-800 TTF from the variable Sofia Sans Extra Condensed with `fontTools.varLib.instancer`. Check it has `ěščřžýáíéúůťďň` in both cases. Put its licence in `Assets/Fonts/OFL.txt`.
- [ ] **Step 4:** Point the paper brushes at Windows ones in Light and Dark; keep the keys, so no page changes:

| Key | Becomes |
|---|---|
| `CalendarCellBackgroundBrush` | `CardBackgroundFillColorDefaultBrush` |
| `CalendarCellBorderBrush` | `CardStrokeColorDefaultBrush` |
| `MutedTextBrush` | `TextFillColorSecondaryBrush` |
| `TabBarBackgroundBrush` | `SolidBackgroundFillColorBaseBrush` |
| `TabBarBorderBrush` | `DividerStrokeColorDefaultBrush` |
| `CalendarCellTodayBorderBrush` | `AccentFillColorDefaultBrush` |

- [ ] **Step 5:** Replace `PaperBackground` with `MicaBackdrop` on Windows and a `SolidBackgroundFillColorBaseBrush` root on the other heads.
- [ ] **Step 6:** Build Desktop and Windows. In the sandbox, screenshot Calendar, Programs, a program, History, Statistics, Achievements and Settings in light and dark. No clipped heading, no leftover paper colour.
- [ ] **Step 7:** Commit `feat(theme): replace the paper look with Windows surfaces and heavier lettering`.

### Task 2: Program photos

**Files:**
- Create: `src/ShowUp.Core/Catalog/ProgramPhotos.cs`, `src/ShowUp/Controls/TintedPhoto.xaml(.cs)`, `src/ShowUp/Assets/Photos/*.jpg`, `tools/prepare-photos.py`, `docs/photos.md` (and its line in `docs/README.md`)
- Modify: `src/ShowUp.Core/Catalog/ProgramPalette.cs`
- Test: `tests/ShowUp.Core.Tests/Catalog/ProgramPhotosTests.cs`, `ProgramPaletteTests.cs`

**Interfaces:**
- Produces `ProgramPhotos.For(WorkoutProgram program, IReadOnlyDictionary<string, Workout> workouts) -> string` (a key), `ProgramPhotos.Keys`, and `ProgramPhotos.PathOf(string key) -> "Assets/Photos/{key}.jpg"`.
- Produces `ProgramPalette.Deep` (`Color`): the accent, darkened only until white on it reaches 4.5.
- Produces `TintedPhoto` with `PhotoKey` (string), `AccentColor` (string), `IsFlooded` (bool), `ShadeStyle` (`Tile` or `Hero`).

- [ ] **Step 1: Failing tests**

```csharp
[DataRow("insanity-max-30", "lift")]
[DataRow("couch-to-5k", "run")]
[DataRow("p90x", "pullup")]
[DataRow("piyo", "yoga")]
public void For_KnownProgram_UsesItsOwnPhoto(string id, string expected)

[DataRow(WorkoutKind.Cardio, "ropes")]
[DataRow(WorkoutKind.Strength, "lift")]
[DataRow(WorkoutKind.Yoga, "yoga")]
[DataRow(WorkoutKind.Stretch, "yoga")]
[DataRow(WorkoutKind.Abs, "mat")]
[DataRow(WorkoutKind.Mixed, "bells")]
public void For_UnknownProgram_UsesItsMainKind(WorkoutKind kind, string expected)

public void For_NoWorkouts_IsBells()
public void Photos_EveryKey_HasAFileOfAtMost80KB()

[DataRow("#FFD400")] [DataRow("#C8102E")] [DataRow("#000000")] [DataRow("")]
public void Deep_AnyAccent_KeepsWhiteTextReadable(string accent) // ratio >= 4.5
```

- [ ] **Step 2:** Implement. Keys: `lift squat deadlift ropes bells rack run steps yoga pullup mat jumprope`. The remaining own photos: `epic-iii` bells, `core-de-force` ropes, `higdon-novice-1-marathon` steps, `seven-minute-workout-30` mat, `t25` jumprope, `21-day-fix-real-time` rack, `insanity-asylum-vol-1` squat, `shift-shop` deadlift. Rest and Recovery never count towards the main kind; a tie goes to the kind that comes first in the schedule.
> Changed on 2026-12-30: generated photos looked generated. The app uses real CC0 photos from StockSnap instead; see `docs/photos.md`.

- [ ] **Step 3: Checkpoint with Martin.** Generate three photos in Gemini (`lift`, `run`, `yoga`), run them through the mock-up, and wait for his OK before making the other nine. Rules for every photo: 16:9, subject right of centre, dark empty left side, a real-looking gym or road, no face, no logo, no text.
- [ ] **Step 4:** `prepare-photos.py`: greyscale, 1400x788, brightest value capped at `#999999`, JPEG of at most 80 KB.
- [ ] **Step 5:** `TintedPhoto`, bottom to top: `ProgramPalette` gradient; photo (`UniformToFill`, aligned right); `Deep` at 0.42 opacity (0.82 when flooded, fading over 300 ms); shade. `Hero` shade: black 0.8 at the bottom to 0 at 80%, black 0.55 at the left to 0 at 55%, black 0.45 at the top to 0 at 35%. `Tile` shade: only the bottom one. In high contrast only the window colour and a border show.
- [ ] **Step 6:** Tests pass. Commit `feat(programs): add tinted program photos`.

### Task 3: Photo tiles

**Files:** Modify `src/ShowUp/Controls/ProgramHero.xaml(.cs)`, `Views/ProgramsView.xaml`, `Views/ProgramDetailView.xaml`, `Views/ScheduleBuilderView.xaml`, `src/ShowUp.Core/ViewModels/ProgramCardViewModel.cs`, `docs/programs.md`. Test: the existing programs view model tests.

**Interfaces:** Consumes `TintedPhoto`, `ProgramPhotos.For`. Produces `ProgramCardViewModel.PhotoKey` and `ProgramHero.PhotoKey`.

- [ ] **Step 1:** Failing test `Programs_Card_HasThePhotoOfItsProgram` (`insanity-max-30` gives `lift`). Implement. Pass.
- [ ] **Step 2:** `ProgramHero` becomes a `TintedPhoto` with the publisher above the name, white text, community mark top right. Days, average length and intensity stay under the picture as in #156. Remove the drawn schedule from tiles; the detail page keeps its schedule list.
- [ ] **Step 3:** Screenshot Programs and one program at 400, 800 and 1280 wide, light, dark and high contrast. The longest name fits in two lines.
- [ ] **Step 4:** Commit `feat(programs): show programs as tinted photos`. Submit PR 1 with before and after screenshots.

---

## PR 2: The calendar page

### Task 4: One result per workout

**Files:** Modify `src/ShowUp.Core/Tracking/JournalService.cs`, its fakes, `docs/results.md`. Create `src/ShowUp.Core/Tracking/HeadlineResults.cs`. Test: `tests/ShowUp.Core.Tests/Tracking/HeadlineResultsTests.cs`.

**Interfaces:** Produces `sealed record HeadlineResult(int DayIndex, int SessionIndex, string WorkoutId, MetricUnit Unit, MetricValue Value)`; `IJournalService.GetHeadlineResultsAsync(Guid enrollmentId) -> Task<IReadOnlyList<HeadlineResult>>`; `HeadlineResults.LastBefore(IReadOnlyList<HeadlineResult> results, string workoutId, int dayIndex) -> HeadlineResult?`.

- [ ] **Step 1: Failing tests:** `Get_WorkoutWithOneMetric_ReturnsItsValue`; `Get_WorkoutWithSeveralMetrics_IsLeftOut`; `Get_TextMetric_IsLeftOut`; `Get_NothingLogged_IsEmpty`; `LastBefore_SameWorkoutTwice_ReturnsTheLaterEarlierDay`; `LastBefore_FirstTime_IsNull`.
- [ ] **Step 2:** Implement with one read of the enrollment's entries, not one per day. Pass. Commit `feat(results): add the headline result of a workout`.

### Task 5: Crosses that look like paint, in every day

**Files:**
- Create: `src/ShowUp.Core/Marking/InkFit.cs`, `BrushStroke.cs`, `DayInk.cs`, `src/ShowUp/Controls/BrushInk.cs`
- Modify: `Controls/InkPad.cs`, `Controls/InkView.cs`, `Controls/MarkerCrossControl.cs`, `Controls/CalendarDayCell.cs`, `Resources/Styles.xaml`, `src/ShowUp.Core/ViewModels/CalendarDayViewModel.cs`, `docs/marking.md`
- Test: `InkFitTests`, `BrushStrokeTests`, `DayInkTests` in `tests/ShowUp.Core.Tests/Marking/`, `ProgramCalendarViewModelTests`

**Interfaces:**
- `InkFit.ToSquare(IReadOnlyList<InkStroke> strokes) -> IReadOnlyList<InkStroke>`: scales evenly and centres the ink so its longer side is 0.84 of the square.
- `BrushStroke.Bristles(InkStroke stroke, double width, double height, double thickness, int count, int seed) -> IReadOnlyList<InkPath>`.
- `DayInk.For(MarkerColor marker, string? accent, bool isDark) -> DayInk(Color? Fill, Color Ink, Color? Text)`; null means the normal card.
- `InkPad.IsUniform` (bool): both axes divided by the shorter side, so `InkScore` and `InkSession` work unchanged on a wide photo.
- `CalendarDayViewModel.ResultText` (string).

- [ ] **Step 1: Failing tests**

```csharp
public void ToSquare_WideInk_KeepsItsShape()        // width/height ratio unchanged within 0.001
public void ToSquare_AnyInk_IsCentredAndInside()    // all points within 0.08..0.92
public void ToSquare_SingleDot_DoesNotDivideByZero()
public void Bristles_SameSeed_IsTheSameStroke()
public void Bristles_AnyWidth_StayWithinTheThickness()
public void For_Auto_FillsTheDayWithTheProgramColour()    // Fill == palette.Base, Ink == palette.Text
public void For_ChosenColour_KeepsTheCardAndUsesTheInk()  // Fill null, Ink == MarkerPalette
[DataRow("#FFD400")] [DataRow("#C8102E")] [DataRow("")]
public void For_Auto_InkIsReadable(string accent)         // ratio >= 4.5
public void Day_WithAHeadlineResult_ShowsIt()             // "10:40"
```

- [ ] **Step 2:** Implement the Core parts. Pass.
- [ ] **Step 3:** `BrushInk` draws a stroke as 15 bristles on the photo and 6 in a day, all bristles of a stroke in one `Path`. Thickness still follows `PenThickness`. Use it in `InkView` and `MarkerCrossControl`, so drawn and automatic crosses match. Existing saved ink is drawn as stored; only new photo crosses go through `InkFit`, when they are saved.
- [ ] **Step 4:** Day cell: filled when the day is complete, ink over it, day number top left, result bottom right, workout name when there is no cross. Remove the plates, hatch and paper colours. Missed says "Missed". Strike ring, bonus sticker, session ticks and today's outline stay. Below 64 wide: only the number or the cross.
- [ ] **Step 5:** Measure: scroll a 90-day program with every day crossed, before and after, in the Desktop head. If the average frame is slower than before, drop to 4 bristles in a day. Put both numbers in the PR.
- [ ] **Step 6:** Commit `feat(calendar): show painted crosses on days in the program's colour`.

### Task 6: Week or Calendar

**Files:** Create `src/ShowUp.Core/Tracking/CalendarViewMode.cs`. Modify `IAppPreferences.cs`, `AppPreferences.cs`, `ProgramCalendarViewModel.cs`, `CalendarWeekViewModel.cs`, `Controls/ProgramCalendarControl.xaml(.cs)`, `Controls/CalendarWeekCells.cs`, `docs/calendar.md`, both resw. Test: `ProgramCalendarViewModelTests`.

**Interfaces:** Produces `enum CalendarViewMode { Week, Calendar }`; `IAppPreferences.CalendarViewMode`; on the view model `ViewMode`, `ShownWeek` (`CalendarWeekViewModel?`), `ShownWeekIndex`, `PreviousWeekCommand`, `NextWeekCommand`, `OpenWeekCommand(CalendarWeekViewModel)`, `WeekdayHeaders` (`IReadOnlyList<string>`); on the week `DoneText` ("2 of 5 done").

- [ ] **Step 1: Failing tests:** `Load_FirstTime_ShowsTheCurrentWeek`; `ViewMode_Changed_IsRemembered`; `OpenWeek_FromTheCalendar_SwitchesToThatWeek`; `PreviousWeek_OnTheFirstWeek_IsDisabled`; `Refresh_WhileLookingAtAnotherWeek_StaysThere`; `SwitchProgram_ShowsThatProgramsCurrentWeek`; `WeekdayHeaders_NoShift_StartOnTheProgramsFirstWeekday`; `WeekdayHeaders_ShiftedProgram_AreEmpty`; `DoneText_IgnoresRestAndOptional`.
- [ ] **Step 2:** Implement in Core. Opening a week counts as choosing Week and is remembered. Pass.
- [ ] **Step 3:** View: a `SelectorBar` (Week, Calendar) beside the heading. Week: heading, previous and next buttons, done text, seven tall days (152 high, 84 on phones), then a strip with every week and one dot per workout. Calendar: phase headings with done text, and rows of a week-number button plus seven days (84 high, 44 on phones).
- [ ] **Step 4:** Keep arrow keys, Home, End and Tab-to-today in both views (`CalendarFocusMap` already covers one row). Remove the scroll to the current week.
- [ ] **Step 5:** Commit `feat(calendar): choose between one week and the whole calendar`.

### Task 7: What today's photo says

**Files:** Create `src/ShowUp.Core/ViewModels/TodayHeroViewModel.cs`. Modify `TodayViewModel.cs`, `CoreServices.cs`, `docs/today.md`, both resw. Test: `tests/ShowUp.Core.Tests/ViewModels/TodayHeroViewModelTests.cs`.

**Interfaces:** Consumes `ProgramPhotos.For`, `GetHeadlineResultsAsync`, `HeadlineResults.LastBefore`. Produces `enum HeroState { Ready, PartlyDone, Done, Rest, OffSchedule, ReadOnly }` and `TodayHeroViewModel` with `State`, `IsDrawing`, `Title`, `DayText`, `DurationText`, `LastTimeText`, `ToGoText`, `ProgressText`, `ResultText`, `Streak`, `PhotoKey`, `AccentColor`, `Inks`, `CrossCommand`, `UndoCommand`, `LogResultsCommand`, `WatchCommand`; and `TodayViewModel.Hero`, `TodayViewModel.OtherPrograms`.

- [ ] **Step 1: Failing tests:** `Hero_OneSession_IsReady`; `Hero_FirstOfTwoDone_OffersTheSecond` (state `PartlyDone`, progress "1 of 2"); `Hero_OnlyOptionalLeft_IsDone`; `Hero_RestDay_IsRest`; `Hero_ReadOnlyProgram_CannotCross`; `ToGo_CountsOnlyTodayAndLater` (a missed day is not "to go"); `LastTime_NeverLogged_IsEmpty`; `Hero_SeveralPrograms_ShowsTheSelectedOne`; `Undo_AsksFirst` (existing confirmation); `ResultLogged_UpdatesTheHero` (`JournalChangedMessage`).
- [ ] **Step 2:** Implement. The other due programs keep their cards and the existing draw screen. Pass. Commit `feat(today): add the state of today's photo`.

### Task 8: Draw on the photo

**Files:** Create `src/ShowUp.Core/Marking/CrossMomentRouter.cs`, `src/ShowUp/Controls/TodayHero.xaml(.cs)`. Modify `CrossMomentInfo.cs`, `CrossingCoordinator.cs`, `Services/Marking/CrossMomentService.cs`, `CrossMomentOverlay.xaml.cs`, `App.xaml.cs`, `docs/marking.md`, both resw. Test: `tests/ShowUp.Core.Tests/Marking/CrossMomentRouterTests.cs`.

**Interfaces:**

```csharp
public interface ICrossSurface
{
    bool CanShow(CrossMomentInfo info);
    Task<CrossMomentResult> DrawAsync(CrossMomentDrawRequest request);
    Task ShowAsync(CrossMomentInfo info);
}

public interface ICrossSurfaceHost { IDisposable Register(ICrossSurface surface); }
```

`CrossMomentRouter(ICrossMoment overlay) : ICrossMoment, ICrossSurfaceHost`, scoped. `CrossMomentInfo` gains `Guid EnrollmentId`, `bool IsToday` and `string? InkJson`.

- [ ] **Step 1: Failing tests:** `Draw_TodayWithAPhoto_UsesThePhoto`; `Draw_PastDay_UsesTheOverlay`; `Draw_NoPhotoRegistered_UsesTheOverlay`; `Draw_WeekFinished_ShowsTheCelebrationWithTheDrawnInk`; `Draw_WeekFinished_ReturnsBeforeTheCelebrationCloses` (the save must not wait for it); `Draw_Cancelled_ShowsNoCelebration`; `Draw_SurfaceRemovedMeanwhile_IsCancelled`; `Show_StruckOut_UsesTheOverlay`.
- [ ] **Step 2:** Implement the router: draw on the photo, then open the overlay only for a milestone, a badge or finishing a program. Pass.
- [ ] **Step 3:** `TodayHero` on `TintedPhoto`, at least 400 high (440 on phones), white text: day top left, streak number top right, workout name and facts at the bottom, then the buttons. **Cross it off** starts drawing: name dims to 0.45, "Draw your X anywhere on the picture", **Do it for me** (focused) and **Cancel**, pen picker, white outline. Esc cancels. The pad is on top of everything except the buttons, and the page does not scroll under a finger.
- [ ] **Step 4:** When the cross counts: photo floods, the cross moves to the free part of the photo (380 ms), the streak rolls up, then **Undo** and **Log results**. Sound and haptics go through `IMarkingFeedback` as today. A screen reader hears the existing caption sentence once.
- [ ] **Step 5:** Leaving the page, switching program, or crossing the 640 width while drawing cancels it. Check each by hand in the app.
- [ ] **Step 6:** Commit `feat(today): draw the cross on today's photo`.

### Task 9: Put the page together

**Files:** Modify `Views/ProgramCalendarView.xaml(.cs)`, `Controls/ProgramCalendarControl.xaml(.cs)`, `Controls/TodayPanel.xaml(.cs)`, `docs/today.md`, `docs/calendar.md`. Create `src/ShowUp/Controls/InkFlight.cs`.

**Interfaces:** Consumes everything above. Produces `InkFlight.Play(FrameworkElement from, CalendarDayCell to, Canvas layer) -> Task`.

- [ ] **Step 1:** One scrolling page at every width, at most 1200 wide: header with the program and its commands; strikes and banners; the photo; other programs due today; week or calendar; recent bonus workouts. The header commands are a `CommandBar` with labels on the right, "Log a bonus workout" among them; under 640 they all move to its overflow menu. The page without a program stays as it is.
- [ ] **Step 2:** The cross flies from the photo into its day (440 ms), then the day fills. Skip the flight when that day is not on screen or animations are off; the day just shows its cross.
- [ ] **Step 3:** Pressing today in the calendar starts the same drawing and brings the photo into view.
- [ ] **Step 4:** Commit `feat(calendar): bring the photo and the calendar onto one page`.

### Task 10: Prove it

- [ ] **Step 1:** All Core tests pass; Desktop, Windows and WebAssembly build without new warnings.
- [ ] **Step 2:** In the sandbox, by UI automation: cross by drawing, with Do it for me, undo, cancel, second session, log a result, switch views, restart (view remembered), cross a past day, finish a week.
- [ ] **Step 3:** Screenshots at 400, 800 and 1280 wide in light, dark and high contrast, in English and Czech. Measure text contrast on the photo: at least 4.5.
- [ ] **Step 4:** Touch: draw with injected touch, and on Martin's phone before the merge.
- [ ] **Step 5:** Record a short video of a cross landing. Look at its frames. Submit PR 2 with it, before and after screenshots and the numbers from Task 5.
- [ ] **Step 6:** List the store screenshots that are now out of date in the PR (`docs/store-screenshots.md`).

## Not in this plan

Serving photos from Supabase, a photo per program, a synced view choice, and new layouts for History, Statistics, Achievements and Settings (they get the new surfaces and lettering from Task 1).
