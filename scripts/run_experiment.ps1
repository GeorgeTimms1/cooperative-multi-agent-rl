param(
    [string]$RunId = "experiment_$(Get-Date -Format yyyyMMdd_HHmmss)",
    [int]$Port = 5004,
    [switch]$NoGraphics,
    [switch]$Resume,
    [string]$Config = "config/drone.yaml"
)

Write-Host "=== MULTI-AGENT RL EXPERIMENT ===" -ForegroundColor Cyan
Write-Host "Run ID: $RunId" -ForegroundColor Yellow
Write-Host "Config: $Config" -ForegroundColor Yellow
Write-Host "Factorial Design: Algorithm × Communication × Environment" -ForegroundColor Green

$venvActivate = Join-Path $PSScriptRoot "..\venv310\Scripts\Activate.ps1"
if (-not (Test-Path $venvActivate)) {
    Write-Error "Python venv not found. Create with: py -3.10 -m venv venv310"
    exit 1
}

& $venvActivate

$resultsDir = Join-Path $PSScriptRoot "..\results\$RunId"
if (-not (Test-Path $resultsDir)) {
    New-Item -ItemType Directory -Path $resultsDir -Force | Out-Null
}

$argsList = @($Config, "--run-id=$RunId", "--base-port", $Port, "--force")
if ($NoGraphics.IsPresent) { $argsList += "--no-graphics" }
if ($Resume.IsPresent) { 
    $argsList += "--resume"
    $argsList = $argsList | Where-Object { $_ -ne "--force" }
}

Write-Host "`nStarting ML-Agents training..." -ForegroundColor Cyan
Write-Host "Command: mlagents-learn $($argsList -join ' ')" -ForegroundColor Gray
Write-Host "Results will be saved to: $resultsDir" -ForegroundColor Cyan

try {
    mlagents-learn @argsList
    Write-Host "`n=== EXPERIMENT COMPLETE ===" -ForegroundColor Green
    Write-Host "Results saved to: $resultsDir" -ForegroundColor Yellow
}
catch {
    Write-Error "Training failed: $_"
    exit 1
}
