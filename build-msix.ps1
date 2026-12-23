[CmdletBinding()]
param(
    [string]$PublisherCN = "CN=cdprf",
    [string]$Version = "1.0.0.0"
)

$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot
$env:MSBuildEnableWorkloadResolver = "false"

$makeappx = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName

if (-not $makeappx) {
    throw "makeappx.exe not found. Install Windows 10/11 SDK to build .msix packages."
}

$staging = Join-Path $Root "msix\staging"
$outDir  = Join-Path $Root "msix\output"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Path $staging -Force | Out-Null
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

dotnet publish (Join-Path $Root "PackageDockBar.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false `
    -o $staging

Copy-Item (Join-Path $Root "msix\Assets") (Join-Path $staging "Assets") -Recurse -Force
$manifestContent = Get-Content (Join-Path $Root "msix\AppxManifest.xml") -Raw
$manifestContent = $manifestContent.Replace('Publisher="CN=cdprf"', "Publisher=`"$PublisherCN`"")
$manifestContent = $manifestContent.Replace('Version="1.0.0.0"', "Version=`"$Version`"")
$manifestContent | Set-Content (Join-Path $staging "AppxManifest.xml") -Encoding UTF8

$msixOut = Join-Path $outDir "PackageDockBar-$Version-x64.msix"
& $makeappx pack /d $staging /p $msixOut /o
if ($LASTEXITCODE -ne 0) { throw "makeappx failed with exit code $LASTEXITCODE" }

Write-Host "MSIX created: $msixOut" -ForegroundColor Green
