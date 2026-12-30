param(
    [string]$OutputDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts\windows-x64')
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$outputRoot = [System.IO.Path]::GetFullPath($OutputDirectory)

if (-not (Test-Path -LiteralPath (Join-Path $repoRoot 'KiryanaPOS.sln'))) {
    throw "The repository root was not found: $repoRoot"
}

$apiOutput = Join-Path $outputRoot 'Api'
$desktopOutput = Join-Path $outputRoot 'Desktop'
New-Item -ItemType Directory -Path $apiOutput -Force | Out-Null
New-Item -ItemType Directory -Path $desktopOutput -Force | Out-Null

dotnet publish (Join-Path $repoRoot 'src\KiryanaPOS.Api\KiryanaPOS.Api.csproj') `
    -c Release --no-restore -m:1 -p:PublishSingleFile=false -o $apiOutput
if ($LASTEXITCODE -ne 0) { throw 'API publish failed.' }

dotnet publish (Join-Path $repoRoot 'src\KiryanaPOS.Desktop\KiryanaPOS.Desktop.csproj') `
    -c Release --no-restore -m:1 -p:PublishSingleFile=false -o $desktopOutput
if ($LASTEXITCODE -ne 0) { throw 'Desktop publish failed.' }

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Start-KiryanaPOS.ps1') -Destination $outputRoot -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install-KiryanaPOS.ps1') -Destination $outputRoot -Force
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\DEPLOYMENT.md') -Destination (Join-Path $outputRoot 'DEPLOYMENT.md') -Force
Write-Host "Published portable Windows build to $outputRoot"
