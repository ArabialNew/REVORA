param([string]$Output="$PSScriptRoot\..\..\REVORA-Launcher.exe",[switch]$Test,[string]$Tag,
      [string]$GameDir="$PSScriptRoot\..\..\Build\Game")
$ErrorActionPreference='Stop'
$release=[IO.File]::ReadAllLines("$PSScriptRoot\..\Release.txt")
if(!$Tag){$Tag=$release[0]}
if($Tag -cnotmatch '^v1\.0\.0-alpha\.([1-9][0-9]*)$'){throw "Invalid alpha tag: $Tag"}
$buildNumber=[int]$Matches[1]
if($Tag -cne $release[0]){throw 'Release.txt does not match the requested tag'}
if($Test -and !$PSBoundParameters.ContainsKey('Output')){
    $Output="$PSScriptRoot\..\..\Build\LauncherTest.exe"
    if(!$PSBoundParameters.ContainsKey('GameDir') -and !(Test-Path "$GameDir\REVORA.exe")){$GameDir="$PSScriptRoot\..\..\Game"}
}
$GameDir=(Resolve-Path -LiteralPath $GameDir).Path.TrimEnd('\')
$Output=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
foreach($name in 'REVORA.exe','UnityPlayer.dll','REVORA_Data\data.unity3d','REVORA_Data\Managed\Assembly-CSharp.dll','Licenses\CREDITS.txt','Licenses\Exo2-OFL.txt'){
    if(!(Test-Path -LiteralPath "$GameDir\$name" -PathType Leaf)){throw "Missing $name in $GameDir. Build the game first."}
}
[void][IO.Directory]::CreateDirectory((Split-Path $Output))
Push-Location $PSScriptRoot
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$work=[IO.Directory]::CreateDirectory((Join-Path $env:TEMP ("revora-"+[guid]::NewGuid()))).FullName
$resources="$work\fonts.resources"
$versionFile="$work\Version.cs"
$candidate=Join-Path $work (Split-Path $Output -Leaf)
try {
    @"
[assembly: System.Reflection.AssemblyInformationalVersion("$Tag")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.$buildNumber")]
"@ | Set-Content -LiteralPath $versionFile -Encoding ASCII
    $writer=[Resources.ResourceWriter]::new($resources)
    try {
        foreach($font in 'GoogleSans-400.ttf','GoogleSans-500.ttf','GoogleSans-700.ttf'){
            $path=(Resolve-Path "Fonts\$font").Path
            $writer.AddResource("fonts/"+[IO.Path]::GetFileName($path).ToLowerInvariant(),[IO.File]::OpenRead($path),$true)
        }
    } finally { $writer.Dispose() }
    $assembly=[IO.Path]::GetFileNameWithoutExtension($Output)
    $target=@('/target:winexe')
    $extra=@()
    if($Test){$target=@('/target:exe','/main:LauncherTest','/define:LAUNCHER_TEST'); $extra=@('LauncherTest.cs')}
    & "$compiler\csc.exe" /nologo @target /optimize+ /codepage:65001 /win32icon:..\Art\Logo\REVORA.ico `
        "/lib:$compiler\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Runtime.Serialization.dll `
        "/resource:$resources,$assembly.g.resources" /resource:..\Art\Backgrounds\BaysideNight.png,cover /resource:Launcher.xaml,layout /resource:..\REVORA\Assets\REVORA.png,pilot `
        /resource:..\Art\Backgrounds\BaysideSunset.png,sunset /resource:..\Art\Logo\Night.png,night /resource:..\Art\Logo\Apex.png,apex /resource:..\Art\Logo\Pilot.png,red `
        /resource:..\Release.txt,news `
        /resource:..\..\Licenses\GoogleSans-OFL.txt,GoogleSans-OFL.txt /resource:..\..\Licenses\GoogleSans-TRADEMARKS.md,GoogleSans-TRADEMARKS.md `
        "/out:$candidate" $versionFile Launcher.cs GameStore.cs Release.cs Profile.cs LauncherUpdate.cs @extra
    if($LASTEXITCODE){throw 'Launcher build failed'}

    # A self-extracting ZIP. Offsets are relative to the start of the EXE, so
    # future launchers can read a verified download without running its code.
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    $manifest=[Collections.Generic.List[string]]::new()
    $manifest.Add($Tag)
    $stream=[IO.File]::Open($candidate,'Open','ReadWrite','None')
    try {
        $stream.Position=$stream.Length
        $archive=[IO.Compression.ZipArchive]::new($stream,'Create',$true)
        try {
            $files=Get-ChildItem -LiteralPath $GameDir -File -Recurse | Sort-Object FullName
            foreach($file in $files){
                $name=$file.FullName.Substring($GameDir.Length+1).Replace('\','/')
                if($name -notmatch '^(D3D12/|MonoBleedingEdge/|REVORA_Data/|Licenses/|REVORA\.exe$|UnityCrashHandler64\.exe$|[^/]+\.dll$)'){continue}
                if($name -match '\.(pdb|log|bak|tmp)$'){continue}
                $manifest.Add((Get-FileHash -LiteralPath $file.FullName).Hash+' '+$name)
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$name)
            }
            $writer=[IO.StreamWriter]::new($archive.CreateEntry('REVORA.manifest').Open())
            try {foreach($line in $manifest){$writer.WriteLine($line)}} finally {$writer.Dispose()}
        } finally {$archive.Dispose()}
    } finally {$stream.Dispose()}
    Copy-Item -LiteralPath $candidate -Destination $Output -Force
    Write-Host "Built $Tag ($($manifest.Count-1) game files): $Output"
} finally { Pop-Location; Remove-Item -LiteralPath $work -Recurse -Force }
