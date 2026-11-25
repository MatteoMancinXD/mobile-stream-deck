param(
    [string]$InstallDir = (Join-Path $env:LocalAppData 'MobileStreamDeck\app'),
    [string]$TaskName = 'MobileStreamDeckAgent'
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot 'src\MobileStreamDeck.Agent\MobileStreamDeck.Agent.csproj'
$localDotnet = Join-Path $env:LocalAppData 'Microsoft\dotnet\dotnet.exe'
$dotnet = if (Test-Path $localDotnet) { $localDotnet } else { 'dotnet' }

Write-Host "Stopping any running MobileStreamDeck.Agent process..."
$running = Get-Process -Name 'MobileStreamDeck.Agent' -ErrorAction SilentlyContinue
if ($running) {
    $running | Stop-Process -Force
    $running | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
}

if (-not (Test-Path $InstallDir)) {
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
}

Write-Host "Publishing MobileStreamDeck.Agent (Release, WinExe) to $InstallDir..."
& $dotnet publish $projectPath -c Release -p:PublishNoConsole=true -o $InstallDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$exePath = Join-Path $InstallDir 'MobileStreamDeck.Agent.exe'
if (-not (Test-Path $exePath)) {
    throw "Published executable not found at $exePath"
}

$currentUser = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
Write-Host "Registering Windows Task Scheduler task '$TaskName' for user '$currentUser' (AtLogOn, interactive user session)..."

$action = New-ScheduledTaskAction -Execute $exePath -WorkingDirectory $InstallDir
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $currentUser
$principal = New-ScheduledTaskPrincipal -UserId $currentUser -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet `
    -AllowStartIfOnBatteries `
    -DontStopIfGoingOnBatteries `
    -ExecutionTimeLimit ([TimeSpan]::Zero) `
    -RestartCount 3 `
    -RestartInterval (New-TimeSpan -Minutes 1) `
    -MultipleInstances IgnoreNew

Register-ScheduledTask `
    -TaskName $TaskName `
    -Action $action `
    -Trigger $trigger `
    -Principal $principal `
    -Settings $settings `
    -Description 'Mobile Stream Deck PC Agent (interactive user session, no console window)' `
    -Force | Out-Null

Write-Host "Starting MobileStreamDeck.Agent in background..."
Start-Process -FilePath $exePath -WorkingDirectory $InstallDir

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
    Write-Host "MobileStreamDeck.Agent is running in background on http://0.0.0.0:5284" -ForegroundColor Green
} else {
    Write-Warning "Agent started, but http://localhost:5284/health did not respond within 5s. Check logs in $logsDir"
}

Write-Host "Task Scheduler task : $TaskName"
Write-Host "Install directory   : $InstallDir"
Write-Host "Logs directory      : $logsDir"
