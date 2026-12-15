# Keep every published edition in a separate directory. Reading an older
# package for measurement does not depend on the current working tree version.
function Get-CosmosEdition([int]$Chapter=0,[string]$SourceRoot=(Split-Path $PSScriptRoot)) {
    $spec = Get-Content -LiteralPath (Join-Path $SourceRoot 'Core\Chapters.cs') -Raw
    $current = [int]([regex]::Match($spec,'const int ReleaseChapter\s*=\s*(\d+);').Groups[1].Value)
    if(!$Chapter){$Chapter=$current}
    if($Chapter -eq $current -and $Chapter -ge 9){
        $version=[regex]::Match($spec,'const string BuildVersion\s*=\s*"([0-9.]+)"').Groups[1].Value
        $title=[regex]::Match($spec,'const string EditionName\s*=\s*"([^"]+)"').Groups[1].Value
        $rule=[regex]::Match($spec,("\b"+$Chapter+'\s*=>\s*"([A-Z][0-9.]+)"')).Groups[1].Value
        $dir=[regex]::Match($spec,("\b"+$Chapter+'\s*=>\s*"(saves-[a-z-]+)"')).Groups[1].Value
        $config=Get-Content -LiteralPath (Join-Path $SourceRoot 'Client\project.godot') -Raw
        if(!$title -or !$version -or !$rule -or !$dir -or !$config.Contains('config/version="'+$version+'"')){
            throw '工程配置与内核发行元数据不匹配，请检查项目版本、规则及存档目录。'
        }
        return [pscustomobject]@{Number=$Chapter;Name=$title;Rules=$rule;Version=$version;Directory=$dir;Format=($Chapter+4)}
    }
    if($Chapter -eq 16){
        return [pscustomobject]@{Number=16;Name='湖岸版';Rules='S6.0';Version='0.15.0';Directory='saves-lake';Format=20}
    }
    if($Chapter -eq 15){
        return [pscustomobject]@{Number=15;Name='烘光版';Rules='S5.0';Version='0.14.2';Directory='saves-haven';Format=19}
    }
    if($Chapter -eq 14){
        return [pscustomobject]@{Number=14;Name='锻星版';Rules='S4.0';Version='0.13.0';Directory='saves-forge';Format=18}
    }
    if($Chapter -eq 13){
        return [pscustomobject]@{Number=13;Name='探冰版';Rules='S3.0';Version='0.12.0';Directory='saves-ice';Format=17}
    }
    if($Chapter -eq 12){
        return [pscustomobject]@{Number=12;Name='合港版';Rules='S2.0';Version='0.11.0';Directory='saves-station';Format=16}
    }
    if($Chapter -eq 11){
        return [pscustomobject]@{Number=11;Name='巡天版';Rules='S1.1';Version='0.10.1';Directory='saves-survey';Format=15}
    }
    if($Chapter -eq 10){
        return [pscustomobject]@{Number=10;Name='初轨版';Rules='S1.0';Version='0.10.0';Directory='saves-orbital';Format=14}
    }
    if($Chapter -eq 9){
        return [pscustomobject]@{Number=9;Name='万象修订版';Rules='R1.1';Version='0.9.21';Directory='saves-revision';Format=13}
    }
    $names = @('外交版','家族版','贸易版','灾害版','远航版','万象版')
    $rules = @('D1.0','K1.0','T1.0','H1.0','V1.0','R1.0')
    if ($Chapter -lt 3 -or $Chapter -gt 8) { throw '更新阶段无效' }
    $def = [pscustomobject]@{ Number=$Chapter; Name=$names[$Chapter-3]; Rules=$rules[$Chapter-3]; Version=if($Chapter -eq 8){"0.9.20"}else{"0.9.$(11+$Chapter)"} }
    if($current -eq $Chapter -and (!$spec.Contains('BuildVersion="'+$def.Version+'"') -or !$spec.Contains('EditionName="'+$def.Name+'"'))) {throw '发行版本与数值规格不一致'}
    return $def
}
