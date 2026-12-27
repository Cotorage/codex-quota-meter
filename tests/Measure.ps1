param([string]$Run,[string]$Live)
$ErrorActionPreference='Stop'
function Get-LogEntries([string]$Name) {
    $path=Join-Path $PSScriptRoot $Name
    if ($Name -like 'live-*' -and !(Test-Path -LiteralPath $path)) {
        $path=Join-Path (Join-Path $env:LOCALAPPDATA 'CodexQuotaMeter\Logs') $Name
    }
    Get-Content -LiteralPath $path | ForEach-Object {
        $f = $_.Trim() -split '\s+'
        if ($f.Count -lt 2) { return }
        $entry = [ordered]@{ t = [DateTimeOffset]::Parse($f[0]); event = $f[1] }
        $firstField = 2
        if ($f[1] -eq 'follow') {
            if ($f.Count -lt 8) { return }
            $entry.x=[int]$f[2]; $entry.y=[int]$f[3]
            $entry.dx=([int]$f[4]+[int]$f[6]/2)-$entry.x
            $entry.dy=([int]$f[5]-$entry.y)
            $firstField = 8
        }
        for ($i = $firstField; $i -lt $f.Count; $i++) {
            if ($f[$i] -like '*=*') { $k,$v=$f[$i] -split '=',2; $entry[$k]=$v }
        }
        [pscustomobject]$entry
    }
}
function Measure-PointerDrag($rows, [int]$number, [string]$endEvent) {
    # Only position changes enter the interval distribution. A stationary
    # period between two changes still contributes to their elapsed time.
    $gaps = [Collections.Generic.List[double]]::new()
    $first=$last=$null
    $xChanges=$yChanges=$maxX=$maxY=0
    foreach ($row in $rows) {
        if ($null -eq $first) { $first=$last=$row; continue }
        $deltaX=[Math]::Abs($row.x-$last.x)
        $deltaY=[Math]::Abs($row.y-$last.y)
        if (!$deltaX -and !$deltaY) { continue }
        if ($deltaX) { $xChanges++; $maxX=[Math]::Max($maxX,$deltaX) }
        if ($deltaY) { $yChanges++; $maxY=[Math]::Max($maxY,$deltaY) }
        $gaps.Add(($row.t-$last.t).TotalMilliseconds)
        $last=$row
    }
    $n=$gaps.Count
    $median=$p95=$maximum=$null
    if ($n -gt 0) {
        $gaps.Sort()
        $median=($gaps[[Math]::Floor(($n-1)/2)] + $gaps[[Math]::Floor($n/2)])/2
        $p95=$gaps[[Math]::Ceiling($n*.95)-1]
        $maximum=$gaps[$n-1]
    }
    $firstUtc=$lastUtc=$span=$null
    if ($first) {
        $firstUtc=$first.t.UtcDateTime.ToString('O')
        $lastUtc=$last.t.UtcDateTime.ToString('O')
        $span=($last.t-$first.t).TotalMilliseconds
    }
    [pscustomobject]@{
        drag=$number; endedBy=$endEvent; pointerRows=$rows.Count
        firstPointerUtc=$firstUtc; lastChangedUtc=$lastUtc; spanMs=$span
        intervals=$n; medianIntervalMs=$median; p95IntervalMs=$p95; maxIntervalMs=$maximum
        xChanges=$xChanges; yChanges=$yChanges; maxStepXpx=$maxX; maxStepYpx=$maxY
    }
}
function Show-TrackingEvents($entries) {
    $segment=$null
    $count=$hides=$shows=0
    foreach ($row in $entries) {
        if ($row.event -eq 'hide') { $hides++ }
        if ($row.event -eq 'show') { $shows++ }
        if ($row.event -eq 'follow' -and $row.source -eq 'pointer') {
            if ($null -ne $segment) { $segment.Add($row) }
            continue
        }
        if ($row.event -in 'drag-start','drag-end','hide','show','settle') {
            if ($null -ne $segment) {
                Measure-PointerDrag $segment $count $row.event
                $segment=$null
            }
            if ($row.event -eq 'drag-start') {
                $count++
                $segment=[Collections.Generic.List[object]]::new()
            }
        }
    }
    if ($null -ne $segment) { Measure-PointerDrag $segment $count 'end-of-log' }
    [pscustomobject]@{
        dragStarts=$count; hideEvents=$hides; showEvents=$shows
        note='Shows include initial display. Pointer intervals are between changed positions, not end-to-end input latency.'
    }
}
function Show-Cost($samples,[string]$Name) {
    if (!$samples) {return}
    $ms=($samples | Measure-Object ms -Sum).Sum
    $cost=($samples | Measure-Object cpu_ms -Sum).Sum
    $cores=[Environment]::ProcessorCount
    [pscustomobject]@{
        name=$Name; elapsedMs=$ms; cpuMs=$cost; cpuTotalPercent=[Math]::Round(100*$cost/($cores*$ms),4)
        workingSetMB=($samples | Measure-Object ws_mb -Maximum).Maximum
        privateMB=($samples | Measure-Object private_mb -Maximum).Maximum
    }
}
if ($Run) {
    $motion = @(Import-Csv -LiteralPath (Join-Path $PSScriptRoot "motion-$Run.csv"))
    $log = @(Get-LogEntries "track-$Run.log")
    $moves = @($motion | Where-Object event -eq 'move')
    $from=[DateTimeOffset]::Parse($moves[0].utc)
    $to=[DateTimeOffset]::Parse(($motion | Where-Object event -eq 'hide').utc)
    $back=[DateTimeOffset]::Parse(($motion | Where-Object event -eq 'restore').utc)
    $received = @($log | Where-Object { $_.event -eq 'follow' -and $_.t -ge $from -and $_.t -lt $to })
    $delays=@()
    foreach ($pos in $received) {
        $match=$moves | Where-Object { $_.centerX -eq $pos.x -and $_.bottomY -eq $pos.y } |
            ForEach-Object { ($pos.t-[DateTimeOffset]::Parse($_.utc)).TotalMilliseconds } |
            Where-Object { $_ -ge -3 -and $_ -lt 150 } | Sort-Object | Select-Object -First 1
        if($null -ne $match){$delays+=$match}
    }
    $delays=@($delays | Sort-Object)
    [pscustomobject]@{
        sent=$moves.Count; received=$received.Count; matched=$delays.Count
        badAnchor=@($received | Where-Object { $_.dx -ne 0 -or $_.dy -ne 4 }).Count
        medianMs=$delays[[Math]::Floor($delays.Count/2)]; p95Ms=$delays[[Math]::Floor($delays.Count*.95)]
        hideMs=(@($log | Where-Object event -eq 'hide')[0].t-$to).TotalMilliseconds
        restoreMs=(@($log | Where-Object event -eq 'show')[1].t-$back).TotalMilliseconds
    }
    Show-Cost ($log | Where-Object { $_.event -eq 'stats' -and $_.t -le $to -and $_.t.AddMilliseconds(-[double]$_.ms) -ge $from }) 'moving'
    Show-TrackingEvents $log
}
if ($Live) {
    $src=@(Get-LogEntries "live-$Live.log")
    Show-Cost ($src | Where-Object { $_.event -eq 'stats' -and $_.t -gt $src[0].t.AddSeconds(7) -and $_.shown -eq 'True' }) 'live after startup'
    Show-TrackingEvents $src
}
