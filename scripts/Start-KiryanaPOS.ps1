$ErrorActionPreference = 'Stop'
$packageRoot = $PSScriptRoot
$apiDirectory = Join-Path $packageRoot 'Api'
$apiExecutable = Join-Path $apiDirectory 'KiryanaPOS.Api.exe'
$desktopExecutable = Join-Path $packageRoot 'Desktop\KiryanaPOS.Desktop.exe'
$healthUrl = 'http://127.0.0.1:5187/api/health/ready'

if (-not (Test-Path -LiteralPath $desktopExecutable)) {
    throw "The desktop application was not found: $desktopExecutable"
}

$apiReady = $false
try {
    $null = Invoke-RestMethod -Uri $healthUrl -TimeoutSec 2
    $apiReady = $true
} catch {
    $apiReady = $false
}

if (-not $apiReady) {
    if (-not (Test-Path -LiteralPath $apiExecutable)) {
        throw "The API application was not found: $apiExecutable"
    }

    Start-Process -FilePath $apiExecutable -WorkingDirectory $apiDirectory -WindowStyle Hidden | Out-Null
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 500
        try {
            $null = Invoke-RestMethod -Uri $healthUrl -TimeoutSec 2
            $apiReady = $true
        } catch {
            $apiReady = $false
        }
    } while (-not $apiReady -and [DateTime]::UtcNow -lt $deadline)
}

if (-not $apiReady) {
    throw 'The local API did not become ready. Check the Api\logs folder and try again.'
}

Start-Process -FilePath $desktopExecutable -WorkingDirectory (Join-Path $packageRoot 'Desktop') | Out-Null
