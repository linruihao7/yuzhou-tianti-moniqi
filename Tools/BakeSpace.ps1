#requires -Version 7
param([string]$Staging,[switch]$Publish)
. "$PSScriptRoot\Env.ps1"
if(!$Staging){
    $Staging=Join-Path $Local ('bake-'+[guid]::NewGuid().ToString('N').Substring(0,9))
    New-Item -ItemType Directory -Path $Staging|Out-Null
}
Write-Host "BAKE_OUT $Staging"
$project=Join-Path $Root 'Art\Space\SurfaceBake'
Invoke-CosmosDotnet build $project -c Release --verbosity quiet
Invoke-CosmosDotnet "$project\bin\Release\net8.0\SurfaceBake.dll" $Client $Staging
if($Publish){
    foreach($file in 'cavity.sbf','plating.sbf'){
        Copy-Item -LiteralPath "$Staging\$file" -Destination $Client -Force
    }
}
