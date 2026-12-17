# Local release rehearsal. No Unity, network, git writes or real releases.
$ErrorActionPreference='Stop'
$root=Join-Path $env:TEMP ('REVORA.Tests\alpha-'+[guid]::NewGuid())
$src="$root\Source"
$out="$root\Build"
$game="$out\Game"
$launcher="$out\REVORA-Launcher.exe"
$lines=[IO.File]::ReadAllLines("$PSScriptRoot\Release.txt")
$tag=$lines[0]
$n=[int]($tag.Split('.')[-1])
$sha='a'*40
$state=@{current='v1.0.0-alpha.9';draft=$true;fail=$true;uploads=0;assets=@();message=$tag;
         body=($lines[3..($lines.Length-1)] -join "`n").Trim();corrupt=$false}
function gh {
    $global:LASTEXITCODE=0
    switch("$($args[0]) $($args[1])"){
        'api repos/ArabialNew/REVORA/releases/latest' {return $state.current}
        'api repos/ArabialNew/REVORA/commits/main' {return (@{sha=$sha;message=$state.message}|ConvertTo-Json)}
        'release view' {
            return (@{tagName=$args[2];name=$lines[2];isDraft=$state.draft;body=$state.body;
                targetCommitish=$sha;assets=$state.assets} | ConvertTo-Json -Depth 4)
        }
        'release upload' {
            if($args[4] -cne '-R' -or (Split-Path $args[3] -Leaf) -cne 'REVORA-Launcher.exe'){throw 'Only upload the launcher'}
            $state.uploads++
            if($state.fail){$global:LASTEXITCODE=1;return}
            $hash=if($state.corrupt){'0'*64}else{(Get-FileHash $args[3]).Hash}
            $state.assets=@(@{name='REVORA-Launcher.exe';digest='sha256:'+$hash.ToLowerInvariant()})
        }
        'release edit' {$state.current=$args[2];$state.draft=$false}
        default {throw "Unexpected gh call: $args"}
    }
}
function Reject([scriptblock]$action,[string]$message){
    try {& $action} catch {if($_.Exception.Message -like $message){return};throw}
    throw "Expected rejection: $message"
}
try {
    [void](New-Item "$src\Launcher","$game\REVORA_Data\Managed","$game\Licenses" -ItemType Directory -Force)
    Copy-Item "$PSScriptRoot\Alpha.ps1","$PSScriptRoot\Release.txt" $src
    Copy-Item "$PSScriptRoot\Launcher\Publish.ps1" "$src\Launcher"
    if((& "$src\Alpha.ps1").Tag -cne 'v1.0.0-alpha.10'){throw 'Numeric rollover failed'}
    $state.current='v1.0.0-beta.1'
    Reject {& "$src\Alpha.ps1"} 'Cannot determine*'
    $state.current="v1.0.0-alpha.$($n-1)"
    if((& "$src\Alpha.ps1").Tag -cne $tag){throw 'Wrong next alpha'}
    foreach($name in 'REVORA.exe','UnityPlayer.dll','REVORA_Data/data.unity3d','REVORA_Data/Managed/Assembly-CSharp.dll','Licenses/CREDITS.txt','Licenses/Exo2-OFL.txt'){
        Set-Content "$game\$name" $name
    }
    & "$PSScriptRoot\Launcher\Build.ps1" -Output $launcher -Tag $tag -GameDir $game
    $stamp=@{Tag=$tag;Launcher=(Get-FileHash $launcher).Hash;Notes=(Get-FileHash "$src\Release.txt").Hash}
    $stamp | ConvertTo-Json | Set-Content "$out\AlphaBuild.json"
    $publish={& "$src\Launcher\Publish.ps1" -Tag $tag}
    Reject {& "$src\Launcher\Publish.ps1" -Tag "v1.0.0-alpha.$($n+1)"} 'Expected v1*'
    Set-Content "$game\REVORA.exe" 'different game'
    Reject $publish 'Wrong build*'
    Set-Content "$game\REVORA.exe" 'REVORA.exe'
    $state.message="$tag extra text"
    Reject $publish 'Draft must target*'
    $state.message=$tag
    $state.assets=@(@{name='extra.zip'})
    Reject $publish 'Unexpected release assets*'
    $state.assets=@()
    Reject $publish 'Upload failed*'
    if((& "$src\Alpha.ps1").Tag -cne $tag){throw 'Failed upload advanced version'}
    $state.fail=$false
    $state.corrupt=$true
    Reject $publish 'Launcher digest mismatch'
    $state.corrupt=$false
    & $publish
    Reject $publish 'Expected v1*'
    if($state.uploads -ne 3 -or $state.draft -or $state.assets.Count -ne 1){throw 'Unexpected upload'}
    'PASS: numbering, version-only commit, single EXE, build check, SHA-256, retry and duplicate prevention'
} finally {
    if(Test-Path $root){Remove-Item -LiteralPath $root -Recurse -Force}
}
