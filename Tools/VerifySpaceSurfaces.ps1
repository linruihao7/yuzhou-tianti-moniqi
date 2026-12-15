#requires -Version 7
# Verify that every requested pair reached the framebuffer of the same release.
param([string[]]$Scenes=@('space','forge','haven','station','survey','ice'))
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ChapterEdition.ps1"
$root=Split-Path $PSScriptRoot
$tag=(Get-CosmosEdition).Name
$sha=(Get-FileHash "$root\Builds\白湾寒潮-$tag-win64.zip").Hash
$folder=Join-Path $root ("Reports\$tag-实机\"+$sha.Substring(0,10))
$views=@{space=8;forge=1;haven=1;station=2;survey=1;ice=1}
$results=foreach($scene in $Scenes){
    $dir="$folder\Uhd\$scene"
    $body=Get-Content "$dir\engine.log" -Raw
    if(!(Get-Content "$dir\验证.txt" -Raw).Contains($sha) -or !$body.Contains('VISTA_FRAMES_OK')){throw "Wrong release $scene"}
    $pairs=[regex]::Matches($body,'(?m)^FINISH_PAIR (.+?)\.png world=([A-F0-9]{64})')
    if($pairs.Count -ne $views[$scene]){throw "Unexpected set of finish proofs $scene $($pairs.Count)"}
    foreach($pair in $pairs){
        $key=$pair.Groups[1].Value
        $a=$b=$null
        try{
            $a=[System.Drawing.Bitmap]::new("$dir\$key.plain.png")
            $b=[System.Drawing.Bitmap]::new("$dir\$key.png")
            if($a.Width -ne 3840 -or $a.Height -ne 2160 -or $a.Size -ne $b.Size){throw "Resolution $key"}
            $changed=0
            $total=0
            for($y=8;$y -lt $b.Height;$y+=16){
                for($x=8;$x -lt $b.Width;$x+=16){
                    $u=$a.GetPixel($x,$y)
                    $v=$b.GetPixel($x,$y)
                    $total++
                    if([math]::Abs([int]$u.R-$v.R)+[math]::Abs([int]$u.G-$v.G)+[math]::Abs([int]$u.B-$v.B) -ge 12){$changed++}
                }
            }
            if($changed -lt 20){throw "No visible change $scene/$key $changed"}
            [pscustomobject]@{scene=$scene;label=$key;changed=$changed;sampled=$total;world=$pair.Groups[2].Value}
        } finally {
            if($a){$a.Dispose()}
            if($b){$b.Dispose()}
        }
    }
}
if($Scenes.Count -eq $views.Count){
    $results|Export-Csv -LiteralPath "$folder\材质采样.csv" -NoTypeInformation -Encoding utf8BOM
}
$results|Format-Table scene,label,changed,sampled
Write-Host "FINISH_VERIFIED $($results.Count) $sha"
