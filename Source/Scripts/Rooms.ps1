param([ValidateRange(2,8)][int]$Players=2,[switch]$Relay,[switch]$Pass,[switch]$Late,[switch]$Wrong,[switch]$Headless,[int]$Delay=0,[int]$Loss=0,[switch]$Outage,[switch]$Separate,[switch]$Discover,[switch]$Bench,[switch]$Menu,[switch]$Ride,[switch]$Contact,[string]$Root="$PSScriptRoot\..\..\Build\Game")
$ErrorActionPreference='Stop'
$run=[DateTime]::UtcNow.Ticks.ToString()
$logs=[IO.Directory]::CreateDirectory("$PSScriptRoot\..\REVORA\Logs").FullName
$Root=(Resolve-Path -LiteralPath $Root).Path
$jobs=@()
$roles=@('host')
if($Wrong){$roles+='wrong'}
for($i=1;$i -lt $Players;$i++){$roles+="guest$i"}
if($Late){$roles+='late'}
try {
    foreach($role in $roles){
        $log="$logs\Room-$role.log"
        $opts="-roomTest $role -roomPlayers $Players -roomRun $run -roomDelay $Delay -roomLoss $Loss -logFile `"$log`" -screen-width 1280 -screen-height 720 -screen-fullscreen 0"
        if($Relay){$opts+=' -roomRelay'}
        if($Pass){$opts+=' -roomPass'}
        if($Outage){$opts+=' -roomOutage'}
        if($Separate){$opts+=' -roomSeparate'}
        if($Discover){$opts+=' -roomDiscover'}
        if($Bench){$opts+=' -roomBench'}
        if($Menu){$opts+=' -roomMenu'}
        if($Ride -or $Contact){$opts+=' -roomRide'}
        if($Contact){$opts+=' -roomContact'}
        if($Headless -or $role -notin 'host','guest1' -or ($Bench -and $role -ne 'host')){$opts+=' -batchmode -nographics'}
        $proc=Start-Process "$Root\REVORA.exe" -ArgumentList $opts -WorkingDirectory $Root -PassThru
        $jobs+=[pscustomobject]@{Role=$role;Process=$proc;Log=$log}
    }
    $success=$true
    foreach($job in $jobs){
        if(!$job.Process.WaitForExit(105000)){throw "Timeout: $($job.Role)"}
        $lines=Select-String -Path $job.Log -Pattern 'ROOM |Exception|error CS|shader error|Failed to|InvalidOperation|ArgumentError|REVORA transport|Assertion failed|Allocation failed|not allowed|CRASH' | Select-Object -ExpandProperty Line
        $lines | Select-Object -First 12
        if($job.Process.ExitCode -or !($lines -match 'ROOM TEST OK') -or ($lines -match 'Exception|Assertion failed|shader error')){$success=$false}
    }
    if(!$success){throw 'Room check failed'}
} finally {
    foreach($job in $jobs){if(!$job.Process.HasExited){$job.Process.Kill()}}
}
