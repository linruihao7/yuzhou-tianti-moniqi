function Test-PassageBoot {
    $log=Get-Content -LiteralPath "$prefix-重启画面.txt" -Raw
    $matrix=@('default','old','screen','auto','60','90','120','144','160','165','180','240','360')
    $shots=[regex]::Matches($log,'(?m)^profile=([a-z0-9]+) DISPLAY_START_OK pixels=(\d+x\d+) full=(True|False) large=(True|False) hz=([.\d-]+) preference=(\d+) cap=(\d+) sync=(Enabled|Disabled) frames=(\d+) fps=([\d.]+) p95_ms=([\d.]+) unchanged=True\r?$')
    Confirm-Chapter ($log.Contains("SHA256 $hash") -and $shots.Count -eq $matrix.Count -and
        $log.TrimEnd().EndsWith('DISPLAY_BOOT_OK cases=13 preserved=True')) '重启证据与发行包'
    $observed=@{}
    foreach($row in $shots){
        $g=$row.Groups
        $p=$g[1].Value
        $wide=$p -notin 'default','old'
        $sync=$p -in 'default','old','screen'
        $big=$p -in 'old','160','240'
        $label=if($p -match '^\d+$'){[int]$p}else{0}
        $ceiling=if($p -eq 'auto'){
            if([double]$g[5].Value -lt 24){144}else{[Math]::Min(1000,[int][Math]::Round([double]$g[5].Value))}
        }else{$label}
        $fps=[double]$g[10].Value
        $frames=[int]$g[9].Value
        Confirm-Chapter ($p -cin $matrix -and !$observed.ContainsKey($p) -and
            $g[3].Value -ceq $wide.ToString() -and $g[4].Value -ceq $big.ToString() -and
            ($g[8].Value -ceq 'Enabled') -eq $sync -and
            [int]$g[6].Value -eq $label -and [int]$g[7].Value -eq $ceiling -and
            (($wide -and $g[2].Value -ceq '3840x2160') -or (!$wide -and $g[2].Value -ceq '2560x1440')) -and
            $fps -gt 0 -and $frames -ge 2 -and ($frames/$fps) -ge 3.99 -and
            [double]$g[11].Value -gt 0 -and (!$ceiling -or $fps -le 1.05*$ceiling)) "重启设置 $p"
        $landing=[regex]::Match($log,"(?m)^profile=$p DISPLAY_LAND_OK flight_ms=([.\d]+) touch_frame_ms=([.\d]+) frames=(\d+) p95_ms=([.\d]+) max_ms=([.\d]+) playing=True\r?$")
        Confirm-Chapter ($landing.Success -and [int]$landing.Groups[3].Value -ge 2 -and
            [double]$landing.Groups[1].Value -gt 0 -and [double]$landing.Groups[2].Value -gt 0 -and
            [double]$landing.Groups[4].Value -gt 0 -and [double]$landing.Groups[5].Value -ge [double]$landing.Groups[2].Value) "实际启动与降落 $p"
        $observed[$p]=$fps
    }
    "STARTUP_OK $tag modes=$($observed.Count) fullscreen=3840x2160 restored=True auto_fps=$($observed['auto'])"
}

# Read the shipped ledgers and the actual captured frame clock. No engine API.
function Test-PassageRecords {
    $archive=Get-Content "$prefix-存档兼容.txt" -Raw
    $compat=@(Import-Csv "$prefix-存档兼容.csv")
    Confirm-Chapter ($archive.Contains("SHA256 $hash") -and
        $archive.Contains('COMPATIBILITY_OK checked=251 imported=47 original_rules=116 replay=251 years=502 preserved=True') -and
        $compat.Count -eq 251 -and @($compat|Where-Object 处理方式 -eq '年初新分支').Count -eq 47) '跨版本存档复核'
    $seen=[Collections.Generic.HashSet[string]]::new()
    foreach($record in $compat){
        $delta=[long]$record.续跑到秒-[long]$record.模拟秒
        $eligible=$record.处理方式 -eq '年初新分支'
        Confirm-Chapter ($seen.Add($record.档案) -and $record.原件未改 -ceq 'True' -and $record.重演一致 -ceq 'True' -and
            $delta -eq 63072000 -and $record.续跑摘要 -cmatch '^[0-9A-F]{64}$' -and
            (($eligible -and $record.当前规则 -ceq 'V1.0') -or (!$eligible -and $record.原规则 -ceq $record.当前规则))) "继承与重演 $($record.档案)"
    }
    $path="$prefix-对账"
    $ships=@(Import-Csv -LiteralPath "$path\逐船交付.csv")
    $journal=@(Import-Csv -LiteralPath "$path\飞行记录.csv")
    $letters=@(Import-Csv -LiteralPath "$path\来信与决定.csv")
    $ports=@(Import-Csv -LiteralPath "$path\同号地区.csv")
    $twins=@(Import-Csv -LiteralPath "$path\补给对照.csv"|Where-Object 年份 -eq 10)
    $ordinary=@(Import-Csv -LiteralPath "$path\自由发展.csv")
    $airship=@{}
    $signal=@{}
    $receipts=0
    foreach($letter in $letters){
        $place=$letter.世界
        $position=$letter.信件编号
        $from=[long]$letter.发出秒
        $when=[long]$letter.应到秒
        $key="$place-$position"
        $first=[Math]::Ceiling([double]$letter.距离*500)
        Confirm-Chapter ($when -eq $from+$first -and $when -gt $from -and [long]$letter.处理秒 -eq $when) "通信时刻 $key"
        if([int]$letter.回复哪封 -ne 0){
            $prior=$signal["$place-$($letter.回复哪封)"]
            if($letter.类别 -ceq 'DockReport' -and $prior.类别 -ceq 'Clearance'){
                # An arrival report cites the clearance issued by the same
                # harbour. It is sent only once that flight has unloaded.
                $matching=@($ships|Where-Object {$_.世界 -ceq $place -and $_.航次 -eq $letter.航次})
                Confirm-Chapter ($matching.Count -eq 1 -and [long]$matching[0].结束秒 -eq $from -and
                    $matching[0].许可 -eq $prior.信件编号 -and $prior.发件地 -ceq $letter.发件地 -and
                    $prior.收件地 -ceq $letter.收件地 -and $prior.漏收 -eq 'False') "靠岸回执 $key"
            }else{
                Confirm-Chapter ($prior -and $prior.收件地 -ceq $letter.发件地 -and $prior.发件地 -ceq $letter.收件地 -and
                    [long]$prior.应到秒 -le $from -and $prior.漏收 -eq 'False') "不得提前回信 $key"
            }
        }
        if($letter.漏收 -eq 'False'){
            Confirm-Chapter ([long]$letter.接收知道秒 -eq $when -and [long]$letter.原始数据秒 -eq $from -and
                $letter.决定.Length -gt 0) "接收方获知时刻 $key"
        }else{
            Confirm-Chapter ($letter.漏收 -ceq 'True' -and !$letter.接收知道秒 -and !$letter.决定 -and !$letter.当时库存) "漏收记录 $key"
        }
        $signal.Add($key,$letter)
    }
    foreach($s in $ships){
        $k="$($s.世界)-$($s.航次)"
        $airship.Add($k,$s)
        foreach($column in '登船','待入籍','入籍','装粮','消耗','余粮','损耗','粮入库','港口施工','装料','发射','空间站','探测器','建营','余料','料入库'){
            if([int]$s.$column -lt 0){throw "$k 存在负数 $column"}
        }
        Confirm-Chapter ([int]$s.装粮 -eq [int]$s.消耗+[int]$s.余粮+[int]$s.损耗+[int]$s.粮入库 -and
            [int]$s.装料 -eq [int]$s.发射+[int]$s.空间站+[int]$s.探测器+[int]$s.建营+[int]$s.余料+[int]$s.料入库 -and
            [int]$s.登船 -eq [int]$s.待入籍+[int]$s.入籍 -and [int]$s.签收次数 -in 0,1) "物资或人口 $k"
        if([long]$s.结束秒 -gt 0){
            Confirm-Chapter ([long]$s.结束秒 -gt [long]$s.着陆秒 -and [long]$s.着陆秒 -gt [long]$s.发射秒 -and
                [long]$s.发射秒 -gt [long]$s.立项秒 -and [int]$s.签收次数 -eq 1 -and [int]$s.待入籍 -eq 0) "单次签收 $k"
            $receipts++
        }else{Confirm-Chapter ([int]$s.签收次数 -eq 0) "在途提前交付 $k"}
        if([int]$s.许可 -gt 0){
            $permission=$signal["$($s.世界)-$($s.许可)"]
            Confirm-Chapter ($permission.类别 -ceq 'Clearance' -and $permission.漏收 -ceq 'False' -and
                [long]$permission.接收知道秒 -le [long]$s.立项秒 -and $permission.发件地 -ceq $s.终点 -and
                $permission.收件地 -ceq $s.起点) "无许可立项 $k"
        }
    }
    $crossings=@($ships|Where-Object {[int]$_.许可 -gt 0})
    Confirm-Chapter ($crossings.Count -eq 3 -and @($crossings|Where-Object 世界 -like '* B').Count -eq 0 -and
        @($letters|Where-Object 漏收 -eq 'True').Count -eq 3) '双星、三星与未回应对照'
    $lines=@{}
    foreach($r in $journal){
        $k="$($r.世界)-$($r.航次)"
        if(!$airship.ContainsKey($k)){throw "孤立航段 $k"}
        if(!$lines.ContainsKey($k)){$lines.Add($k,[Collections.Generic.List[object]]::new())}
        $log=$lines[$k]
        if($log.Count -and [long]$log[-1].模拟秒 -gt [long]$r.模拟秒){throw "航段倒序 $k"}
        $log.Add($r)
    }
    foreach($k in $airship.Keys){
        $s=$airship[$k]
        $log=$lines[$k]
        $end=$log[-1]
        Confirm-Chapter ([long]$log[0].模拟秒 -eq [long]$s.立项秒 -and
            @($log|Where-Object 阶段 -eq 'Received').Count -eq [int]$s.签收次数 -and
            ([int]$s.签收次数 -eq 0 -or [long]$end.模拟秒 -eq [long]$s.结束秒)) "任务与流水 $k"
    }
    $tape=@(Import-Csv -LiteralPath "$prefix-逐帧航程.csv")
    $at=@{'1'=0;'2'=0}
    foreach($f in $tape){
        $id=$f.ship
        $log=$lines["第一艘移民船 A-$id"]
        $i=$at[$id]
        while($i+1 -lt $log.Count -and [long]$log[$i+1].模拟秒 -le [long]$f.simulation_seconds){$i++}
        $at[$id]=$i
        $event=$log[$i]
        if($event.阶段 -cne $f.phase -or [long]$event.模拟秒 -gt [long]$f.simulation_seconds -or
            [int]$event.人数 -ne [int]$f.people -or [int]$event.随船粮 -ne [int]$f.food){
            throw "实机与独立航程流水不一致  第 $($f.frame) 帧  船号 $id  $($event.阶段)"
        }
    }
    $days=@($ports|Group-Object 经过天数)
    foreach($pair in $days){
        $a,$b=$pair.Group
        Confirm-Chapter ($pair.Count -eq 2 -and $a.文明 -eq $b.文明 -and $a.司机 -ne $b.司机 -and
            $a.完整地址 -like '*P2 · R0*' -and $b.完整地址 -like '*P3 · R0*' -and
            $a.封路 -ceq 'False' -and ($b.封路 -ceq 'True') -eq ([int]$b.经过天数 -gt 575)) '封路地点或司机串线'
    }
    Confirm-Chapter ($days.Count -eq 63 -and [int]$ports[0].装车 -eq 30 -and [int]$ports[1].装车 -eq 10 -and
        [int]$ports[-2].送达 -eq [int]$ports[0].送达+30 -and [int]$ports[-1].装车 -eq 10) '同号地区装货验证'
    Confirm-Chapter ($twins.Count -eq 2 -and [int]$twins[0].新城人口 -eq 178 -and [int]$twins[0].新城粮 -eq 38 -and
        [int]$twins[1].新城人口 -eq 133 -and [int]$twins[1].新城粮 -eq 0 -and $twins[1].自治 -eq 'True') '断供后果'
    $colonies=0
    foreach($seed in $ordinary){
        if([int]$seed.观察年数 -ne 130){throw '普通开局未跑到 130 年'}
        if(!$seed.建城秒){continue}
        $s=$airship["普通世界 $($seed.种子)-1"]
        Confirm-Chapter ($s.终点 -ceq $seed.新城地址 -and [long]$s.结束秒 -eq [long]$seed.建城秒) "普通开局 $($seed.种子)"
        $colonies++
    }
    Confirm-Chapter ($ordinary.Count -eq 12 -and $colonies -eq 5) '普通开局数量'
    "PASSAGE_LEDGER_OK ships=$($ships.Count) deliveries=$receipts log=$($journal.Count) lightspeed=$($letters.Count) frames=$($tape.Count) paired_days=$($days.Count) colonies=$colonies"
}
