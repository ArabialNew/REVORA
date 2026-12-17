param([switch]$Build,[ValidatePattern('^v1\.0\.0-alpha\.[1-9][0-9]*$')][string]$Tag,
      [string]$GameDir="$PSScriptRoot\..\..\Build\Game")
$ErrorActionPreference='Stop'
$project=(Resolve-Path "$PSScriptRoot\..\REVORA").Path
$version=((Get-Content "$project\ProjectSettings\ProjectVersion.txt" -First 1) -split ': ')[1]
$unity=@($env:UNITY_EDITOR,"$PSScriptRoot\..\..\Tools\Unity\$version\Editor\Unity.exe",
    "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe") |
    Where-Object {$_ -and (Test-Path -LiteralPath $_ -PathType Leaf)} | Select-Object -First 1
if(!$unity){throw "Install Unity $version or set UNITY_EDITOR to the path of Unity.exe"}
[void][IO.Directory]::CreateDirectory("$project\Logs")
$log="$project\Logs\NightTest.log"
$params="-batchmode -screen-width 1280 -screen-height 720 -executeMethod M6Build.TestDrive -roadTest"
if($Build){
    if(!$Tag){$Tag=[IO.File]::ReadAllLines("$PSScriptRoot\..\Release.txt")[0]}
    if($Tag -cnotmatch '^v1\.0\.0-alpha\.[1-9][0-9]*$'){throw 'Invalid version'}
    $GameDir=[IO.Directory]::CreateDirectory($GameDir).FullName
    $log="$project\Logs\NightRelease.log"
    $params="-batchmode -nographics -quit -executeMethod M6Build.Build -revoraOutput `"$GameDir\REVORA.exe`" -revoraTag $Tag"
}
$p=Start-Process $unity -ArgumentList "$params -projectPath `"$project`" -logFile `"$log`"" -PassThru
if(!$p.WaitForExit(1200000)){$p.Kill();throw "Unity timeout; see $log"}
Select-String -Path $log -Pattern 'error CS|Exception:|FAIL |TEST |Error saving|shader error|REVORA BUILD|Error building|ULTRA BENCH' | Select-Object -Last 36 -ExpandProperty Line
if($p.ExitCode){throw "Unity exited with $($p.ExitCode); see $log"}
if($Build -and !(Select-String -Quiet -SimpleMatch -Path $log -Pattern "REVORA BUILD Succeeded $GameDir\REVORA.exe $Tag")){
    throw "Unity did not confirm the requested build; see $log"
}
