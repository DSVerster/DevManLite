<#
.SYNOPSIS
    Builds a release of Device Manager Lite and packages it as a zip + SHA-256 checksum.

.EXAMPLE
    .\publish.ps1 -Version 1.0.0
    Framework-dependent single .exe (small; users need the .NET 10 Desktop Runtime).

.EXAMPLE
    .\publish.ps1 -Version 1.0.0 -SelfContained
    Self-contained single .exe (large; runs on a PC with no .NET installed).

Output goes to .\artifacts\ (git-ignored).
#>
[CmdletBinding()]
param(
    [string]$Version = "1.0.0",
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'

$root    = $PSScriptRoot
$project = Join-Path $root 'DeviceManagerLite\DeviceManagerLite.csproj'
$mode    = if ($SelfContained) { 'self-contained' } else { 'framework-dependent' }
$name    = "DeviceManagerLite-v$Version-win-x64-$mode"
$outDir  = Join-Path $root "artifacts\$name"
$zipPath = Join-Path $root "artifacts\$name.zip"

if (Test-Path $outDir)  { Remove-Item $outDir  -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

$publishArgs = @(
    'publish', $project,
    '-c', 'Release',
    '-r', 'win-x64',
    "-p:Version=$Version",
    '-p:PublishSingleFile=true',
    '-p:DebugType=None',
    '-o', $outDir
)

if ($SelfContained) {
    $publishArgs += @('--self-contained', 'true',
                      '-p:IncludeNativeLibrariesForSelfExtract=true',
                      '-p:PublishReadyToRun=true')
} else {
    $publishArgs += @('--self-contained', 'false')
}

Write-Host "Publishing $name ..." -ForegroundColor Cyan
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit code $LASTEXITCODE)." }

Get-ChildItem $outDir -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force

Compress-Archive -Path (Join-Path $outDir '*') -DestinationPath $zipPath
$hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLower()
"$hash  $name.zip" | Set-Content -Path "$zipPath.sha256" -Encoding ascii

Write-Host ""
Write-Host "Done." -ForegroundColor Green
Write-Host "  Zip     : $zipPath"
Write-Host "  SHA-256 : $hash"
Write-Host ""
Write-Host "Next: upload the .zip and .sha256 to a GitHub Release (see README > Releasing)."
