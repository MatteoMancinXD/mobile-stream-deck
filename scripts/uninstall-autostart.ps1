param(
    [string]$InstallDir = (Join-Path $env:LocalAppData 'MobileStreamDeck\app'),
    [string]$TaskName = 'MobileStreamDeckAgent',
    [switch]$RemoveFiles
)

$ErrorActionPreference = 'Stop'

Write-Host "Stopping any running MobileStreamDeck.Agent process..."
$running = Get-Process -Name 'MobileStreamDeck.Agent' -ErrorAction SilentlyContinue
if ($running) {
    $running | Stop-Process -Force
    $running | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
}

$task = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
if ($task) {
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
    Write-Host "Removed scheduled task '$TaskName'." -ForegroundColor Green
} else {
    Write-Host "Scheduled task '$TaskName' was not registered."
}

if ($RemoveFiles -and (Test-Path $InstallDir)) {
    Remove-Item -Path $InstallDir -Recurse -Force
    Write-Host "Removed published binaries at $InstallDir (configuration and logs preserved)."
}
