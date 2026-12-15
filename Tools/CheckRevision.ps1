#requires -Version 7
param([switch]$FromSource,[ValidateSet(0,14,15,16,17)][int]$Chapter=0)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
. "$PSScriptRoot\ChapterEdition.ps1"
$release=Get-CosmosEdition $Chapter
$current=Get-CosmosEdition
if($FromSource -and $release.Number -ne $current.Number){throw '旧版复验须使用该版发行包。'}
$tag=$release.Name
$trial=Join-Path $Local ("revision-"+[guid]::NewGuid().ToString('N'))
$profileRoot=Join-Path $trial 'profile'
$fixture=Join-Path $profileRoot 'Godot\app_userdata\白湾寒潮\revision-fixture'
New-Item -ItemType Directory -Path $fixture | Out-Null
$summary=Join-Path $trial 'check.txt'
Push-Location -LiteralPath $Root
try {
    foreach($edition in '远航版','万象版'){
        Invoke-CosmosDotnet build Tools/RevisionFixture/RevisionFixture.csproj -c Release '-t:Rebuild' "-p:Edition=$edition" -v q
        $folder=if($edition -eq '远航版'){'saves-passage'}else{'saves-paths'}
        $dll="Tools\RevisionFixture\bin\Release\net8.0"
        if((Get-FileHash "$dll\Cosmos.Core.dll").Hash -ne (Get-FileHash "Builds\白湾寒潮-$edition\data_Cosmos_windows_x86_64\Cosmos.Core.dll").Hash){throw '旧包内核不符'}
        Invoke-CosmosDotnet "$dll\RevisionFixture.dll" "$fixture\$folder" | Add-Content -LiteralPath $summary
    }
    # Use the actual 0.10.0 files, including the state between separation and
    # recovery. The release ledger pairs each original with its nine-year digest.
    $baseline=Join-Path $Reports '初轨版-航天核账'
    $ledger=@(Import-Csv -LiteralPath (Join-Path $baseline '货批与读档.csv'))
    $orbital=Join-Path $fixture (Get-CosmosEdition 10).Directory
    New-Item -ItemType Directory -Path $orbital | Out-Null
    $files=@(Get-ChildItem -LiteralPath (Join-Path $baseline '分歧前样档') -File -Filter '*.json')
    if($ledger.Count -ne 14 -or $files.Count -ne 14){throw '缺少初轨版的原始读档对照'}
    $hashes=@{}
    foreach($file in $files){
        $hash=(Get-FileHash -LiteralPath $file.FullName).Hash
        if($hashes.ContainsKey($hash) -or $hash -notin $ledger.存档SHA256){throw "初轨版样档指纹不符 $file"}
        $hashes[$hash]=$file.FullName
        Copy-Item -LiteralPath $file.FullName -Destination $orbital
    }
    # The published S1.1 corpus covers the first order, launch, storm,
    # probe release and salvage. Import isolated copies only.
    $surveyRoot=Join-Path $Reports '巡天版-航天核账'
    $surveyLedger=@(Import-Csv -LiteralPath (Join-Path $surveyRoot '落盘和物料.csv'))
    $surveyFiles=@(Get-ChildItem -LiteralPath (Join-Path $surveyRoot '样档') -File -Filter '*.json')
    $surveyReplay='1C5A67AC02DA69D5DB014078A7E9C262BC5EF8FFD92E49570049C378176233BF'
    if($surveyLedger.Count -ne 23 -or $surveyFiles.Count -ne 23 -or
       !(Get-Content -LiteralPath (Join-Path $surveyRoot '报告.txt') -Raw).Contains("hash=$surveyReplay")){
        throw '缺少巡天版原始样档或第 95 年重演摘要'
    }
    $survey=Join-Path $fixture (Get-CosmosEdition 11).Directory
    New-Item -ItemType Directory -Path $survey | Out-Null
    foreach($file in $surveyFiles){
        $hash=(Get-FileHash -LiteralPath $file.FullName).Hash
        if($hashes.ContainsKey($hash) -or $hash -notin $surveyLedger.样档SHA256){throw "巡天版样档指纹不符 $file"}
        $hashes[$hash]=$file.FullName
        Copy-Item -LiteralPath $file.FullName -Destination $survey
    }
    # S2.0 published all 30 slots on the delayed-supply route. Continue the
    # old rule set independently even for a slot that can open a new branch.
    $stationRoot=Join-Path $Reports '合港版-站务核账'
    $stationLedger=@(Import-Csv -LiteralPath (Join-Path $stationRoot '出资与落盘.csv'))
    $stationFiles=@(Get-ChildItem -LiteralPath (Join-Path $stationRoot '样档') -File -Filter '*.json')
    $stationEnd=@(Import-Csv -LiteralPath (Join-Path $stationRoot '三条历史.csv') |
        Where-Object { $_.历史 -eq '延误' -and $_.开工天数 -eq '370' })
    $stationReplay='D23C86ADA396E9936F5F7D95F70A15A7D9EDA833E312C0E3D5C25A9EDD81A499'
    if($stationLedger.Count -ne 30 -or $stationFiles.Count -ne 30 -or
       $stationEnd.Count -ne 1 -or $stationEnd[0].摘要 -ne $stationReplay){
        throw '缺少合港版原始样档或延误线第 370 天重演摘要'
    }
    $station=Join-Path $fixture (Get-CosmosEdition 12).Directory
    New-Item -ItemType Directory -Path $station | Out-Null
    foreach($file in $stationFiles){
        $hash=(Get-FileHash -LiteralPath $file.FullName).Hash
        if($hashes.ContainsKey($hash) -or $hash -notin $stationLedger.样档SHA256){throw "合港版样档指纹不符 $file"}
        $hashes[$hash]=$file.FullName
        Copy-Item -LiteralPath $file.FullName -Destination $station
    }
    # The first S3.0 slot is a new year with an outstanding mission.
    # Every old slot must reach the same published day-220 result under S3.0.
    $iceRoot=Join-Path $Reports '探冰版-冰原核账'
    $iceLedger=@(Import-Csv -LiteralPath (Join-Path $iceRoot '探冰落盘.csv'))
    $iceFiles=@(Get-ChildItem -LiteralPath (Join-Path $iceRoot '样档') -File -Filter '*.json')
    $iceEnd=@(Import-Csv -LiteralPath (Join-Path $iceRoot '考察结果.csv') | Where-Object 航次 -eq '正常')
    $iceReplay='CE4A0DFF1D702F24DAEACE878ECEBE8720D8206C3138E65EA70E00211FDA4C87'
    if($iceLedger.Count -ne 27 -or $iceFiles.Count -ne 27 -or
       $iceEnd.Count -ne 1 -or $iceEnd[0].摘要 -ne $iceReplay){
        throw '缺少探冰版原始样档或正常线第 220 天重演摘要'
    }
    $ice=Join-Path $fixture (Get-CosmosEdition 13).Directory
    New-Item -ItemType Directory -Path $ice | Out-Null
    foreach($file in $iceFiles){
        $hash=(Get-FileHash -LiteralPath $file.FullName).Hash
        if($hashes.ContainsKey($hash) -or $hash -notin $iceLedger.样档SHA256){throw "探冰版样档指纹不符 $file"}
        $hashes[$hash]=$file.FullName
        Copy-Item -LiteralPath $file.FullName -Destination $ice
    }
    if($release.Number -ge 15){
        # Pin both release ledgers, including the endings of all nine histories.
        # Cross-check every old revision and its continued S4.0 branch separately.
        $forgeRoot=Join-Path $Reports '锻星版-工业核账'
        $forgeSlots=Join-Path $forgeRoot '锻星落盘.csv'
        $forgeResults=Join-Path $forgeRoot '情景对照.csv'
        if((Get-FileHash -LiteralPath $forgeSlots).Hash -ne '7228B5B1352A87C5BC93528F53504A7BC90A718A35AD5A533F89AABF67F18A65' -or
           (Get-FileHash -LiteralPath $forgeResults).Hash -ne '72CDF587CFA59441CDD9B4689EB2408FD1D7FF1F784F710E901DF8820245D7B9'){
            throw '锻星版原始样档清单或结局对照指纹不符'
        }
        $forgeLedger=@(Import-Csv -LiteralPath $forgeSlots)
        $forgeEnd=@{}
        foreach($row in Import-Csv -LiteralPath $forgeResults){$forgeEnd.Add($row.情景,$row.摘要)}
        $forgeFiles=@(Get-ChildItem -LiteralPath (Join-Path $forgeRoot '样档') -File -Filter '*.json')
        if($forgeLedger.Count -ne 42 -or $forgeFiles.Count -ne 42 -or @($forgeLedger.情景 | Sort-Object -Unique).Count -ne 9){
            throw '缺少锻星版原始样档或情景'
        }
        $forge=Join-Path $fixture (Get-CosmosEdition 14).Directory
        New-Item -ItemType Directory -Path $forge | Out-Null
        foreach($file in $forgeFiles){
            $hash=(Get-FileHash -LiteralPath $file.FullName).Hash
            if($hashes.ContainsKey($hash) -or $hash -notin $forgeLedger.样档SHA256){throw "锻星版样档指纹不符 $file"}
            $hashes[$hash]=$file.FullName
            Copy-Item -LiteralPath $file.FullName -Destination $forge
        }
    }
    if($release.Number -ge 16){
        $havenRoot=Join-Path $Reports '旋城版-人口核账'
        $havenSlots=Join-Path $havenRoot '旋城落盘.csv'
        $havenResults=Join-Path $havenRoot '情景对照.csv'
        if((Get-FileHash -LiteralPath $havenSlots).Hash -ne '58DF8CF787951F8915662652C96D95C524A4AA8BC7E47A3F1E5C96C7C8794850' -or
           (Get-FileHash -LiteralPath $havenResults).Hash -ne '34AEE1198578C765A3E0150652CA80536054C7FA7D673FEED4E54DFD18A54BE9'){
            throw '旋城版原始样档清单或结局对照指纹不符'
        }
        $havenLedger=@(Import-Csv -LiteralPath $havenSlots)
        $havenEnd=@{}
        foreach($row in Import-Csv -LiteralPath $havenResults){$havenEnd.Add($row.情景,$row.结局摘要)}
        $havenFiles=@(Get-ChildItem -LiteralPath (Join-Path $havenRoot '样档') -File -Filter '*.json')
        if($havenLedger.Count -ne 35 -or $havenFiles.Count -ne 35 -or @($havenLedger.情景 | Sort-Object -Unique).Count -ne 5){
            throw '缺少旋城版原始样档或情景'
        }
        $haven=Join-Path $fixture (Get-CosmosEdition 15).Directory
        New-Item -ItemType Directory -Path $haven | Out-Null
        foreach($file in $havenFiles){
            $hash=(Get-FileHash -LiteralPath $file.FullName).Hash
            if($hashes.ContainsKey($hash) -or $hash -notin $havenLedger.SHA256){throw "旋城版样档指纹不符 $file"}
            $hashes[$hash]=$file.FullName
            Copy-Item -LiteralPath $file.FullName -Destination $haven
        }
    }
    if($release.Number -ge 17){
        $lakeRoot=Join-Path $Reports '湖岸版-历史复核'
        $lakeSlots=Join-Path $lakeRoot '湖岸落盘.csv'
        $lakeResults=Join-Path $lakeRoot '三线终点.csv'
        if((Get-FileHash -LiteralPath $lakeSlots).Hash -ne 'EDF06806239E476FF639F80E9451AFC35FA6EB030550252244F805D7F749C38A' -or
           (Get-FileHash -LiteralPath $lakeResults).Hash -ne '765A7E23997929AF1E50C2830EA47A2713D285373A54576D9B1BCA09E7416DB3'){
            throw '湖岸版原始样档清单或百年终点指纹不符'
        }
        $lakeLedger=@(Import-Csv -LiteralPath $lakeSlots)
        $lakeEnd=@{}
        foreach($row in Import-Csv -LiteralPath $lakeResults){$lakeEnd.Add($row.路线,$row.落盘续跑)}
        $lakeFiles=@(Get-ChildItem -LiteralPath (Join-Path $lakeRoot '样档') -File -Filter '*.json')
        if($lakeLedger.Count -ne 37 -or $lakeFiles.Count -ne 37 -or $lakeEnd.Count -ne 3){
            throw '缺少湖岸版原始样档或路线'
        }
        $lake=Join-Path $fixture (Get-CosmosEdition 16).Directory
        New-Item -ItemType Directory -Path $lake | Out-Null
        foreach($file in $lakeFiles){
            $hash=(Get-FileHash -LiteralPath $file.FullName).Hash
            if($hashes.ContainsKey($hash) -or $hash -notin $lakeLedger.SHA256){throw "湖岸版样档指纹不符 $file"}
            $hashes[$hash]=$file.FullName
            Copy-Item -LiteralPath $file.FullName -Destination $lake
        }
    }
    $prefix=@()
    if($FromSource){
        Invoke-CosmosDotnet build Client/Cosmos.csproj -c Debug -v q
        $exe=$Godot
        $prefix=@('--path',$Client)
    }else{
        $zip="Builds\白湾寒潮-$tag-win64.zip"
        $sha=(Get-FileHash $zip).Hash
        if(!(Get-Content "$Reports\$tag-SHA256.txt" -Raw).StartsWith($sha)){throw '发行包校验失败'}
        "ZIP $sha"|Add-Content -LiteralPath $summary
        Expand-Archive -LiteralPath $zip -DestinationPath $trial
        $exe=Join-Path $trial "白湾寒潮-$tag\白湾寒潮.exe"
        $env:PATH=$env:PATH.Replace("$env:DOTNET_ROOT;",'')
        $env:DOTNET_ROOT=$null
        $env:DOTNET_MULTILEVEL_LOOKUP='0'
    }
    $env:APPDATA=$profileRoot
    $env:LOCALAPPDATA=Join-Path $trial 'local'
    New-Item -ItemType Directory -Path $env:LOCALAPPDATA | Out-Null
    $Local=$trial
    foreach($test in 'revision-archive','pathscheck'){
        $expected=if($test -eq 'revision-archive'){"REVISION_ARCHIVE_OK version=$($release.Version) rules=$($release.Rules) format=$($release.Format)"}else{'CORRECTIONS_VIEW_OK'}
        Invoke-CosmosHeadless $exe ($prefix+@('--quit-after','1800','--','--verify',"--$test")) $test -Timeout 480
        $body=Get-Content "$trial\$test.log" -Raw
        if(!$body.Contains($expected) -or $body -match 'VERIFY_FAILED|instances leaked|ERROR:'){throw "回归失败 $test"}
        if($test -eq 'revision-archive'){
            foreach($row in $ledger){
                $hash=$row.存档SHA256
                if(!$body.Contains("source_sha256=$hash replay=$($row.重演摘要)") -or
                    (Get-FileHash -LiteralPath $hashes[$hash]).Hash -ne $hash){
                    throw "初轨版九年续跑或原档复核失败 $($row.名称)"
                }
            }
            'ORBITAL_ARCHIVE_OK format=14 rules=S1.0 originals=14 replays=14 yearsFromOrder=9' | Add-Content -LiteralPath $summary
            foreach($row in $surveyLedger){
                $hash=$row.样档SHA256
                if(!$body.Contains("BRANCH $($row.边界) S1.1 -> S1.1 second=$($row.模拟秒) source_sha256=$hash replay=$surveyReplay original=$($row.摘要)") -or
                    (Get-FileHash -LiteralPath $hashes[$hash]).Hash -ne $hash){
                    throw "巡天版九年续跑或原档复核失败 $($row.边界)"
                }
            }
            'SURVEY_ARCHIVE_OK format=15 rules=S1.1 originals=23 replays=23 yearsFromOrder=9' | Add-Content -LiteralPath $summary
            foreach($row in $stationLedger){
                $hash=$row.样档SHA256
                $rule=if($row.开工后天数 -eq '365'){$release.Rules}else{'S2.0'}
                if(!$body.Contains("STATION_SOURCE 合港 $($row.开工后天数) source_sha256=$hash original=$($row.世界摘要) replay=$stationReplay branch=$rule") -or
                    (Get-FileHash -LiteralPath $hashes[$hash]).Hash -ne $hash){
                    throw "合港版第 370 天续跑或原档复核失败 $($row.开工后天数)"
                }
            }
            'STATION_ARCHIVE_OK format=16 rules=S2.0 originals=30 replays=30 until=370 upgraded=1 retained=29' | Add-Content -LiteralPath $summary
            foreach($row in $iceLedger){
                $hash=$row.样档SHA256
                if(!$body.Contains("BRANCH 探冰 $($row.经过日) S3.0 -> S3.0 second=$($row.世界秒) source_sha256=$hash replay=$iceReplay original=$($row.世界摘要)") -or
                    (Get-FileHash -LiteralPath $hashes[$hash]).Hash -ne $hash){
                    throw "探冰版第 220 天续跑或原档复核失败 $($row.经过日)"
                }
            }
            'ICE_ARCHIVE_OK format=17 rules=S3.0 originals=27 replays=27 until=220 upgraded=0 retained=27' | Add-Content -LiteralPath $summary
            if($release.Number -ge 15){
                foreach($row in $forgeLedger){
                    $hash=$row.样档SHA256
                    $digest=$forgeEnd[$row.情景]
                    if(!$digest -or !$body.Contains("BRANCH 锻星 $($row.情景) $($row.经过日) S4.0 -> S4.0 second=") -or
                        !$body.Contains("source_sha256=$hash replay=$digest original=$($row.世界摘要)") -or
                        (Get-FileHash -LiteralPath $hashes[$hash]).Hash -ne $hash){
                        throw "锻星版续跑或原档复核失败 $($row.情景) $($row.经过日)"
                    }
                }
                'FORGE_ARCHIVE_OK format=18 rules=S4.0 originals=42 replays=42 routes=9 upgraded=0 retained=42' | Add-Content -LiteralPath $summary
            }
            if($release.Number -ge 16){
                foreach($row in $havenLedger){
                    $hash=$row.SHA256
                    $digest=$havenEnd[$row.情景]
                    $title="旋城 $($row.情景) $($row.经过日)"
                    $rule=if($title -in '旋城 三代 13870','旋城 断件 1095'){$release.Rules}else{'S5.0'}
                    if(!$digest -or !$body.Contains("BRANCH $title S5.0 -> $rule second=$($row.世界秒) source_sha256=$hash ") -or
                        !$body.Contains("HAVEN_SOURCE $title source_sha256=$hash original=$($row.摘要) replay=$digest branch=$rule") -or
                        (Get-FileHash -LiteralPath $hashes[$hash]).Hash -ne $hash){
                        throw "旋城版续跑或原档复核失败 $title"
                    }
                }
                'HAVEN_ARCHIVE_OK format=19 rules=S5.0 originals=35 replays=35 routes=5 upgraded=2 retained=33' | Add-Content -LiteralPath $summary
            }
            if($release.Number -ge 17){
                foreach($row in $lakeLedger){
                    $hash=$row.SHA256
                    $title=$row.边界
                    $route=if($title -match '自然'){'自然'}elseif($title -match '停机|退湖前一秒|新港离水|原港复通'){'停机'}else{'工程'}
                    $digest=$lakeEnd[$route]
                    $rule=if($title -in '自然 第1年','自然 第10年','自然 第50年','停机 第50年'){$release.Rules}else{'S6.0'}
                    if(!$digest -or !$body.Contains("BRANCH $title S6.0 -> $rule second=$($row.世界秒) source_sha256=$hash ") -or
                        !$body.Contains("LAKE_SOURCE $title source_sha256=$hash original=$($row.摘要) replay=$digest branch=$rule") -or
                        (Get-FileHash -LiteralPath $hashes[$hash]).Hash -ne $hash){
                        throw "湖岸版百年续跑或原档复核失败 $title"
                    }
                }
                'LAKE_ARCHIVE_OK format=20 rules=S6.0 originals=37 replays=37 routes=3 upgraded=4 retained=33' | Add-Content -LiteralPath $summary
            }
        }
        $body|Add-Content -LiteralPath $summary
    }
    Write-Host $summary
    if(!$FromSource -and $release.Number -eq $current.Number){Copy-Item -LiteralPath $summary -Destination "$Reports\$tag-旧档与交互.txt"}
} finally { Pop-Location }
