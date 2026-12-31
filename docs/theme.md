# Theme: surfaces, lettering and marker color

## Marker color

Settings > Crossing off > Marker color picks the ink: Auto plus six colors (`MarkerColor`,
`ShowUp.Core/Marking`). Auto paints crossed days in the program's colour ([marking.md](./marking.md)). `MarkerPalette.Resolve` gives the light and the dark value;
every pair keeps 3:1 contrast against its cell (checked by `MarkerPaletteTests` with `ColorContrast`).

Changing it sends `MarkerColorChangedMessage`; `MarkerBrushUpdater` (head) recolors the `MarkerBrush`
instances in the Light and Dark theme dictionaries and tells calendar days through `MarkerInk`. Every `{ThemeResource MarkerBrush}`
consumer holds those same brushes, so calendar cells, Today cards, the cross moment, drawn ink and the
flame repaint at once. High Contrast ignores the setting. The bottom tab underline uses its own
`TabIndicatorBrush`, so it stays accent.

`SettingsViewModel.CanChangeMarkerColor` is the hook for the Personalization gate.

The drawing dialog has the same swatch row (`PenPicker`, backed by `PenPickerViewModel`). It writes the same
global setting, so a drawn cross and a generated one always match, and it follows the same gate: a lapsed user
sees the row disabled with the Pro hint. The hint closes the drawing, without crossing the day, and opens the Pro page.

## Pen thickness

Settings > Crossing off > Pen thickness, and the second row of the drawing dialog's picker: `PenThickness`
(`Thin` 0.45x, `Medium` 1x, `Thick` 1.5x; `PenThicknessExtensions.Scale`). It is a synced personalization
setting, open to everyone (it is not a Pro gate). It is applied at render time, so stored ink is unchanged and
old crosses follow the current setting. `MarkerBrushUpdater` pushes the value into `PenThicknessScale`
(head); `InkView` and `MarkerCrossControl` multiply their width by it and redraw on `Changed`.

## Surfaces

The app sits on plain Windows surfaces, so it follows light, dark and high contrast by itself:

- **Window:** Mica on Windows (`WindowShell.CustomizeWindow`), `SolidBackgroundFillColorBaseBrush` on the other heads.
- **Cards and day cells:** `CardBackgroundFillColorDefaultBrush` with `CardStrokeColorDefaultBrush`. The app's own keys
  (`CalendarCellBackgroundBrush`, `MutedTextBrush`, ...) in `Colors.xaml` only point at the Windows brushes.
- `MarkerPalette.LightCell` and `DarkCell` hold the solid colour such a card ends up with. Marker contrast is tested against them.

## Lettering

Names, headings and big numbers use Sofia Sans Extra Condensed at weight 800 (`DisplayFontFamily`), everything else is the
Windows type ramp. Use the styles in `Styles.xaml` (`SectionHeaderTextBlockStyle`, `DisplayNumberTextBlockStyle`,
`HeroTitleTextBlockStyle`, ...) and never the font by itself.

## Dialogs

Show every `ContentDialog` through `IDialogCoordinator`. It queues them, gives them the app's theme and sets
`AppContentDialogStyle`: the standard dialog with the title in the app's lettering. `DefaultButton` gets the red accent, so set it
on dialogs that go ahead (Save, Shift). In `ConfirmationDialogService` the safe answer is the default, so it gets the focus and
Enter, and `QuietDefaultButton.xaml` keeps it from looking like the thing to press.
