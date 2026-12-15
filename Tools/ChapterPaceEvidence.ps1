# Independent reconstruction of a trace from the release, one line per draw.
# The private desktop captures no Windows input and no audio. This file reads
# only the resulting comma-separated numbers and the tagged engine summary.
function Confirm-ChapterPace {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Stem,
        [Parameter(Mandatory)][string]$Hash,
        [Parameter(Mandatory)][ValidateSet(30,600)][int]$Seconds,
        [switch]$Native4K, [switch]$Expanded,
        [switch]$MatureWorld
    )
    $label=Split-Path -Leaf $Stem
    $log=Get-Content -LiteralPath "$Stem.txt" -Raw
    $kind=if($Seconds -eq 600){'OK'}else{'SMOKE'}
    $size=if($Native4K){'3840x2160'}else{'1920x1080'}
    $start=if($MatureWorld){150L*31536000}else{0L}
    if (!$log.Contains("SHA256 $Hash") -or !$log.Contains('VISTA_FRAMES_OK') -or
        $log -match 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception|PACE_FAIL|replay_equal=False'){
        throw "$label 压缩包摘要或退出异常"
    }
    $cut=[regex]::Match($log,"(?m)^PACE_$kind .*")
    if(!$cut.Success){throw "$label 缺少完整结论"}
    function Read-ChapterFields([string]$Line) {
        $fields=@{}
        foreach($pair in ($Line.Trim() -split '\s+')){
            $kv=$pair.Split('=',2)
            if($kv.Length -eq 2){$fields.Add($kv[0],$kv[1])}
        }
        return $fields
    }
    $total=Read-ChapterFields $cut.Value
    $ticks=[Collections.Generic.List[double]]::new()
    $parts=@{}
    $elapsed=@{}
    $sims=@{}
    foreach($mult in 1,4,12){
        $parts.Add($mult,[Collections.Generic.List[double]]::new())
        $elapsed[$mult]=0.0
        $sims[$mult]=0L
    }
    $clock=0.0
    $now=$start
    $zoom=0
    $pauses=0
    $worst=0.0
    $slow=0
    $head=$true
    $path=(Resolve-Path -LiteralPath "$Stem.csv").Path
    foreach($line in [IO.File]::ReadLines($path)){
        if($head){
            if($line -cne 'frame,elapsed_ms,frame_ms,zoom_steps,pause_ms,speed,scale,sim_seconds,years,residents'){throw "$label 字段有变"}
            $head=$false
            continue
        }
        $row=$line.Split(',')
        $n=$ticks.Count+1
        if ($row.Length -ne 10 -or [int]$row[0] -ne $n){throw "$label 第 $n 帧错位"}
        $ms=[double]$row[2]
        $progress=[double]$row[1]
        $wheel=[int]$row[3]
        $paused=[double]$row[4]
        $speed=[int]$row[5]
        $scale=[double]$row[6]
        $t=[long]$row[7]
        $y=[int]$row[8]
        if(![double]::IsFinite($ms+$progress+$paused+$scale) -or $ms -le 0 -or $scale -le 0 -or
            [Math]::Abs(($progress-$clock)-$ms) -gt .0011 -or
            $wheel -lt $zoom -or $wheel -gt $zoom+1 -or $t -lt $now -or [Math]::Floor($t/31536000.0) -ne $y -or
            $paused -lt 0 -or $paused -gt $ms+.001 -or !$parts.ContainsKey($speed) -or
            $speed -ne @(1,4,12)[[int][Math]::Floor($clock/10000)%3]){
            throw "$label 第 $n 帧时钟、倍率或缩放记录异常"
        }
        if($paused -gt 0){
            if($now -ne $t -or $clock+.001 -lt 2000+10000*$pauses){throw "$label 第 $n 帧暂停时世界仍在走或提前触发"}
            $worst=[Math]::Max($paused,$worst)
            $pauses++
        }
        if($ms -gt 33){$slow++}
        $sims[$speed]+=$t-$now
        $parts[$speed].Add($ms)
        $elapsed[$speed]+=$ms
        $ticks.Add($ms)
        $clock=$progress
        $zoom=$wheel
        $now=$t
    }
    $ticks.Sort()
    $p95=$ticks[[Math]::Ceiling($ticks.Count*.95)-1]
    $p99=$ticks[[Math]::Ceiling($ticks.Count*.99)-1]
    if($clock -lt $Seconds*1000 -or $zoom -lt $Seconds*4-1 -or $pauses -ne $Seconds/10 -or $p95 -gt 33 -or
        $worst -ge 200 -or $ticks.Count -ne [int]$total.frames -or $size -ne $total.size -or
        $zoom -ne [int]$total.zoom -or $pauses -ne [int]$total.pauses -or $slow -ne [int]$total.over33 -or
        $p95 -ne [double]$total.p95_ms -or $p99 -ne [double]$total.p99_ms -or $worst -ne [double]$total.worst_pause_ms -or
        [Math]::Abs($clock*.001-[double]$total.seconds) -gt .00051 -or $ticks[-1] -ne [double]$total.max_ms -or
        $y -ne [int]$total.years -or $total.replay_equal -cne 'True' -or $total.budget -cne 'True' -or
        $total.digest -cnotmatch '^[0-9A-F]{64}$'){
        throw "$label 时长、交互、复算指标或独立重演不符"
    }
    $averages=@()
    foreach($mult in 1,4,12){
        $values=$parts[$mult]
        $values.Sort()
        $rate=Read-ChapterFields ([regex]::Match($log,"(?m)^PACE_RATE speed=${mult}x .*").Value)
        $fps=1000*$values.Count/$elapsed[$mult]
        if($values.Count -ne [int]$rate.frames -or $sims[$mult] -le 0 -or $sims[$mult] -ne [long]$rate.sim_seconds -or
            [Math]::Abs($elapsed[$mult]*.001-[double]$rate.seconds) -gt .00051 -or
            $values[[Math]::Ceiling(.95*$values.Count)-1] -ne [double]$rate.p95_ms -or
            $values[[Math]::Ceiling(.99*$values.Count)-1] -ne [double]$rate.p99_ms -or
            $values[-1] -ne [double]$rate.max_ms -or ($rate.ContainsKey('fps') -and [Math]::Abs($fps-[double]$rate.fps) -gt .0051)){
            throw "$label 复算 $mult 倍速分组不符"
        }
        $averages+=[Math]::Round($fps,2)
    }
    if($Expanded){
        if(!$log.Contains('PACE_EXPANDED stars=3 districts=108') -or
            [regex]::Matches($log,'(?m)^PACE_SECTOR id=\d+ .*replay=True digest=[A-F0-9]{64}').Count -ne 3){throw "$label 三星系未全部复现"}
    }
    if($Native4K -and (!$log.Contains('UHD_SETTINGS_OK pixels=(3840, 2160) native=(3840, 2160)') -or
        !$log.Contains('cap=240 sync=Disabled') -or !$log.Contains('UHD_CHECK_OK') -or !$log.Contains('unchanged=True'))){
        throw "$label 未核对原生像素、帧率设置和全屏还原"
    }
    [pscustomobject]@{Trace=$label;Frames=$ticks.Count;Seconds=$clock/1000;Rates=$averages;P95=$p95;P99=$p99;Max=$ticks[-1];
        Over33=$slow;WorstPause=$worst;Pauses=$pauses;Wheels=$zoom;SimSeconds=$now;Years=$y;Digest=$total.digest}
}
