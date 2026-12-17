param([switch]$Build)
$ErrorActionPreference='Stop'
$repo='ArabialNew/REVORA'
# Only a published release advances the counter. A draft can be retried.
$current=gh api "repos/$repo/releases/latest" --jq .tag_name
if($LASTEXITCODE -or !$current -or $current -cnotmatch '^v1\.0\.0-alpha\.([1-9][0-9]*)$'){
    throw "Cannot determine current REVORA alpha: $current"
}
$number=[int]$Matches[1]+1
$tag="v1.0.0-alpha.$number"
$title="REVORA Alpha 1.0.0 #$number"
if($Build){
    $notes=[IO.File]::ReadAllLines("$PSScriptRoot\Release.txt")
    if($notes[0] -cne $tag -or !$notes[2].StartsWith($title) -or $notes.Length -lt 4){
        throw "Update Source/Release.txt for $tag first"
    }
    if(!(Select-String -Quiet -Path "$PSScriptRoot\REVORA\ProjectSettings\ProjectSettings.asset" -Pattern ("^  bundleVersion: "+[regex]::Escape($tag.Substring(1))+'$'))){
        throw "Set Unity bundleVersion to $($tag.Substring(1)) first"
    }
    $out=[IO.Directory]::CreateDirectory("$PSScriptRoot\..\Build").FullName
    $launcher="$out\REVORA-Launcher.exe"
    $buildDir="$out\Game"
    & "$PSScriptRoot\Scripts\Night.ps1" -Build -Tag $tag -GameDir $buildDir | Out-Host
    & "$PSScriptRoot\Launcher\Build.ps1" -Tag $tag -Output $launcher -GameDir $buildDir
    if((Get-Item $launcher).VersionInfo.ProductVersion -cne $tag){throw 'Launcher version mismatch'}
    $stamp=[ordered]@{Tag=$tag;Launcher=(Get-FileHash $launcher).Hash;Notes=(Get-FileHash "$PSScriptRoot\Release.txt").Hash}
    $stamp | ConvertTo-Json | Set-Content "$out\AlphaBuild.json" -Encoding ASCII
}
[pscustomobject]@{Current=$current;Tag=$tag;Title=$title}
