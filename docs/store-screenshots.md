# Store screenshots

Redoing the store screenshots for a release, from a seeded database instead of hand-made data. Everything lives in
`tools/store-screenshots/`; the output goes to `store/screenshots/<lang>/<size>/NN-name.png`.

| Size | Pixels | Shots |
|---|---|---|
| `phone` | 390 × 844 | `01-today`, `02-calendar`, `03-cross-moment`, `04-programs`, `05-statistics`, `06-achievements` |
| `desktop` | 1280 × 800 | the same six |

Light theme, `en` and `cs`. The shots follow the order of #96 apart from the numbering: the cross moment is numbered
third but captured last, because it crosses today's session.

## The seed

`SeedStoreData` is a small console project that references `ShowUp.Core` and writes `showup.db` through the app's own
`SqliteTrackingRepository` (so migrations and stamping never drift from hand-written SQL).

```powershell
dotnet run --project tools/store-screenshots/SeedStoreData.csproj -- <path>\showup.db [yyyy-MM-dd]
```

Everything is relative to "today" (the optional date), so the data is the same every time it is regenerated:

- **Active**: the 30-Day Squat Challenge, 19 days in (today is day 19, not yet crossed). Two missed days, a live streak
  after them, two crosses drawn by hand (ink), two bonus workouts ("Evening walk", "Yoga flow").
- **History**: a finished 7-Minute Workout: 30 Days, every day crossed, ended three weeks ago.
- Achievements are not seeded: they follow from that data (first cross, first week, first program, and so on).

The seed uses programs that name no publisher brand, so no listing screenshot carries a trademark. It reads the
catalog JSON under `catalog/programs/` for ids, revisions and rest days, so a catalog change that renames one breaks it
loudly rather than quietly.

## WebAssembly capture (headless, no desktop needed)

The WebAssembly head draws to a canvas, but Uno's accessibility layer mirrors every control into `#uno-semantics-root`
with a label and a rectangle. The script switches that on, finds controls by label (the captions come from the app's own
`Resources.resw`, so a new language needs no script change) and clicks their centres.

**How the seed gets in.** The WASM head keeps its file system in IndexedDB: database `/local`, store `FILE_DATA`, one
entry per path (see [storage.md](./storage.md#webassembly-the-async-file-system-catch)). `inject.js` writes the seeded
file under `/local/showup.db` before the app boots, so the app opens it as its own database. No debug hook in the app
is involved.

**No `DEV` badge, no debug overlays.** Publish the Prod channel as a Release build: the badge is `AppChannel=Dev`
only, and a Debug build adds the Uno hot-reload toolbar over the top-left corner (it also eats clicks on the Back button).

```powershell
$env:DOTNET_ROOT = "$env:LOCALAPPDATA\Microsoft\dotnet"; $env:PATH = "$env:DOTNET_ROOT;$env:PATH"; $env:MSBUILDDISABLENODEREUSE = '1'
dotnet publish src/ShowUp/ShowUp.csproj -c Release -f net11.0-browserwasm -p:AppChannel=Prod -o artifacts/wasm-prod
dotnet run --project tools/store-screenshots/SeedStoreData.csproj -- artifacts/store-seed/showup.db

cd tools/store-screenshots
npm install
node capture-wasm.js --site ../../artifacts/wasm-prod/wwwroot --db ../../artifacts/store-seed/showup.db
```

`--site` takes the published `wwwroot` folder (the script serves it itself) or a URL. Options: `--out <dir>` (default
`store/screenshots`), `--langs en,cs`, `--sizes phone,desktop`, `--boot <ms>` (how long the app gets to start, default
15000), `--crossMs <ms>` (how long after the X counts `03-cross-moment` is taken, default 700; the overlay closes itself
about two seconds after it, and the script fails if that happened first).

Playwright is `playwright-core`; if its own browser is not installed the script falls back to any
`chromium_headless_shell-*` in the shared `ms-playwright` cache, or `CHROMIUM_PATH`. Otherwise
`npx playwright install chromium-headless-shell`.

Look at every image before committing: a capture that ran too early or too late still writes a file.

The four `--langs`/`--sizes` combinations can run at the same time, each as its own process, which takes about 90 seconds.
Use a longer `--boot` then (25000).

The browser runs in UTC with `colorScheme: light`, matching the seed (which is written in UTC). Run the seed and the
capture on the same day.

`inspect-idb.js <url>` lists what the app persisted in IndexedDB, for when the storage layout changes.

## Windows capture (real WinUI head)

`capture-windows.ps1` does the same six shots with the packaged Windows head and `winapp`:

```powershell
pwsh tools/store-screenshots/capture-windows.ps1 -Language en     # writes store/screenshots-windows/en/{phone,desktop}/
```

It builds the Prod head, seeds `%LOCALAPPDATA%\Packages\<package>\LocalState\showup.db`, launches with
`winapp run --detach`, sizes the client area with `SetWindowPos`, sets the theme to Light through Settings, then drives
the app by automation id and takes `winapp ui screenshot -a <pid>`.

Constraints worth knowing:

- It **takes over the desktop** for a few minutes (a visible window, resized and moved). Run it when nothing else uses the UI.
- The app has no language setting; it follows Windows. The script refuses to run when `-Language` differs from the Windows
  UI language (`-Force` overrides). For `cs`, switch Windows to Czech, sign out and in, and run it again.
- The window is sized in physical pixels scaled by the display scale, so the layout matches 100% and the PNG is
  `width × scale` wide on a scaled display. Run at 100% for exact 390 × 844 and 1280 × 800.
- Each size starts from a fresh copy of the seed, because the cross moment writes today's cross.

The output goes to `store/screenshots-windows/` so it never overwrites the WebAssembly set; move the files over (or point
`-OutDir` at `store/screenshots`) once they are checked.

## Known limits

- The bonus workout titles ("Evening walk", "Yoga flow") are seeded in English, so they stay English in the `cs` shots. The
  catalog program names are English too, as in the app.
- The greeting ("Good afternoon") follows the time of day the capture runs.
- Phone `02-calendar` is the calendar's own scroller under the Today block; at 390 px the program title wraps to three lines.
  That is how the page lays out today, not something the script can fix.
- The Programs shot shows tiles drawn from the catalog, which carry program and publisher names; no publisher logos appear.
