@echo off
rem  Installs BepInEx 5 and FozzysAllInOne.dll into Gorilla Tag.
rem  Double-click it, or drag your Gorilla Tag folder onto it.
rem  Everything it does is written below in plain PowerShell.
title Fozzys Client installer
setlocal DisableDelayedExpansion
set "FOZZY_SELF=%~f0"
set "FOZZY_GAME=%~1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "& ([ScriptBlock]::Create(([IO.File]::ReadAllText($env:FOZZY_SELF) -split '(?m)^::POWERSHELL::\r?$', 2)[1]))"
set "FOZZY_CODE=%ERRORLEVEL%"
echo.
pause
exit /b %FOZZY_CODE%
::POWERSHELL::
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

# BepInEx comes from its own official release. The file must match this SHA-256 or nothing is installed.
$bepUrl  = 'https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.4/BepInEx_win_x64_5.4.23.4.zip'
$bepHash = 'f881201b79da03e513bf97cdf39607ffa7f9e0d31a519b1aeeca8eb60f8309e7'
$latest  = 'https://api.github.com/repos/fozzydoesvr/fozzys-client/releases/latest'
$dllName = 'FozzysAllInOne.dll'
# The all-in-one DLL has all of these inside it, so separate copies are moved out of the way.
$inside  = 'FozzysModChecker.dll', 'FozzyCameraTablet.dll', 'FozzyUtilityMenu.dll', 'FozzyDesktopCasting.dll', 'FozzyGTFXShaders.dll', 'FozzyReplaySystem.dll', 'FozzyWardrobe.dll', 'FozzyThemes.dll', $dllName

function Say($text, $color = 'Gray') { Write-Host "  $text" -ForegroundColor $color }
function Test-Game($folder) { $folder -and (Test-Path -LiteralPath (Join-Path $folder 'Gorilla Tag_Data') -PathType Container) -and (Test-Path -LiteralPath (Join-Path $folder 'Gorilla Tag.exe') -PathType Leaf) }
function Get-Reg($key, $name) { try { (Get-ItemProperty -LiteralPath $key -ErrorAction Stop).$name } catch { } }

function Find-Game {
    $steam = @((Get-Reg 'HKCU:\Software\Valve\Steam' 'SteamPath'), (Get-Reg 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam' 'InstallPath')) | Where-Object { $_ }
    $folders = @()
    foreach ($s in $steam) {
        $folders += Join-Path $s 'steamapps\common\Gorilla Tag'
        $list = Join-Path $s 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $list) {
            foreach ($m in [regex]::Matches([IO.File]::ReadAllText($list), '"path"\s+"([^"]+)"')) { $folders += [IO.Path]::Combine($m.Groups[1].Value.Replace('\\', '\'), 'steamapps\common\Gorilla Tag') }
        }
    }
    foreach ($lib in @(Get-ChildItem 'HKCU:\Software\Oculus VR, LLC\Oculus\Libraries' -ErrorAction SilentlyContinue)) {
        $p = $lib.GetValue('OriginalPath'); if ($p) { $folders += [IO.Path]::Combine($p, 'Software\another-axiom-gorilla-tag') }
    }
    foreach ($f in $folders) { if (Test-Game $f) { return [IO.Path]::GetFullPath($f) } }
}

function Get-Checked($url, $file, $hash) {
    Invoke-WebRequest -Uri $url -OutFile $file -UseBasicParsing -UserAgent 'installer'
    $sha = [Security.Cryptography.SHA256]::Create(); $in = [IO.File]::OpenRead($file)
    try { $got = [BitConverter]::ToString($sha.ComputeHash($in)).Replace('-', '') } finally { $in.Dispose() }
    if ($got -ne $hash) { throw "The download of $([IO.Path]::GetFileName($file)) is damaged or was changed. Nothing was installed. Try again later." }
}

$temp = $null
try {
    Write-Host ''; Say 'FOZZYS CLIENT INSTALLER' 'White'; Write-Host ''

    $game = $env:FOZZY_GAME
    if (!$game) { $game = Find-Game }
    while (!(Test-Game $game)) {
        if ($game) { Say "That isn't the Gorilla Tag folder: $game" 'Yellow' } else { Say "Gorilla Tag wasn't found by itself." 'Yellow' }
        Say 'In Steam: right-click Gorilla Tag, Manage, Browse local files.'
        $game = "$(Read-Host '  Drag that folder into this window and press Enter (or just Enter to quit)')".Trim().Trim('"')
        if (!$game) { throw 'No Gorilla Tag folder was chosen. Nothing was installed.' }
    }
    Say "Game folder: $game"
    if (Get-Process 'Gorilla Tag' -ErrorAction SilentlyContinue) { throw 'Gorilla Tag is open. Close it and run this again. Nothing was installed.' }

    $core = Join-Path $game 'BepInEx\core'; $bep = Join-Path $core 'BepInEx.dll'; $needBep = $true
    if (Test-Path -LiteralPath (Join-Path $core 'BepInEx.Core.dll')) { throw 'BepInEx 6 is installed in this game. These mods need BepInEx 5. Nothing was installed.' }
    if (Test-Path -LiteralPath $bep) {
        $v = [Diagnostics.FileVersionInfo]::GetVersionInfo($bep).FileVersion
        if ($v -notlike '5.*') { throw "BepInEx $v is installed in this game. These mods need BepInEx 5. Nothing was installed." }
        $needBep = !((Test-Path -LiteralPath (Join-Path $game 'winhttp.dll')) -and (Test-Path -LiteralPath (Join-Path $game 'doorstop_config.ini')))
        if ($needBep) { Say "BepInEx $v is missing some files, so it will be repaired." 'Yellow' } else { Say "BepInEx $v is already installed, keeping it." }
    }
    if (Test-Path -LiteralPath (Join-Path $game 'MelonLoader')) { Say 'MelonLoader is in this game too. If the game does not start, use only one mod loader.' 'Yellow' }

    # Download and check everything first. The game folder isn't touched until all of it is good.
    $temp = Join-Path ([IO.Path]::GetTempPath()) ('fozzy-' + [Guid]::NewGuid().ToString('N'))
    $null = [IO.Directory]::CreateDirectory($temp)
    if ($needBep) { Say 'Downloading BepInEx 5...'; Get-Checked $bepUrl "$temp\BepInEx.zip" $bepHash }
    Say "Downloading $dllName..."
    $release = Invoke-RestMethod -Uri $latest -UseBasicParsing -UserAgent 'installer'
    $asset = $release.assets | Where-Object { $_.name -eq $dllName } | Select-Object -First 1
    if (!$asset -or "$($asset.digest)" -notlike 'sha256:*') { throw "$dllName isn't on the latest release right now. Nothing was installed." }
    Get-Checked $asset.browser_download_url "$temp\$dllName" $asset.digest.Substring(7)

    # Anything that would be replaced is moved here. Nothing is deleted.
    $old = Join-Path $game ('BepInEx\replaced-by-fozzy\' + (Get-Date -Format 'yyyy-MM-dd HHmmss'))
    function Move-Old($file) { $null = [IO.Directory]::CreateDirectory($old); $to = Join-Path $old ([IO.Path]::GetFileName($file)); $n = 1; while ([IO.File]::Exists($to)) { $n++; $to = Join-Path $old "$n-$([IO.Path]::GetFileName($file))" }; [IO.File]::Move($file, $to) }

    if ($needBep) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead("$temp\BepInEx.zip")
        try {
            foreach ($e in $zip.Entries) {
                if (!$e.Name) { continue }
                $to = [IO.Path]::Combine($game, $e.FullName.Replace('/', '\')); $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
                if ([IO.File]::Exists($to)) { Move-Old $to }
                [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $to)
            }
        } finally { $zip.Dispose() }
        Say 'BepInEx 5 installed.' 'Green'
    }

    $plugins = Join-Path $game 'BepInEx\plugins'; $null = [IO.Directory]::CreateDirectory($plugins); $moved = 0
    foreach ($f in [IO.Directory]::GetFiles($plugins, '*.dll', 'AllDirectories')) { if ($inside -contains [IO.Path]::GetFileName($f)) { Move-Old $f; $moved++ } }
    [IO.File]::Copy("$temp\$dllName", (Join-Path $plugins $dllName))
    Say "$dllName installed." 'Green'
    if ($moved) { Say "$moved older Fozzy DLL(s) moved to $old" }
    Write-Host ''; Say 'Done. Start Gorilla Tag and press B in VR or F1 on your PC.' 'Green'
    $code = 0
}
catch {
    $e = $_.Exception; while ($e.InnerException) { $e = $e.InnerException }
    Write-Host ''
    if ($e -is [UnauthorizedAccessException]) { Say "Windows didn't allow changes in the game folder. Right-click this file and choose Run as administrator." 'Red' }
    elseif ($e -is [Net.WebException] -or $e -is [Net.Sockets.SocketException]) { Say "The download didn't work: $($e.Message)" 'Red'; Say 'Check your internet and run this again.' 'Red' }
    else { Say $e.Message 'Red' }
    $code = 1
}
finally { if ($temp -and [IO.Directory]::Exists($temp)) { try { [IO.Directory]::Delete($temp, $true) } catch { } } }
exit $code
