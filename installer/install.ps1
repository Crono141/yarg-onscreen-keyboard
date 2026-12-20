# YARG On-Screen Keyboard installer for Windows.
# Installs BepInEx 5 into a YARG install (if it isn't there yet) and copies YargOnscreenKeyboard.dll from this
# folder into BepInEx\plugins\YargOnscreenKeyboard\. Run it again after every YARG update: the YARC Launcher
# replaces the YARG folder, which removes BepInEx and the plugin.
#
#   Double-click "Install YARG On-Screen Keyboard.bat", or:
#   powershell -ExecutionPolicy Bypass -File install.ps1 [-YargPath "C:\path\to\YARG"] [-Uninstall]
#
# Finding launcher installs and the pinned, checksum-verified BepInEx download are adapted from YargNetplay's
# installer/install.ps1 (https://github.com/Johnnycyan/YargNetplay, MIT, Copyright (c) 2026 Johnnycyan).
# See THIRD_PARTY_NOTICES.md.

param(
    [string]$YargPath,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$PluginName = 'YargOnscreenKeyboard'
$BepInExVersion = '5.4.23.6'
$BepInExUrl = "https://github.com/BepInEx/BepInEx/releases/download/v$BepInExVersion/BepInEx_win_x64_$BepInExVersion.zip"
$BepInExSha256 = '6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755'

function Write-Step($text) { Write-Host "`n$text" -ForegroundColor Cyan }
function Fail($text) {
    Write-Host "`n$text" -ForegroundColor Red
    exit 1
}
# [IO.Path]::Combine with several parts works in Windows PowerShell 5.1 and in PowerShell 7 on any OS.
function PathOf { [IO.Path]::Combine([string[]]$args) }

# ------------------------------------------------------------ which YARG

function Get-YargInstalls {
    # The YARC Launcher keeps each version in "<download location>\YARG Installs\<id>\installation", with the
    # version name in "<id>\tag.txt" (nightlies look like b4509, stable versions like v0.15.0). The download location
    # defaults to %LOCALAPPDATA%\YARC and is saved as "downloadLocation" in the launcher's settings.json in
    # %APPDATA%\in.yarg.launcher (older launchers kept "download_location" in YARC\Launcher\settings.json).
    $roots = @()
    foreach ($settings in @((PathOf $env:APPDATA 'in.yarg.launcher' 'settings.json'),
                            (PathOf $env:LOCALAPPDATA 'in.yarg.launcher' 'settings.json'),
                            (PathOf $env:LOCALAPPDATA 'YARC' 'Launcher' 'settings.json'))) {
        if (-not (Test-Path $settings)) { continue }
        try {
            $json = Get-Content $settings -Raw | ConvertFrom-Json
            foreach ($location in @($json.downloadLocation, $json.download_location)) { if ($location) { $roots += $location } }
        } catch { }
    }
    $roots += PathOf $env:LOCALAPPDATA 'YARC'

    $dirs = @($roots | Select-Object -Unique | ForEach-Object {
        $installs = PathOf $_ 'YARG Installs'
        if (Test-Path $installs) { Get-ChildItem $installs -Directory }
    })
    $seen = @{}
    @($dirs | ForEach-Object {
        $folder = PathOf $_.FullName 'installation'
        if (-not $seen.ContainsKey($folder) -and (Test-Path (PathOf $folder 'YARG.exe'))) {
            $seen[$folder] = $true
            $tagFile = PathOf $_.FullName 'tag.txt'
            $tag = if (Test-Path $tagFile) { "$(Get-Content $tagFile -Raw)".Trim() } else { '' }
            if (-not $tag) { $tag = $_.Name }
            $kind = if ($tag -match '^v\d') { 'stable' } elseif ($tag -match '^b\d') { 'nightly' } else { 'unknown' }
            [pscustomobject]@{ Name = "YARG $tag ($kind)"; Path = $folder; Kind = $kind }
        }
    })
}

function Select-Install {
    if ($YargPath) {
        if (-not (Test-Path (PathOf $YargPath 'YARG.exe'))) { Fail "$YargPath doesn't contain YARG.exe." }
        return $YargPath
    }

    $found = @(Get-YargInstalls)
    if ($found.Count -eq 0) {
        Fail ("No YARG install from the YARC Launcher was found. Run this again with the YARG folder (the one " +
              "with YARG.exe):`n  powershell -ExecutionPolicy Bypass -File install.ps1 -YargPath `"C:\path\to\YARG`"")
    }
    if ($found.Count -eq 1) { return $found[0].Path }

    Write-Host 'YARG installs found:'
    for ($i = 0; $i -lt $found.Count; $i++) { Write-Host ("  {0}. {1}" -f ($i + 1), $found[$i].Name) }
    Write-Host 'The keyboard needs a recent nightly; on stable it loads but stays off.' -ForegroundColor Yellow
    $answer = Read-Host "Which one? (1-$($found.Count))"
    $n = 0
    if (-not [int]::TryParse($answer, [ref]$n) -or $n -lt 1 -or $n -gt $found.Count) { Fail 'Nothing chosen, nothing changed.' }
    return $found[$n - 1].Path
}

# ------------------------------------------------------------ install

function Test-BepInEx($folder) {
    (Test-Path (PathOf $folder 'winhttp.dll')) -and (Test-Path (PathOf $folder 'BepInEx' 'core' 'BepInEx.Preloader.dll'))
}

function Install-BepInEx($folder) {
    Write-Step "Installing BepInEx $BepInExVersion..."
    $zip = PathOf ([IO.Path]::GetTempPath()) "BepInEx_win_x64_$BepInExVersion.zip"
    $cached = (Test-Path $zip) -and (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() -eq $BepInExSha256
    if (-not $cached) {
        try { Invoke-WebRequest -Uri $BepInExUrl -OutFile $zip -UseBasicParsing }
        catch { Remove-Item $zip -Force -ErrorAction SilentlyContinue; Fail "Couldn't download BepInEx: $($_.Exception.Message)" }
        $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($hash -ne $BepInExSha256) {
            Remove-Item $zip -Force
            Fail "The BepInEx download didn't match its published checksum, so it wasn't installed. Try again later."
        }
    }
    Expand-Archive -Path $zip -DestinationPath $folder -Force
    Write-Host '  Done.'
}

$dll = PathOf $PSScriptRoot "$PluginName.dll"
if (-not $Uninstall -and -not (Test-Path $dll)) { Fail "$PluginName.dll isn't next to this script. Unzip the whole download first." }

$yarg = Select-Install
Write-Host "`nYARG folder: $yarg"

# YARG keeps its files open while running, and BepInEx only loads at startup.
$exe = [IO.Path]::GetFullPath((PathOf $yarg 'YARG.exe'))
$running = Get-Process YARG -ErrorAction SilentlyContinue | Where-Object { $_.Path -and [IO.Path]::GetFullPath($_.Path) -eq $exe }
if ($running) {
    Write-Host 'YARG is running. Close it, then press Enter to continue.' -ForegroundColor Yellow
    [void](Read-Host)
}

$pluginDir = PathOf $yarg 'BepInEx' 'plugins' $PluginName

if ($Uninstall) {
    if (Test-Path $pluginDir) { Remove-Item $pluginDir -Recurse -Force; Write-Host "`nRemoved $pluginDir" -ForegroundColor Green }
    else { Write-Host "`nThe keyboard isn't installed there." }
    Write-Host 'BepInEx itself was left in place (other plugins may use it).'
    exit 0
}

if (Test-BepInEx $yarg) { Write-Host 'BepInEx is already installed.' }
else { Install-BepInEx $yarg }

Write-Step 'Installing the keyboard...'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
Copy-Item $dll $pluginDir -Force
Write-Host "  Copied to $pluginDir"

Write-Host "`nDone. Start YARG from the YARC Launcher (Play works with BepInEx on Windows)." -ForegroundColor Green
Write-Host 'Click the music library''s search box, or hold Select, and the keyboard opens.'
Write-Host "Log: $(PathOf $yarg 'BepInEx' 'LogOutput.log')"
Write-Host 'After every YARG update from the launcher, run this installer again.'
