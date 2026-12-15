#requires -Version 7
# No original scene, packaged binary, user profile or release report is changed.
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\Env.ps1"
$trial=Join-Path $Local ('Inspection-'+[guid]::NewGuid().ToString('N').Substring(0,9))
$Local=$trial
$env:APPDATA=Join-Path $trial 'roaming'
$env:LOCALAPPDATA=Join-Path $trial 'windows'
$copy=Join-Path $trial 'Client'
New-Item -ItemType Directory -Path $copy,"$trial\Core",$env:APPDATA,$env:LOCALAPPDATA|Out-Null
Get-ChildItem $Client -File|Copy-Item -Destination $copy
Get-ChildItem "$Root\Core" -File|Copy-Item -Destination "$trial\Core"
$check=Join-Path $copy 'Main.Verification.cs'
$src=Get-Content -LiteralPath $check -Raw
$token='if (await ReleaseProbe(args, folder))'
if(!$src.Contains($token)){throw '找不到验证入口'}
$probe=@'
if(args.Contains("--inspection"))
{
    Check(_testing && !_playerWindow && AudioServer.GetDriverName()=="Dummy" && DisplayServer.GetName()=="headless","isolated test");
    StartVista();Flow(10);
    GD.Print($"INSPECT start rules={_world.Rules} PathOpening={PathOpening} preloaded={_world.Settings.Cooperation}");
    VistaAct("system");Flow(48);VistaAct("land");Flow(64);
    GD.Print($"INSPECT afterSystem landed={Landed} primordial={_world.Primordial} cooperation={_world.Settings.Cooperation} paths={_world.HasPaths}");
    if(!Landed){VistaAct("land");Flow(64);}
    Tour(_towns.PickResident(0),true);Flow(5);
    PathAction("tab0");var initial=Area;
    PathAction("townNext");var picked=Area;
    Flow(2);
    GD.Print($"INSPECT town follow={_follow} initial={initial} selected={picked} afterRefresh={Area} lens={_lens}");
    PathAction("close");VistaAct("stop");PathAction("tab0");PathAction("townNext");picked=Area;Flow(2);
    GD.Print($"INSPECT control follow={_follow} selected={picked} afterRefresh={Area}");
    PathAction("close");
    var old=_world;
    BeginEpisode(0);Flow(3);
    var active=_world;
    GD.Print($"INSPECT preJump mode={_world.Scene} episode={Episode!=null} original={Episode?.Original.World==old} lens={_lens}");
    if(_lens==Lens.Journal)VistaBack();
    VistaAct("skip");GD.Print($"INSPECT jumpPage={_board} shelf={_shelf}");
    JumpToEvent();Flow(3);
    GD.Print($"INSPECT postJump seconds={_world.Seconds} sameWorld={_world==active} episode={Episode!=null} keptPair={_episode!=null} board={_board}");
    if(!InVista)ReturnToVista();Flow(3);
    GD.Print($"INSPECT afterReturn episode={Episode!=null} keptPair={_episode!=null} original={_world==old}");
    GD.Print($"INSPECT date={FlightDate(189232966368000L)}");
    GD.Print("INSPECTION_DONE");
    await CloseVerification();
    return;
}
'@
$src.Replace($token,$probe+$token)|Set-Content -LiteralPath $check -Encoding utf8
Write-Output $trial
Invoke-CosmosDotnet build "$copy\Cosmos.csproj" -c Debug --nologo -v q
Invoke-CosmosHeadless $Godot @('--path',$copy,'--import') 'import' *> "$trial\import.txt"
Invoke-CosmosHeadless $Godot @('--path',$copy,'--quit-after','360','--','--verify','--pathscheck','--inspection') 'inspection' *> "$trial\run.txt"
$rows=Get-Content "$trial\inspection.log" | Where-Object {$_ -match '^(INSPECT|COSMOS_READY)'}
if($rows -notcontains 'INSPECTION_DONE'){throw '验证未完成'}
$rows|Tee-Object -FilePath "$Reports\万象版-项目盘点-交互.txt"
