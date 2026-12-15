#requires -Version 7
param([string]$Blender='I:\Apps\Blender 5.2.1\blender.exe',[string]$Layout,[string]$EditedBlend)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$art=Join-Path $root 'Art\Haven'
$destination=Join-Path $root ('.local\arc-kit-'+[guid]::NewGuid().ToString('N').Substring(0,9))
New-Item -ItemType Directory -Path $destination|Out-Null
if($EditedBlend){
    $inputPath=(Resolve-Path -LiteralPath $EditedBlend).Path
    if([IO.Path]::GetExtension($inputPath) -ne '.blend'){throw '需要 Blender 源文件'}
    $argsList=@('--background','--factory-startup','--disable-autoexec','-t','3',$inputPath,'--python-exit-code','5','--python',"$art\publish.py",'--',$destination)
}else{
    if(!$Layout){$Layout=Join-Path $art 'assembly.json'}
    $inputPath=(Resolve-Path -LiteralPath $Layout).Path
    $argsList=@('--background','--factory-startup','--disable-autoexec','-t','3','--python-exit-code','5','--python',"$art\assemble.py",'--',$inputPath,$destination)
}
Write-Output "KIT_ROOT $destination"
$argv=($argsList|ForEach-Object{'"'+$_+'"'})-join ' '
$proc=Start-Process -FilePath $Blender -WindowStyle Hidden -ArgumentList $argv -WorkingDirectory $art -RedirectStandardOutput "$destination\blender.log" -RedirectStandardError "$destination\blender.err" -PassThru
if(!$proc.WaitForExit(180000)){throw "进程仍在运行，检查 $destination"}
if($proc.ExitCode -or !(Test-Path "$destination\Haven.glb")){
    Get-Content "$destination\blender.log" -Tail 12
    Get-Content "$destination\blender.err" -Tail 15
    throw 'Blender 建模未完成'
}
Get-Content "$destination\blender.log"|Select-String 'PUBLISH_OK|Blender quit'
Get-FileHash -LiteralPath "$destination\Haven.glb" |Select-Object Hash
