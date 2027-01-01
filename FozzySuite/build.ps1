# Builds every mod in the suite as its own DLL. Up to three compile at once.
#   powershell -ExecutionPolicy Bypass -File build.ps1            all seven
#   powershell -ExecutionPolicy Bypass -File build.ps1 -Only GTFXShaders
# It also makes FozzysAllInOne.dll: the same seven plus Fozzys Mod Checker, whose source is in the src folder next to this one.
param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag', [string[]]$Only, [switch]$SelfTest, [string]$Out, [string]$Checker)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $Game 'Gorilla Tag_Data\Managed'
$core = Join-Path $Game 'BepInEx\core'
if (!(Test-Path $managed)) { throw "Gorilla Tag was not found at $Game. Use -Game to say where it is." }
if (!(Test-Path "$core\BepInEx.dll")) { throw 'BepInEx 5 is not installed in that game folder.' }
$csc = Get-ChildItem 'C:\Program Files\dotnet\sdk\*\Roslyn\bincore\csc.dll' | Sort-Object LastWriteTime | Select-Object -Last 1
if (!$csc) { throw 'A .NET SDK is needed to build.' }
if (!$Out) { $Out = Join-Path $PSScriptRoot $(if ($SelfTest) { 'dist-test' } else { 'dist' }) }
New-Item -ItemType Directory -Force $Out | Out-Null

$refs = Get-ChildItem $managed -Filter *.dll | Where-Object { $_.Name -match '^(mscorlib|netstandard|System(\.Core|\.Net\.Http|\.IO\.Compression(\.FileSystem)?)?|Assembly-CSharp(-firstpass)?|Photon.*|Photon3Unity3D|Newtonsoft\.Json|Unity\.TextMeshPro|Unity\.InputSystem|Unity\.XR\..*|Unity\.RenderPipelines?\.(Universal|Core).*|PlayFab|UnityEngine.*)\.dll$' } | ForEach-Object { "-r:`"$($_.FullName)`"" }
$refs += "-r:`"$core\BepInEx.dll`"", "-r:`"$core\0Harmony.dll`""
$shared = Get-ChildItem (Join-Path $PSScriptRoot 'shared') -Filter *.cs | ForEach-Object { "`"$($_.FullName)`"" }

$mods = @(Get-ChildItem (Join-Path $PSScriptRoot 'mods') -Directory | Where-Object { (!$Only -or $Only -contains $_.Name) -and (Get-ChildItem $_.FullName -Filter *.cs) })
if (!$Checker) { $Checker = Join-Path (Split-Path $PSScriptRoot) 'src' }
if (!$Only -or $Only -contains 'AllInOne') { if (Test-Path "$Checker\Plugin.cs") { $mods += [pscustomobject]@{ Name = 'AllInOne' } } else { Write-Output "skipped AllInOne, the Mod Checker source is not in $Checker" } }
if ($SelfTest) { $mods += Get-Item (Join-Path $PSScriptRoot 'test') }
$running = @(); $failed = 0
function Finish($job) {
    $job.P.WaitForExit()
    $text = ([IO.File]::ReadAllText($job.Log)).Trim()
    if ($job.P.ExitCode -ne 0) { $script:failed++; Write-Output "FAILED  $($job.Name)"; Write-Output $text }
    else { $f = Get-Item $job.Dll; Write-Output ("built   {0,-24} {1,8} bytes{2}" -f $f.Name, $f.Length, $(if ($text) { "`n$text" })) }
    Remove-Item $job.Rsp, $job.Log -ErrorAction SilentlyContinue
}
foreach ($m in $mods) {
    $all = $m.Name -eq 'AllInOne'; $dll = Join-Path $Out $(if ($all) { 'FozzysAllInOne.dll' } else { "Fozzy$($m.Name).dll" })
    $from = if ($all) { @(Get-ChildItem (Join-Path $PSScriptRoot 'mods') -Directory | ForEach-Object { $_.FullName }) + $Checker } else { @($m.FullName) }
    $rsp = @('-nologo', '-nostdlib+', '-target:library', '-optimize+', '-unsafe+', '-deterministic+', $(if ($all) { "-pathmap:`"$PSScriptRoot`"=.,`"$((Resolve-Path $Checker).Path.TrimEnd('\'))`"=src" } else { "-pathmap:`"$PSScriptRoot`"=." }), '-langversion:9', '-warn:4', '-nowarn:1701,1702,0649,0169,0414', "-out:`"$dll`"") + $refs + $(if ($m.Name -ne "test") { $shared })
    if ($all) { $rsp += '-define:ALLINONE' }
    $rsp += Get-ChildItem $from -File | Where-Object { $_.Extension -eq '.cs' } | ForEach-Object { "`"$($_.FullName)`"" }
    $rsp += Get-ChildItem $from -File | Where-Object { $_.Extension -eq '.hlsl' } | ForEach-Object { "-resource:`"$($_.FullName)`",$($_.Name)" }
    if ($SelfTest) { $rsp += '-define:SELFTEST' }
    $file = Join-Path $Out "$($m.Name).rsp"; $log = Join-Path $Out "$($m.Name).log"
    [IO.File]::WriteAllLines($file, $rsp)
    $p = Start-Process cmd.exe -ArgumentList "/c `"dotnet `"$($csc.FullName)`" -noconfig `"@$file`" > `"$log`" 2>&1`"" -PassThru -WindowStyle Hidden
    $null = $p.Handle
    $running += [pscustomobject]@{ P = $p; Name = $m.Name; Dll = $dll; Rsp = $file; Log = $log }
    if ($running.Count -ge 3) { Finish $running[0]; $running = @($running | Select-Object -Skip 1) }
}
foreach ($job in $running) { Finish $job }
if ($failed) { exit 1 }
