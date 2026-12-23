[CmdletBinding()]
param(
    [string]$Version = "1.2.0"
)

$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot
$env:MSBuildEnableWorkloadResolver = "false"

Write-Host "=== 1. Publishing Framework-Dependent Single-File EXE ===" -ForegroundColor Cyan
dotnet publish (Join-Path $Root "PackageDockBar.csproj") `
    -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false `
    -o (Join-Path $Root "dist")

Write-Host "=== 2. Publishing Self-Contained Zero-Dependency Portable EXE ===" -ForegroundColor Cyan
dotnet publish (Join-Path $Root "PackageDockBar.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false `
    -o (Join-Path $Root "dist-standalone")

$iscc = Get-ChildItem "C:\Program Files (x86)\Inno Setup*\ISCC.exe", "C:\Program Files\Inno Setup*\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup*\ISCC.exe" -ErrorAction SilentlyContinue |
    Select-Object -First 1 -ExpandProperty FullName

if ($iscc) {
    Write-Host "=== 3. Compiling Inno Setup Installer ===" -ForegroundColor Cyan
    & $iscc "/DMyAppVersion=$Version" (Join-Path $Root "installer\setup.iss")
    if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit code $LASTEXITCODE" }
}
else {
    Write-Warning "Inno Setup (ISCC.exe) not found. Skipping installer build."
}

Write-Host "Done." -ForegroundColor Green
