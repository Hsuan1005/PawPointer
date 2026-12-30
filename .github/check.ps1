# 每隻動物和共用的部分同時檢查；有一項沒過就不發布
$bin = Resolve-Path PawPointer/bin/Release/net48
$parts = 'wolf', 'dog', 'shiba', 'gray', 'main'
$all = foreach ($p in $parts) { Start-Process "$bin/PawPointer.exe" "--check $env:RUNNER_TEMP\$p.png $p" -PassThru }
$null = $all | ForEach-Object { $_.Handle } # 先取得，結束後才讀得到結束代碼
$bad = 0
for ($i = 0; $i -lt $parts.Count; $i++) {
  $p = $parts[$i]
  if (-not $all[$i].WaitForExit(900000)) { $all[$i].Kill(); Write-Host "::error::$p 超過 15 分鐘"; $bad++; continue }
  $f = "$env:RUNNER_TEMP\$p.png.txt"; $code = $all[$i].ExitCode; Write-Host "=== $p ($code)"
  if (Test-Path $f) { $t = Get-Content $f -Encoding utf8; $t | Write-Host; $t | Where-Object { $_ -like 'FAIL*' -or $_ -like 'INFO*' } | ForEach-Object { if ($_ -like 'FAIL*') { Write-Host "::error::$_" } else { Write-Host "::notice::$_" } } }
  else { Write-Host "::error::$p 沒有產生報告"
    Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = '.NET Runtime' } -MaxEvents 1 -ErrorAction SilentlyContinue | ForEach-Object { Write-Host ('::error::' + ($_.Message -replace "`r?`n", ' | ')) } }
  if ($code) { $bad++ }
}
exit $bad
