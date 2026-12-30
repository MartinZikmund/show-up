# Marking: the marker X, drawing it yourself, and the cross moment

Crossing off a workout draws a hand-drawn marker X, squeaks, and ticks the phone. By default the
user draws the cross themselves on a big square ("draw it yourself"); the auto marker X is the
alternative. Crossing off today also plays the "cross moment": the X drawn big, full screen on
phones and as a popup on wider windows. The feel reference is
[`prototypes/marker-cross.html`](./prototypes/marker-cross.html).

## Drawing an X

`MarkerCrossControl` (`src/ShowUp/Controls/MarkerCrossControl.cs`) draws up to two strokes:

```xml
<controls:MarkerCrossControl Seed="{x:Bind Seed}" Strokes="{x:Bind Strokes, Mode=OneWay}" />
```

| Property | Default | Meaning |
| --- | --- | --- |
| `Strokes` | 0 | 0 = empty, 1 = "/" (top-left to bottom-right), 2 = full X |
| `Seed` | 0 | Picks the wobble. Use `MarkerGeometry.SeedFrom(completionId)` so a cross looks the same forever |
| `MarkerBrush` | `{ThemeResource MarkerBrush}` | The ink; a filled day sets its own (`DayInk`) |
| `StrokeThicknessScale` | 1 | Multiplies the computed width (on top of the global pen thickness) |
| `AnimateChanges` | true | Animate increases; decreases always redraw instantly |
| `Inks` | null | The user's drawn crosses (`InkCodec` JSON), one per session crossed by drawing |

Ink is scaled to the control, which must be square to keep its shape; `InkView` renders it with the
same brush.

A mixed day (some sessions auto, some drawn) draws both. Set `Strokes` from
`MarkerAppearance.StrokesFor(dayStatus, autoCrossedSessions)` and put each drawn session's
`InkJson` in `Inks`:

- a **complete** day with at least one auto-crossed session gets the full X (plus any ink);
- a **partial** day applies the stroke rule to its auto-crossed sessions only (two required
  sessions, one auto = "/");
- drawn sessions only ever add ink, so a day crossed entirely by hand shows no generated strokes.

Every stroke, drawn or generated, is paint: `BrushStroke.Bristles` (Core) splits it into lines side by side,
with dry, uneven ends that depend only on the seed. `BrushInk` puts all bristles of a stroke into one `Path`.
A day gets 6 bristles, anything from 200 px up gets 15 (`BrushStroke.CountFor`). The stroke is 13% of the
shorter side wide (never less than on a 58 px square), times the pen thickness (`BrushStroke.ThicknessFor`).
Points closer together than a quarter of that are skipped, or the bristles would jitter. An increase animates
`StrokeDashOffset` over 180 ms with ease-out, the second stroke 90 ms after the first on a 0 → 2
jump. With animations off in the OS (`UISettings.AnimationsEnabled`) the X lands instantly.

The geometry lives in Core so it's testable: `MarkerGeometry.Create(seed, width, height)` is a
straight port of the prototype's `strokePath`, including its seeded generator, so a seed draws the
same X on every head. The control calls `ForCell`, which scales wobble and overshoot like the width
(`max(1, min(w, h) / 96)`), so a big X stays as loose as a small one; at 96 px it matches the
prototype exactly. `SeedFrom(Guid)` is FNV-1a over the GUID bytes, never `GetHashCode`.

## A crossed day's colours

`DayInk.For(marker, accent, isDark)` decides. With the marker colour on Auto, a complete day is painted in the
program's colour, with the X and the text in black or white, whichever reads better. A colour the user picked stays
that colour, on the normal card. A partly done day stays a card in both cases, and high contrast never fills.

## Draw it yourself

`IAppPreferences.CrossOffStyle` (Settings → Crossing off → Cross-off style) picks `DrawYourself`
(default) or `AutoMarker` (tap = generated X, cross moment per `CrossMomentMode`). Draw-it-yourself
always opens the drawing surface: `CrossMomentMode` only governs the auto style. Callers don't
call the moment themselves; `ICrossingCoordinator.CrossAsync` does the following, and all
crossing goes through `IActiveEnrollmentService`, which takes the day's date from its calendar:

```csharp
using ShowUp.Core.Marking;

var (before, afterAuto, afterDrawn) = MarkerAppearance.Outcomes(dayStatus, autoCrossedSessions, sessionIndex);
var info = new CrossMomentInfo(/* ... */ StrokesBefore: before, StrokesAfter: afterAuto, /* ... */);
var result = await crossMoment.DrawAsync(new CrossMomentDrawRequest(info, priorInks, afterDrawn));
if (result.Crossed)
{
    // InkJson is null for "Do it for me" (the generated X).
    await enrollments.CrossAsync(dayIndex, sessionIndex, result.InkJson, completionId);
}
```

`DrawAsync` completes as soon as the user decides (drawn, Do it for me, or cancelled), so the caller
persists right away; the caption then stays up and dismisses itself. `info` carries the caption
numbers as they will be after this cross; `priorInks` are the day's other drawn sessions, shown at
50%. The request carries the generated strokes for both outcomes: `info.StrokesAfter` is played on
"Do it for me", `DrawnStrokesAfter` lands after a drawn cross (drawing the last session of a day
that has an auto "/" completes the X).

- **The square.** `InkPad` (`Controls/InkPad.cs`) covers the big cell. It captures one pointer
  (finger, pen, or the left mouse button), normalizes points to 0..1 and feeds an `InkSession`.
  Moves under 0.004 are dropped. Strokes render live through `InkView`.
  With `IsUniform` both axes are divided by the shorter side, for drawing on a wide photo; `InkFit.ToSquare`
  then fits that ink into the square a day shows, before it is stored.
- **Pen color and thickness.** The dialog has a swatch row and a Thin/Medium/Thick row (`PenPicker`). Both write the
  global settings (see [theme.md](./theme.md)), so what you pick is also what Settings shows and what the generated X uses.
  `InkScore` only sees normalized points, so a thin pen counts exactly like a thick one.
- **When it counts.** `InkScore.Of` is the prototype formula: total length `len`, spread
  `len > 0.2 ? min(Δx / 0.4, Δy / 0.4, 1) : 0`, score `min(len / 0.75, 1) × 0.6 + spread × 0.4`.
  It counts at 1: a big diagonal, an X or a scribble do; a short tick or a flat horizontal line
  don't. The meter under the square shows the score.
- **The pause.** On lift, if the ink counts, a **Done** button appears and `InkSession` arms a
  900 ms settle timer (an injected `TimeProvider`, so it's unit-tested). A new stroke or **Undo**
  cancels it, which is what lets the user lift between the two halves of an X. When it fires, or
  Done is tapped, the cross is taken: `DayTaken()` (a squeak + 30 ms haptic), the caption fades in,
  and the moment leaves after 2.2 s. Taps within 400 ms of finishing are ignored.
- **Do it for me** (focused on open, so Enter takes it) plays the normal animated moment and returns
  `CrossMomentOutcome.Auto`. **Cancel**, Esc or a backdrop tap return `Cancelled`.
- **Screen readers** hear "Draw to cross off, or press Do it for me" on open (a live region), and
  the square carries the same hint.

### Drawing on today's photo

`CrossMomentRouter` is the `ICrossMoment` everyone gets. It sends a drawing to an `ICrossSurface` that says it
`CanShow` the cross, and everything else to the overlay. `TodayHero` is that surface while its photo is on screen: it
registers with `ICrossSurfaceHost` and takes only today's crosses of the program it shows. If the photo goes away
while drawing, the cross is cancelled.

- The rules are the same (`InkScore`, 900 ms pause, sounds), but there is no meter, Undo or Done: the photo takes the
  ink as soon as it counts and the pause is over. The pen picker is behind the **Pen** button.
- A cross that finishes something (`CrossMomentInfo.IsCelebration`) also opens the overlay, with the ink just drawn
  (`Inks`) already on it, and no copy flies into the day. The photo takes the keyboard focus back when it closes.

### Stored ink

`InkCodec.Encode` stores strokes as compact JSON, one array per stroke: `[[x,y,x,y,…],…]`. Each
stroke is simplified with Ramer–Douglas–Peucker (epsilon 0.004), capped at 600 points in total
(extra points dropped evenly, ends kept) and quantized to 3 decimals; a hand-drawn X stays well under
500 bytes. It lives in `CompletionEntity.InkJson` (migration v2, see [storage.md](./storage.md)) and
comes back on `CompletedSession.InkJson`. `Decode` never throws: unreadable ink renders as no ink.

## Sound and haptics

`IMarkingFeedback` (Core) is implemented by `Services/Marking/MarkingFeedback.cs`:

- `StrokeDrawn()` at the start of every stroke: a random `marker_{1,2,3}.wav` plus a 12 ms tick.
- `SessionTicked()` for a 3+ session day that gained a session but no stroke: `marker_tick.wav` + 8 ms.
- `CrossLanded()` when the cross moment's X completes: a 25 ms tick.
- `ScratchStart()` / `ScratchSpeed(v)` / `ScratchStop()` while drawing: an 8 ms tick, then a looped
  `marker_scratch.wav` (band-passed noise) whose volume and pitch follow pen speed (`ScratchMix`:
  the prototype's `min(.32, v × .9)` gain and 1800–4000 Hz band). It goes silent 60 ms after the pen
  stops moving.
- `DayTaken()` when a drawn cross is accepted: a squeak + 30 ms haptic.

Both toggles persist through `IAppPreferences` (`MarkerSoundEnabled`, `MarkerHapticsEnabled`, on by
default) and show in Settings → Crossing off. Failures never break a cross: the first playback
error logs a warning and the head goes silent.

| Head | Sound | Scratch loop | Haptics |
| --- | --- | --- | --- |
| Windows (WinUI) | `MediaPlayer`, `AudioCategory = SoundEffects` | looping `MediaPlayer`: `Volume` + `PlaybackRate` | none |
| Desktop on Windows | winmm `PlaySound` (Uno's desktop `MediaPlayer` needs the LibVLC-based `MediaPlayerElement` feature) | winmm `waveOut` stream: four 25 ms buffers refilled by a background thread with the gain baked in (`LoopMixer`, 30 ms easing), no pitch. Deliberately not `waveOutSetVolume`: on Vista+ that is the app's whole session volume in the mixer | none |
| Desktop on macOS/Linux | silent | silent | none |
| WebAssembly | `MediaPlayer` (HTML audio) | Web Audio, the prototype's code (`WasmScripts/MarkerScratch.js`): looped noise → band-pass → gain | none |
| Android | `SoundPool`, usage `AssistanceSonification`, no audio focus request | `SoundPool` stream with loop -1, `SetVolume` + `SetRate` | `VibrationDevice` (needs `VIBRATE`, declared in the manifest) |
| iOS | `AVAudioPlayer`, session category `Ambient` + `MixWithOthers` | looping `AVAudioPlayer` (`EnableRate`), `Volume` + `Rate` | `VibrationDevice` |

Where a head can't start the loop (or it failed once), `ScratchStart` plays the short stroke squeak
at the start of each stroke instead. The loop uses the same audio categories as the squeaks, so it
never ducks the user's music either.

**The squeak must never pause or duck the user's workout music.** That's why the phones skip Uno's
`MediaPlayer`: on iOS it forces the `Playback` session category (which stops other audio), and on
Android a sound-effect pool is lighter and never asks for audio focus. `Ambient` also means the iOS
silent switch mutes the squeak, like any other UI sound.

Asset names use only lowercase letters, digits and underscores: Android rewrites anything else in
asset names (`SoundAssets_UseAndroidSafeNames` guards it).

The sounds are synthesized by [`tools/generate-marker-sounds.py`](../tools/generate-marker-sounds.py)
and released as CC0 (see `src/ShowUp/Assets/Sounds/LICENSE.md`).

## The cross moment

`ICrossMoment.ShowAsync(CrossMomentInfo)` (Core) completes when the moment is dismissed. It is a
scoped service that forwards to the `CrossMomentOverlay` hosted once in `WindowShell`, above the
padded content, so it covers the tab bar and safe areas.

- Below 640 px it fills the window; from 640 px it's a 480 px card over a dimmed backdrop.
- The big cell is ~70% of the shorter side and draws from `StrokesBefore` to `StrokesAfter`.
- The X is inset so it never covers the day number or the title.
- The caption ("Day 10 of 60 · 🔥 9-day streak"; the flame is an animated Noto emoji that flickers once as the
  caption appears, and the vector `Path` in `MarkerBrush` in high contrast, because WebAssembly has no emoji font;
  the streak part hides at 0) fades in after the last stroke.
- Screen readers hear one plain sentence (`CrossMomentCaption.Announcement`, e.g. "Day 10 of 60,
  9-day streak. 1 of 2 done"): the panel gets it as its name on reveal and raises
  `LiveRegionChanged`. Until then it stays out of the UIA tree.
- Tap, click, Esc, Enter or Space dismiss; otherwise it leaves 2.5 s after the last stroke.

The same overlay shows the calm *Struck out* moment when three strikes ends a program (`CrossMomentInfo.StartAgain`), see
[three-strikes.md](./three-strikes.md#the-third-strike).

Callers decide whether to show it with `CrossMomentPolicy.ShouldShow(mode, isToday)` and the
user's `IAppPreferences.CrossMomentMode` (`OnlyToday` by default, or `Always` / `Never`). After the
moment, set the in-cell X without animation.

## Milestones: a finished week, phase or program

A cross that completes a week, a phase or the whole program gets a headline in the moment ("Week 3 done",
"Month 1 done", "Program complete"), an animated party popper above it, a short fall of marker-coloured paper bits and one extra tick.

- **What counts.** `MilestoneDetector.Detect` compares the days before and after the cross and returns the
  largest unit that cross completed. Rest days and optional sessions never hold a unit open, so a week whose
  last two days are rest is done when its last *training* day is crossed. A one-phase program has no phase
  milestone.
- **Only your own cross.** The milestone is worked out in `CrossingCoordinator`, so a completion that arrives
  by sync never celebrates.
- **When the moment shows.** `CrossMomentPolicy.ShouldShow(mode, isToday, milestone)`: a finished program
  always shows; a finished week or phase shows unless moments are set to `Never`, also for a past day under
  `OnlyToday`.
- **Reduced motion and high contrast.** With animations off (`IMotionPreference`, the system setting), or in
  high contrast, there are no paper bits; the headline carries it. The party popper stays still with animations off and
  is hidden in high contrast ([playful-assets.md](./playful-assets.md)). The tick goes through `IMarkingFeedback`, so the sound and haptics toggles apply.
- **Screen readers.** The headline is the first sentence of the caption's announcement.

### Finishing a program

Finishing is **offered, never automatic**. Crossing the last required session leaves the program active, so a
mis-tapped last cross can still be undone and a synced device never ends a program on its own.

- The moment that completed the program shows *Finish program* and *Keep it open*, and waits: it is the one
  moment that does not dismiss itself. When you draw the X yourself the offer appears before the cross is saved;
  *Finish program* waits for the save.
- While a program is complete but not finished, the Calendar shows a banner with the same *Finish program*
  button (`ProgramCalendarViewModel.CanFinish`).
- `IActiveEnrollmentService.FinishAsync` ends it as `EnrollmentEndReason.Finished`, but only when every
  required session is crossed. History then shows it as **Finished**. It works on a program that went read-only
  after Pro lapsed too: finishing records what you did, and that is never paywalled.
