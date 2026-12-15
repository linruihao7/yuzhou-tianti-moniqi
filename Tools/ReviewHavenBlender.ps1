#requires -Version 7
# Use an isolated source snapshot for the art review. Never load preview code or assets into the released game.
param([Parameter(Mandatory)][ValidateSet('Layout','Draft','Compare','Film','Speed')][string]$Mode)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Env.ps1"
$uid=[guid]::NewGuid().ToString('N').Substring(0,9)
$trial=Join-Path $Local "arc-$uid"
$preview=Join-Path $trial 'Client'
$art=Join-Path $Root 'Art\Haven'
$frames=Join-Path $trial 'frames'
$env:APPDATA=Join-Path $trial 'profile'
$env:LOCALAPPDATA=Join-Path $trial 'local'
New-Item -ItemType Directory -Path $frames,$env:APPDATA,$env:LOCALAPPDATA,$preview,"$trial\Core"|Out-Null
foreach($d in 'Core','Client'){
    Get-ChildItem -LiteralPath "$Root\$d" -File | Copy-Item -Destination "$trial\$d"
}
Copy-Item -LiteralPath "$art\HavenReview.cs" -Destination $preview
function Add-ArcReviewHook($File,$Before,$After){
    $filePath=Join-Path $preview $File
    $source=Get-Content -LiteralPath $filePath -Raw
    if(([regex]::Matches($source,[regex]::Escape($Before))).Count -ne 1){ throw "预览接口已改变 $File" }
    $source.Replace($Before,$After)|Set-Content -LiteralPath $filePath -Encoding utf8
}
Add-ArcReviewHook 'Main.VistaChecks.cs' 'if(folder!=null && args.Contains("--haven-check"))' 'if(folder!=null && args.Contains("--haven-review")){await HavenReview(folder);return;}
        if(folder!=null && args.Contains("--haven-check"))'
Add-ArcReviewHook 'HavenKit.Scene.cs' 'Illuminate(light);' 'Reframe();Illuminate(light);'
Add-ArcReviewHook 'HavenKit.cs' 'var mesh=original;' 'original=ReviewPart(original,form,style,variant);
            var mesh=original;'
# Keep the original A side procedural after production adoption. The three
# comparison hooks below exist in the trial copy only.
Add-ArcReviewHook 'HavenKit.Geometry.cs' 'if(SpaceFleet.Civil(id,lod,style,variant) is {} vessel)return vessel;' '/* legacy baseline'
Add-ArcReviewHook 'HavenKit.Geometry.cs' 'var geometry=new Geometry(lod);' '*/ var geometry=new Geometry(lod);'
Add-ArcReviewHook 'HavenKit.cs' 'int level=ground?0:body.Lod;' 'int level=ground?0:body.Lod;bay=-1;'
$env:COSMOS_REVIEW_MODE=$Mode
$env:COSMOS_REVIEW_ART=$art
$log=Join-Path $trial 'game.log'
Write-Output "REVIEW_ROOT $trial"
Invoke-CosmosDotnet build "$preview\Cosmos.csproj" -c Debug --verbosity quiet
Invoke-CosmosHeadless $Godot @('--path',$preview,'--import') "arc-import-$uid"
$size=switch($Mode){'Layout'{'1280x720'} 'Draft'{'1280x720'} 'Film'{'1920x1080'} default{'3840x2160'}}
$opts=@('--path',$preview,'--audio-driver','Dummy','--resolution',$size,'--disable-vsync','--max-fps',$(if($Mode -eq 'Speed'){'240'}else{'60'}),'--log-file',$log,'--','--frames',$frames,'--vista','--haven-check','--haven-review')
try { & "$PSScriptRoot\RenderOffscreen.ps1" -Exe $Godot -Arguments $opts -Timeout 360 }
finally {if(Test-Path $log){Get-Content $log -Tail 10}}
$body=Get-Content $log -Raw
if($body -match 'ERROR:|VERIFY_FAILED|instances leaked|Unhandled exception' -or !$body.Contains('VISTA_FRAMES_OK') -or !$body.Contains("ARC_OK $Mode $size")){throw "旋转城预览未通过 $log"}
Write-Host "ARC_PASS $frames"
