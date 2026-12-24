<#
.SYNOPSIS
  Store screenshots from the real WinUI (Windows) head, from a seeded database. See docs/store-screenshots.md.

.DESCRIPTION
  Builds the Prod-channel head (no DEV badge), seeds %LOCALAPPDATA%\Packages\<package>\LocalState\showup.db
  with SeedStoreData, launches the packaged app with `winapp run --detach`, sizes its window, forces the
  light theme and captures with `winapp ui screenshot`.

  This drives a visible window with the real mouse-free UIA tree, but it does take over the desktop for a few
  minutes: run it when nothing else is using the UI. The app takes its language from Windows (there is no
  in-app language setting), so run it once per UI language; it refuses to run when -Language does not match.

.EXAMPLE
  pwsh tools/store-screenshots/capture-windows.ps1 -Language en
  # switch Windows display language to Czech (sign out and in), then:
  pwsh tools/store-screenshots/capture-windows.ps1 -Language cs
#>
[CmdletBinding()]
param(
    [ValidateSet('en', 'cs')][string]$Language = 'en',
    [ValidateSet('phone', 'desktop')][string[]]$Sizes = @('phone', 'desktop'),
    [string]$OutDir,
    [switch]$SkipBuild,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $OutDir) { $OutDir = Join-Path $repo 'store\screenshots-windows' }
$tfm = 'net11.0-windows10.0.26100'
$csproj = Join-Path $repo 'src\ShowUp\ShowUp.csproj'

# The user-local .NET 11 SDK, when the machine-wide one is older.
$userDotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet'
if (Test-Path $userDotnet) { $env:DOTNET_ROOT = $userDotnet; $env:PATH = "$userDotnet;$env:PATH" }
$env:MSBUILDDISABLENODEREUSE = '1'

if (-not $Force -and (Get-UICulture).TwoLetterISOLanguageName -ne $Language) {
    throw "Windows UI language is '$((Get-UICulture).Name)', not '$Language'. The app follows Windows: switch it, or pass -Force."
}

# --- Window sizing (physical pixels; this process must be DPI aware, or the sizes get virtualized) -----------------
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Win {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
}
'@
[void][Win]::SetProcessDpiAwarenessContext([IntPtr]-4)

# Sizes the *client area* to width x height DIPs (the display scale is applied, so the layout matches 100%).
function Set-ClientSize([IntPtr]$Hwnd, [int]$Width, [int]$Height) {
    $scale = [Win]::GetDpiForWindow($Hwnd) / 96.0
    $w = [int][Math]::Round($Width * $scale); $h = [int][Math]::Round($Height * $scale)
    foreach ($i in 1..2) {
        $outer = New-Object Win+RECT; $client = New-Object Win+RECT
        [void][Win]::GetWindowRect($Hwnd, [ref]$outer); [void][Win]::GetClientRect($Hwnd, [ref]$client)
        $chromeW = ($outer.Right - $outer.Left) - ($client.Right - $client.Left)
        $chromeH = ($outer.Bottom - $outer.Top) - ($client.Bottom - $client.Top)
        [void][Win]::SetWindowPos($Hwnd, [IntPtr]::Zero, 40, 40, $w + $chromeW, $h + $chromeH, 0x0014) # NOZORDER | NOACTIVATE
        Start-Sleep -Milliseconds 400
    }
}

# --- winapp helpers ------------------------------------------------------------------------------------------------
function Invoke-Ui([string]$Selector, [string[]]$Extra = @()) {
    winapp ui invoke $Selector -a $script:AppPid @Extra | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "winapp ui invoke '$Selector' failed" }
    Start-Sleep -Milliseconds 1200
}
function Save-Shot([string]$Name) {
    Start-Sleep -Milliseconds 800
    $file = Join-Path $script:ShotDir "$Name.png"
    winapp ui screenshot -a $script:AppPid --output $file | Out-Null
    Write-Host "  $file"
}

# Button captions come from the app's own resources.
function Get-Strings([string]$Lang) {
    [xml]$xml = Get-Content -Raw -Encoding UTF8 (Join-Path $repo "src\ShowUp\Strings\$Lang\Resources.resw")
    $map = @{}
    foreach ($d in $xml.root.data) { $map[$d.name] = $d.value }
    $map
}
$t = Get-Strings $Language

# --- 1. Build the Prod head (self-contained, so the per-user .NET is not needed at run time) -----------------------
$out = Join-Path $repo "src\ShowUp\bin\x64\Release\$tfm\win-x64"
if (-not $SkipBuild) {
    dotnet build $csproj -f $tfm -c Release -r win-x64 -p:Platform=x64 -p:TargetFrameworks=$tfm -p:SelfContained=true -p:AppChannel=Prod
    if ($LASTEXITCODE -ne 0) { throw 'build failed' }
}

# --- 2. Seed ------------------------------------------------------------------------------------------------------
$seedDb = Join-Path ([IO.Path]::GetTempPath()) 'showup-store-seed\showup.db'
dotnet run --project (Join-Path $PSScriptRoot 'SeedStoreData.csproj') -- $seedDb
if ($LASTEXITCODE -ne 0) { throw 'seeding failed' }

# --- 3. Register once to learn the package family name, then put the seeded file in LocalState --------------------
function Stop-App { if ($script:AppPid) { Stop-Process -Id $script:AppPid -Force -ErrorAction SilentlyContinue; $script:AppPid = $null } }

$first = winapp run $out --exe ShowUp.exe --detach --clean --json | ConvertFrom-Json
$script:AppPid = $first.ProcessId
$family = ($first.AUMID -split '!')[0]
Start-Sleep -Seconds 5
Stop-App
$localState = Join-Path $env:LOCALAPPDATA "Packages\$family\LocalState"
New-Item -ItemType Directory -Force $localState | Out-Null
Remove-Item (Join-Path $localState 'showup.db*') -Force -ErrorAction SilentlyContinue
Copy-Item $seedDb (Join-Path $localState 'showup.db')

# --- 4. Capture ---------------------------------------------------------------------------------------------------
$sizeMap = @{ phone = @(390, 844); desktop = @(1280, 800) }
try {
    foreach ($size in $Sizes) {
        $script:ShotDir = Join-Path $OutDir "$Language\$size"
        New-Item -ItemType Directory -Force $script:ShotDir | Out-Null
        Write-Host "$Language $size"

        $app = winapp run $out --exe ShowUp.exe --detach --json | ConvertFrom-Json
        $script:AppPid = $app.ProcessId
        winapp ui wait-for 'TodayGreeting' -a $script:AppPid --timeout 30000 | Out-Null
        $hwnd = (Get-Process -Id $script:AppPid).MainWindowHandle
        Set-ClientSize $hwnd $sizeMap[$size][0] $sizeMap[$size][1]

        # Light theme, whatever Windows is set to: Settings > Theme > Light.
        Invoke-Ui 'Nav_Settings'
        Invoke-Ui 'ThemeComboBox'
        Invoke-Ui $t['ElementTheme_Light']

        Invoke-Ui 'Nav_Calendar'
        Save-Shot '01-today'
        winapp ui scroll-into-view "$($t['Programs'])" -a $script:AppPid 2>$null | Out-Null
        Save-Shot '02-calendar'
        Invoke-Ui 'Nav_Programs'
        Save-Shot '04-programs'
        Invoke-Ui 'Nav_History'
        Invoke-Ui 'HistoryStatsButton'
        Save-Shot '05-statistics'
        Invoke-Ui $t['Back']
        Invoke-Ui 'HistoryAchievementsButton'
        Save-Shot '06-achievements'

        # Crosses today's session, so it goes last.
        Invoke-Ui 'Nav_Calendar'
        $cross = ($t['TodayCrossOffFormat'] -split '\{0\}')[0].Trim()
        Invoke-Ui $cross @('--type', 'Button')
        Start-Sleep -Milliseconds 700
        Save-Shot '03-cross-moment'

        Stop-App
        # The cross is now in the database: put the seed back for the next size.
        Remove-Item (Join-Path $localState 'showup.db*') -Force -ErrorAction SilentlyContinue
        Copy-Item $seedDb (Join-Path $localState 'showup.db')
    }
}
finally {
    Stop-App
    winapp unregister --manifest (Join-Path $out 'AppxManifest.xml') 2>$null | Out-Null
}
Write-Host "Done: $OutDir"
