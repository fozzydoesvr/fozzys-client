param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag', [switch]$SelfTest)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $Game 'Gorilla Tag_Data\Managed'
$core = Join-Path $Game 'BepInEx\core'
$csc = Get-ChildItem 'C:\Program Files\dotnet\sdk\*\Roslyn\bincore\csc.dll' | Sort-Object LastWriteTime | Select-Object -Last 1
$out = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $out | Out-Null
$rsp = @('-nologo','-nostdlib+','-target:library','-optimize+','-unsafe+','-deterministic+',"-pathmap:`"$PSScriptRoot`"=.",'-langversion:9','-warn:4',"-out:`"$out\FozzysModChecker.dll`"")
$rsp += Get-ChildItem $managed -Filter *.dll | Where-Object { $_.Name -match '^(mscorlib|netstandard|System(\.Core)?|Assembly-CSharp(-firstpass)?|Photon.*|PhotonRealtime|Photon3Unity3D|Unity\.TextMeshPro|Unity\.InputSystem|Unity\.XR\..*|Unity\.RenderPipelines?\.(Universal|Core).*|PlayFab|UnityEngine.*)\.dll$' } | ForEach-Object { "-r:`"$($_.FullName)`"" }
$rsp += "-r:`"$core\BepInEx.dll`"", "-r:`"$core\0Harmony.dll`""
$rsp += Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter *.cs | ForEach-Object { "`"$($_.FullName)`"" }
$rsp += "-resource:`"$(Join-Path $PSScriptRoot 'src\World.hlsl')`",World.hlsl"
if ($SelfTest) { $rsp += '-define:SELFTEST' }
$file = Join-Path $out 'build.rsp'
[IO.File]::WriteAllLines($file, $rsp)
& dotnet $csc.FullName -noconfig "@$file"
$code = $LASTEXITCODE
Remove-Item $file
if ($code -ne 0) { exit $code }
Get-Item "$out\FozzysModChecker.dll" | Select-Object FullName, Length
