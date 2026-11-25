param(
    [string]$InstallDir = (Join-Path $env:LocalAppData 'MobileStreamDeck\app'),
    [string]$TaskName = 'MobileStreamDeckAgent'
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot 'src\MobileStreamDeck.Agent\MobileStreamDeck.Agent.csproj'
$localDotnet = Join-Path $env:LocalAppData 'Microsoft\dotnet\dotnet.exe'
$dotnet = if (Test-Path $localDotnet) { $localDotnet } else { 'dotnet' }

Write-Host "Stopping running MobileStreamDeck.Agent..."
$running = Get-Process -Name 'MobileStreamDeck.Agent' -ErrorAction SilentlyContinue
if ($running) {
    $running | Stop-Process -Force
    $running | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
}

if (-not (Test-Path $InstallDir)) {
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
}

Write-Host "Re-publishing MobileStreamDeck.Agent (Release, WinExe) to $InstallDir..."
& $dotnet publish $projectPath -c Release -p:PublishNoConsole=true -o $InstallDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$exePath = Join-Path $InstallDir 'MobileStreamDeck.Agent.exe'
$task = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
if ($task) {
    Write-Host "Starting scheduled task '$TaskName'..."
    Start-ScheduledTask -TaskName $TaskName
} else {
    Write-Host "Starting $exePath in background..."
    Start-Process -FilePath $exePath -WorkingDirectory $InstallDir
}

$healthy = $false
for ($i = 0; $i -lt 10; $i++) {
    Start-Sleep -Milliseconds 500
    try {
        $resp = Invoke-WebRequest -Uri 'http://127.0.0.1:5284/health' -UseBasicParsing -TimeoutSec 2
        if ($resp.StatusCode -eq 200) {
            $healthy = $true
            break
        }
    } catch {
        # Wait for Kestrel to finish binding
    }
}

$logsDir = Join-Path $env:LocalAppData 'MobileStreamDeck\logs'
if ($healthy) {
    Write-Host "MobileStreamDeck.Agent updated and running on http://0.0.0.0:5284" -ForegroundColor Green
} else {
    Write-Warning "Agent restarted, but http://localhost:5284/health did not respond within 5s. Check logs in $logsDir"
}
