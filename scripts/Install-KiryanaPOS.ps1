$ErrorActionPreference = 'Stop'
$sourceRoot = $PSScriptRoot
$installRoot = Join-Path $env:LOCALAPPDATA 'Programs\KiryanaPOS'
$startScript = Join-Path $installRoot 'Start-KiryanaPOS.ps1'

$apiPresent = Test-Path -LiteralPath (Join-Path $sourceRoot 'Api\KiryanaPOS.Api.exe')
$desktopPresent = Test-Path -LiteralPath (Join-Path $sourceRoot 'Desktop\KiryanaPOS.Desktop.exe')
if (-not $apiPresent -or -not $desktopPresent) {
    throw 'Run this installer from a completed Windows publish package.'
}

New-Item -ItemType Directory -Path $installRoot -Force | Out-Null
Copy-Item -Path (Join-Path $sourceRoot '*') -Destination $installRoot -Recurse -Force

$shell = New-Object -ComObject WScript.Shell
$shortcutDirectory = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$shortcutPath = Join-Path $shortcutDirectory 'KiryanaPOS.lnk'
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$shortcut.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$startScript`""
$shortcut.WorkingDirectory = $installRoot
$shortcut.Description = 'Start KiryanaPOS and its local API'
$shortcut.Save()

Write-Host "KiryanaPOS installed for the current Windows user at $installRoot"
Write-Host 'Launch it from the Start menu. Existing database files are kept during updates.'
