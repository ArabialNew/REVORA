param([Parameter(Mandatory=$true)][string]$Tag)
$ErrorActionPreference='Stop'
$repo='ArabialNew/REVORA'
$plan=& "$PSScriptRoot\..\Alpha.ps1"
if($Tag -cne $plan.Tag){throw "Expected $($plan.Tag), got $Tag"}
$dir="$PSScriptRoot\..\..\Build"
$launcher="$dir\REVORA-Launcher.exe"
$source="$PSScriptRoot\..\Release.txt"
$lines=[IO.File]::ReadAllLines($source)
$body=($lines[3..($lines.Length-1)] -join "`n").Trim()
if($lines[0] -cne $Tag -or !$body -or ($lines[2] -cne $plan.Title -and !$lines[2].StartsWith($plan.Title+' '))){
    throw "Invalid release text for $Tag"
}
$stamp=Get-Content "$dir\AlphaBuild.json" -Raw | ConvertFrom-Json
if($stamp.Tag -cne $Tag -or (Get-Item $launcher).VersionInfo.ProductVersion -cne $Tag -or
    (Get-FileHash $launcher).Hash -ne $stamp.Launcher -or (Get-FileHash $source).Hash -ne $stamp.Notes){
    throw 'Wrong build: run Source\Alpha.ps1 -Build for this tag first'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $launcher).Path)
try {
    $reader=[IO.StreamReader]::new($archive.GetEntry('REVORA.manifest').Open())
    try {if($reader.ReadLine() -cne $Tag){throw 'Wrong game version'}} finally {$reader.Dispose()}
    foreach($name in 'REVORA.exe','UnityPlayer.dll','REVORA_Data/data.unity3d','REVORA_Data/Managed/Assembly-CSharp.dll'){
        $stream=$archive.GetEntry($name).Open()
        try {
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash "$dir\Game\$name").Hash){throw "Wrong build: $name"}
        } finally {$stream.Dispose()}
    }
} finally {$archive.Dispose()}

# Source code (zip) and Source code (tar.gz) come from the GitHub tag.
# The API's assets array must contain exactly one uploaded file.
function Check-Draft([switch]$Uploaded){
    $release=gh release view $Tag -R $repo --json assets,tagName,isDraft,name,targetCommitish,body | ConvertFrom-Json
    if($LASTEXITCODE -or !$release.isDraft -or $release.tagName -cne $Tag -or
        $release.name -cne $lines[2] -or !$release.body -or $release.body.Replace("`r","").Trim() -cne $body){
        throw 'Expected a draft matching Source/Release.txt'
    }
    $head=gh api "repos/$repo/commits/main" --jq '{sha:.sha,message:.commit.message}' | ConvertFrom-Json
    if($LASTEXITCODE -or $head.sha -cnotmatch '^[0-9a-f]{40}$' -or $head.sha -cne $release.targetCommitish -or $head.message -cne $Tag){
        throw 'Draft must target the exact main SHA with a version-only commit'
    }
    if($release.assets.Count -gt 1 -or ($release.assets.Count -eq 1 -and $release.assets[0].name -cne 'REVORA-Launcher.exe')){
        throw 'Unexpected release assets; only REVORA-Launcher.exe may be uploaded'
    }
    if($Uploaded -and ($release.assets.Count -ne 1 -or $release.assets[0].digest -ne ('sha256:'+$stamp.Launcher))){
        throw 'Launcher digest mismatch'
    }
}
$encoding=[Console]::OutputEncoding
try {
    [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
    Check-Draft
    gh release upload $Tag $launcher -R $repo --clobber
    if($LASTEXITCODE){throw 'Upload failed; retry the same draft'}
    Check-Draft -Uploaded
    gh release edit $Tag -R $repo --draft=false --latest
    if($LASTEXITCODE){throw 'Publication failed; check the draft'}
    $latest=gh api "repos/$repo/releases/latest" --jq .tag_name
    if($LASTEXITCODE -or $latest -cne $Tag){throw 'Check the latest release on GitHub'}
} finally {[Console]::OutputEncoding=$encoding}
