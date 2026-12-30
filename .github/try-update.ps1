# 在乾淨的資料夾放一份「舊版」，讓它從網站下載動物、更新自己、重新啟動
$ErrorActionPreference = 'Stop'
$fresh = "$env:RUNNER_TEMP/out/PawPointer.exe"; $want = (Get-FileHash $fresh).Hash
dotnet build PawPointer -c Release -p:Build=1 | Select-Object -Last 3
if ($LASTEXITCODE) { exit 1 }
$dir = "$env:RUNNER_TEMP/try"; New-Item -ItemType Directory -Force $dir | Out-Null
Copy-Item PawPointer/bin/Release/net48/PawPointer.exe $dir; $exe = "$dir/PawPointer.exe"
if ((Get-FileHash $exe).Hash -eq $want) { throw '舊版和新版相同，測不出來' }
[IO.File]::WriteAllText("$dir/settings.json", '{"Animal":"dog","Size":90,"Marker":0,"Outline":true,"Free":false,"Update":false,"Test":true}')
function Pets { @(Get-CimInstance Win32_Process -Filter "Name='PawPointer.exe'" | Where-Object { $_.CommandLine -match '--tray' }) }

Start-Process $exe '--tray'
for ($i = 0; $i -lt 120 -and -not (Test-Path "$dir/animals/dog-*.sprites"); $i++) { Start-Sleep 1 }
if (-not (Test-Path "$dir/animals/dog-*.sprites")) { throw '沒有自動下載選到的動物' }
if (@(Get-ChildItem "$dir/animals").Count -ne 1) { throw '下載了沒選到的動物' }
Start-Sleep 3; $before = (Pets).ProcessId; if (-not $before) { throw '舊版沒有在執行' }
$mb = (Get-Process -Id $before).WorkingSet64 / 1MB; Write-Host ('::notice::常駐記憶體 {0:0.0} MB' -f $mb)

$p = Start-Process $exe '--update now' -PassThru; $null = $p.Handle
if (-not $p.WaitForExit(120000)) { throw '更新太久' }
if ($p.ExitCode -ne 3) { throw "更新結束代碼 $($p.ExitCode)" }
Start-Sleep 4; $after = (Pets).ProcessId
if ((Get-FileHash $exe).Hash -ne $want) { throw '程式沒有換成新版' }
if (-not $after -or $after -eq $before) { throw "更新後沒有重新啟動 ($before > $after)" }
if (Test-Path "$dir/PawPointer.old.exe") { throw '舊程式沒有清掉' }
$p = Start-Process $exe '--update now' -PassThru; $null = $p.Handle; $p.WaitForExit(60000) | Out-Null
if ($p.ExitCode -ne 0) { throw "已是最新版時結束代碼 $($p.ExitCode)" }
Get-Process PawPointer | Stop-Process -Force
Write-Host '::notice::舊版自動下載動物、更新、重新啟動都正常'
