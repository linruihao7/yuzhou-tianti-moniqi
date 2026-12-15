#requires -Version 7
param(
    [ValidateSet('habitat','drydock','flotilla','helium')][string[]]$Set=@('habitat','drydock','flotilla','helium'),
    [string]$Blender='I:\Apps\Blender 5.2.1\blender.exe',
    [switch]$FromModels,[switch]$Publish
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$art=Join-Path $root 'Art\Space'
$out=Join-Path $root ('.local\space-assets-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $out|Out-Null
Write-Host "SPACE_OUT $out"
foreach($stem in $Set){
    $options=@('--background','--factory-startup','--disable-autoexec','-t','3')
    if($FromModels){$options+=(Resolve-Path -LiteralPath "$art\$stem.blend").Path}
    $options+=@('--python-exit-code','5','--python',"$art\publish.py",'--',$stem,$out)
    $argsList=($options|ForEach-Object{'"'+$_+'"'})-join ' '
    $p=Start-Process -FilePath $Blender -WindowStyle Hidden -ArgumentList $argsList -WorkingDirectory $art -RedirectStandardOutput "$out\$stem.log" -RedirectStandardError "$out\$stem.err" -PassThru
    if(!$p.WaitForExit(300000)){throw "Blender 仍在生成 $stem　$out"}
    $ok=Select-String -LiteralPath "$out\$stem.log" -Pattern 'SPACE_BAKE_OK'
    if($p.ExitCode -or !$ok -or !(Test-Path "$out\$stem.spa")){
        Get-Content "$out\$stem.log" -Tail 12
        Get-Content "$out\$stem.err" -Tail 16
        throw "模型校验失败 $stem"
    }
    Write-Host $ok.Line
}
# Bake from the proposed GLB conversion(s) and the other installed sets.
# Never publish a mismatched atlas after a partial rebuild.
& "$PSScriptRoot\BakeSpace.ps1" -Staging $out -Publish:$Publish
if($Publish){
    # Keep editable masters on replay. A new procedural sheet is an explicit replacement.
    foreach($stem in $Set){
        if(!$FromModels -and (Test-Path "$art\$stem.blend")){Copy-Item -LiteralPath "$art\$stem.blend" -Destination "$out\$stem.previous.blend"}
        foreach($suffix in 'blend','glb','json'){
            if(Test-Path "$out\$stem.$suffix"){Copy-Item -LiteralPath "$out\$stem.$suffix" -Destination $art -Force}
        }
        Copy-Item -LiteralPath "$out\$stem.spa" -Destination "$root\Client" -Force
    }
}
