param([string]$ResultsFile = "")

Write-Host "=== EXPERIMENT ANALYSIS ===" -ForegroundColor Cyan

if ([string]::IsNullOrEmpty($ResultsFile)) {
    $resultsFiles = Get-ChildItem -Path "results" -Filter "*.csv" -File | Sort-Object LastWriteTime -Descending
    if ($resultsFiles.Count -eq 0) {
        Write-Host "No results files found in results/ folder" -ForegroundColor Red
        Write-Host "Run experiment first: .\scripts\run_experiment.ps1" -ForegroundColor Yellow
        exit 1
    }
    $ResultsFile = $resultsFiles[0].FullName
    Write-Host "Using: $($resultsFiles[0].Name)" -ForegroundColor Yellow
}

if (-not (Test-Path $ResultsFile)) {
    Write-Host "File not found: $ResultsFile" -ForegroundColor Red
    exit 1
}

$csv = Import-Csv $ResultsFile

Write-Host "`nMETRICS:" -ForegroundColor Cyan
Write-Host "----------------------------------------" -ForegroundColor Gray

$totalEpisodes = $csv.Count
$avgSuccess = ($csv.SuccessRate | ForEach-Object { [float]$_ } | Measure-Object -Average).Average * 100
$avgReward = ($csv.TotalReward | ForEach-Object { [float]$_ } | Measure-Object -Average).Average
$minReward = ($csv.TotalReward | ForEach-Object { [float]$_ } | Measure-Object -Minimum).Minimum
$maxReward = ($csv.TotalReward | ForEach-Object { [float]$_ } | Measure-Object -Maximum).Maximum

Write-Host "Episodes:    $totalEpisodes" -ForegroundColor White
Write-Host "Success:     $($avgSuccess.ToString('F1'))%" -ForegroundColor $(if ($avgSuccess -gt 40) { "Green" } elseif ($avgSuccess -gt 25) { "Yellow" } else { "Red" })
Write-Host "Avg Reward:  $($avgReward.ToString('F2'))" -ForegroundColor $(if ($avgReward -gt 0) { "Green" } else { "Red" })
Write-Host "Range:       $($minReward.ToString('F2')) to $($maxReward.ToString('F2'))" -ForegroundColor White

Write-Host "`nLEARNING TREND:" -ForegroundColor Cyan
Write-Host "----------------------------------------" -ForegroundColor Gray

$chunkSize = [Math]::Min(30, [Math]::Floor($totalEpisodes / 3))
$first = $csv | Select-Object -First $chunkSize
$last = $csv | Select-Object -Last $chunkSize

$firstSuccess = ($first.SuccessRate | ForEach-Object { [float]$_ } | Measure-Object -Average).Average * 100
$lastSuccess = ($last.SuccessRate | ForEach-Object { [float]$_ } | Measure-Object -Average).Average * 100
$improvement = $lastSuccess - $firstSuccess

Write-Host "First $chunkSize: $($firstSuccess.ToString('F1'))%" -ForegroundColor Gray
Write-Host "Last $chunkSize:  $($lastSuccess.ToString('F1'))%" -ForegroundColor Gray
Write-Host "Improvement: $(if ($improvement -ge 0) { '+' })$($improvement.ToString('F1'))%" -ForegroundColor $(if ($improvement -ge 0) { "Green" } else { "Red" })

Write-Host "`nVALIDATION:" -ForegroundColor Cyan
Write-Host "----------------------------------------" -ForegroundColor Gray

$timeouts = ($csv | Where-Object { [float]$_.EpisodeTime -ge 299 }).Count
$timeoutRate = $timeouts / $totalEpisodes * 100

$checks = @(
    @{ Name = "Positive Rewards"; Pass = $avgReward -gt 0 }
    @{ Name = "Success > 30%"; Pass = $avgSuccess -gt 30 }
    @{ Name = "Learning Stable"; Pass = $improvement -ge -5 }
    @{ Name = "Timeouts < 70%"; Pass = $timeoutRate -lt 70 }
    @{ Name = "Max Reward > 500"; Pass = $maxReward -gt 500 }
)

foreach ($check in $checks) {
    $symbol = if ($check.Pass) { "[PASS]" } else { "[FAIL]" }
    $color = if ($check.Pass) { "Green" } else { "Red" }
    Write-Host "$symbol $($check.Name)" -ForegroundColor $color
}

$passedCount = ($checks | Where-Object { $_.Pass }).Count
Write-Host "`nStatus: $passedCount/5 checks passed" -ForegroundColor $(if ($passedCount -ge 4) { "Green" } elseif ($passedCount -ge 3) { "Yellow" } else { "Red" })

Write-Host "`nResults: $ResultsFile" -ForegroundColor Gray
