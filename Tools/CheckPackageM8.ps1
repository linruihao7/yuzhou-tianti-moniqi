#requires -Version 7
# 只使用新解压目录，常规开局和两次独立验证均不连接任何外部服务。
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Env.ps1"
$zip = "$Build-win64.zip"
$hash = (Get-FileHash -LiteralPath $zip).Hash
if (!(Get-Content "$Reports\M8-SHA256.txt" -Raw).StartsWith($hash)) { throw '版本校验失败' }
$trial = Join-Path $Local ("M8-本地依赖验证-" + [guid]::NewGuid().ToString('N').Substring(0,10))
Expand-Archive -LiteralPath $zip -DestinationPath $trial
$directory = Join-Path $trial '白湾寒潮-M8'
$exe = Join-Path $directory '白湾寒潮.exe'
$files = @(Get-ChildItem -LiteralPath $directory -Recurse -File -Force)
if ($files.Count -lt 190 -or $files.Count -ne @(Get-ChildItem -LiteralPath $Build -Recurse -File -Force).Count) { throw '安装文件数量不符' }
foreach ($file in $files) {
    $name = [IO.Path]::GetRelativePath($directory,$file.FullName)
    $direct = Join-Path $Build $name
    if ((Get-FileHash -LiteralPath $direct).Hash -cne (Get-FileHash $file.FullName).Hash) { throw "文件差异 $name" }
}
foreach ($name in '试玩说明.txt','模拟规则与已知限制.txt','反馈表.html','版本与默认配置.txt') {
    if ((Get-FileHash "$Root\Docs\M8-$name").Hash -ne (Get-FileHash "$directory\$name").Hash) { throw "说明不一致 $name" }
}
$save = @(Get-ChildItem -LiteralPath "$directory\白湾分歧样档" -Filter '*.json')
if ($save.Count -ne 1 -or (Get-FileHash $save[0].FullName).Hash -ne 'B2A1B5D79D487D60D8F9C32AA51A9C0212338B10C4B39A4870D5568FF1526A49') { throw '分歧样档错误' }
if ((Get-FileHash "$Root\Client\NotoSansSC-VF.ttf").Hash -ne '763146584CF0710223441356B4395E279021B0806C196614377A7A0174AE074A' -or
    (Get-FileHash "$Root\Docs\NotoSansSC-OFL.txt").Hash -ne (Get-FileHash "$directory\Licenses\NotoSansSC-OFL.txt").Hash) { throw '字体或许可不匹配' }

# 验证自包含启动。代理设置限本脚本及子进程，不改用户的网络、注册表或系统防火墙。
$env:HTTP_PROXY = $env:HTTPS_PROXY = $env:ALL_PROXY = 'http://127.0.0.1:1'
$env:NO_PROXY = ''
$env:PATH = "$env:SystemRoot\System32;$env:SystemRoot"
$env:DOTNET_ROOT = $null
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:APPDATA = Join-Path $trial '独立应用数据'
$env:LOCALAPPDATA = Join-Path $trial '临时数据'
New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA | Out-Null
$pair = Join-Path $trial '重新加载'
$probe = Join-Path $trial '校验副本'
$logs = @()
foreach ($mode in 'initial','write','read') {
    $tag = 'M8-local-' + $mode
    $opts = if ($mode -eq 'initial') { @('--','--check-close') } else {
        @('--quit-after','480','--','--verify','--probe',$probe,"--$mode-pair",$pair)
    }
    Invoke-CosmosHeadless $exe $opts $tag
    $log = Get-Content -LiteralPath "$Local\$tag.log" -Raw
    if ($log -notmatch 'COSMOS_READY 0.8.0   rules=M7.1   seed=20261212   display=headless' -or
        $log -match 'WARNING:|ERROR:|VERIFY_FAILED') { throw "解压验证失败 $mode" }
    if ($mode -eq 'initial' -and !$log.Contains('M8_CLOSE_OK')) { throw '常规关闭流程未走完' }
    if ($mode -ne 'initial' -and ($log -notmatch 'COSMOS_VERIFY_OK' -or
        $log -notmatch 'M8_FONT_OK' -or [regex]::Matches($log,"M[4567]_HANDOFF_$($mode.ToUpperInvariant())").Count -ne 4)) {
        throw "读写证据不足 $mode"
    }
    $logs += "[$mode]"
    $logs += ($log -split '\r?\n' | Where-Object { $_ -match '^COSMOS_|^M[4567]_HANDOFF|^M8_' })
}
if (@(Get-ChildItem $pair -Recurse -Filter '*.json').Count -ne 8) { throw '重启读档数不符' }
@("M8_PACKAGE_OK  sha256=$hash  files=$($files.Count)  starts=3  reload=8",
    '全新中文目录。独立配置，限制 PATH 至 Windows 系统目录，未启用系统 SDK。仅子进程使用不可用的代理。',
    '验证本地运行依赖，未切断整机网络。启动与测试均为后台静音。') + $logs |
    Set-Content "$Reports\M8-解压复测.txt" -Encoding utf8
Get-Content "$Reports\M8-解压复测.txt" -TotalCount 1
