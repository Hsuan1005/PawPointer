#requires -Version 7
<#
在這台電腦上發布：建置 → 全部檢查 → 用舊版試更新 → 上傳 → 從網站核對。任何一項沒過就停止，不會上傳。
  ./publish.ps1 測試版          更新 dev，只有開發者自己的測試版會收到
  ./publish.ps1 正式版          發布 v<版本>，所有開著自動更新的電腦都會換上
  ./publish.ps1 測試版 -試跑    只做到上傳之前

檢查用的那份 PawPointer 放在暫存資料夾，和平常使用的互不相認(見 Globals.cs 的 Names)
#>
param([Parameter(Mandatory)][ValidateSet('測試版', '正式版')][string]$種類, [switch]$試跑)
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
$repo = 'Hsuan1005/PawPointer'; $site = "https://github.com/$repo/releases/"
$root = $PSScriptRoot; $proj = "$root/PawPointer"; $formal = $種類 -eq '正式版'
$build = [DateTime]::UtcNow.ToString('yyyyMMddHHmm') # 越大越新；沒填的版本不會自動更新
$tmp = Join-Path ([IO.Path]::GetTempPath()) "PawPointer.Publish\$build-$PID"; $kind = "-p:Formal=$("$formal".ToLower())" # 正式版和測試版是不同的程式(見 Globals.cs 的 Edition)
$version = ([xml](Get-Content "$proj/PawPointer.csproj")).SelectSingleNode('//Version').InnerText; $tag = "v$version"

function Say($t) { Write-Host "`n== $t" -ForegroundColor Cyan }
function Hash($f) { (Get-FileHash $f -Algorithm SHA256).Hash.ToLower() }
function Repo { $o = & git -C $root @args; if ($LASTEXITCODE) { throw "git $($args -join ' ') 失敗" }; $o }

# ---- GitHub ----
function Login {
  $env:GCM_INTERACTIVE = 'never'; $env:GIT_TERMINAL_PROMPT = '0' # 沒登入就直接說，不要跳出視窗等人
  $t = ("protocol=https`nhost=github.com`n`n" | & git credential fill 2>$null | Where-Object { $_ -like 'password=*' }) -replace '^password='
  if (-not $t) { throw '這台電腦還沒登入 GitHub。請在終端機執行 git credential-manager github login，登入後再試一次。' }
  $script:head = @{ Authorization = "Bearer $t"; Accept = 'application/vnd.github+json'; 'User-Agent' = 'PawPointer' }
  if (-not (Api GET '').permissions.push) { throw "目前登入的 GitHub 帳號不能上傳到 $repo。請用專案擁有者的帳號登入。" }
}
function Api($method, $path, $body) {
  $a = @{ Method = $method; Uri = "https://api.github.com/repos/$repo$path"; Headers = $head }
  if ($body) { $a.Body = [Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json)); $a.ContentType = 'application/json; charset=utf-8' }
  Invoke-RestMethod @a
}
function Find-Release($t) { try { Api GET "/releases/tags/$t" } catch { if ($_.Exception.Response.StatusCode -eq 404) { $null } else { throw } } }
function Assets($rel) { @(Api GET "/releases/$($rel.id)/assets?per_page=100" | ForEach-Object { $_ }) }
function Send($rel, $file, $name) {
  Write-Host ('上傳 {0} ({1:0.0} MB)' -f $name, ((Get-Item $file).Length / 1MB))
  $a = Invoke-RestMethod -Method POST -Uri "https://uploads.github.com/repos/$repo/releases/$($rel.id)/assets?name=$name" -Headers $head -InFile $file -ContentType 'application/octet-stream'
  if ($a.digest -ne "sha256:$(Hash $file)") { Api DELETE "/releases/assets/$($a.id)" | Out-Null; throw "$name 上傳後的內容不對" }
  $a
}
# 先用暫時的名稱全部傳好，再一起換上。中途失敗時，網站上還是原本的檔案
function Replace($rel, $files) {
  Assets $rel | Where-Object { $_.name -like '*.new' } | ForEach-Object { Api DELETE "/releases/assets/$($_.id)" | Out-Null }
  $sent = foreach ($f in $files) { Send $rel $f "$(Split-Path $f -Leaf).new" }
  $old = Assets $rel
  foreach ($s in $sent) {
    $name = $s.name -replace '\.new$'
    $old | Where-Object { $_.name -eq $name } | ForEach-Object { Api DELETE "/releases/assets/$($_.id)" | Out-Null }
    Api PATCH "/releases/assets/$($s.id)" @{ name = $name } | Out-Null
  }
}

# ---- 檢查 ----
function Run-Checks($bin) {
  $all = foreach ($p in 'main', 'story', 'wolf', 'dog', 'shiba', 'gray') { $o = "$tmp\$p.png"; $x = Start-Process "$bin\PawPointer.exe" "--check `"$o`" $p" -PassThru; $null = $x.Handle; [pscustomobject]@{ Part = $p; Run = $x; Report = "$o.txt" } }
  $bad = @(); $pass = 0; $mouse = $false; $right = $false
  foreach ($c in $all) {
    if (-not $c.Run.WaitForExit(600000)) { $c.Run.Kill(); $bad += "$($c.Part) 超過 10 分鐘"; continue }
    if (-not (Test-Path $c.Report)) { $bad += "$($c.Part) 沒有產生報告"; continue }
    $t = @(Get-Content $c.Report -Encoding utf8); $pass += @($t -like 'PASS*').Count; $fail = @($t -like 'FAIL*'); $bad += $fail
    if ($c.Run.ExitCode -and -not $fail) { $bad += "$($c.Part) 結束代碼 $($c.Run.ExitCode)" }
    $mouse = $mouse -or @($t -like 'PASS 收得到真實滑鼠事件*').Count; $right = $right -or $t -contains "INFO 版別：$種類"; $t -like 'INFO*' | Write-Host
  }
  if (-not $mouse -and -not ($bad -like '*真實滑鼠事件*')) { $bad += '沒有檢查到真實滑鼠事件' }
  if (-not $right) { $bad += "建置出來的不是$種類" }
  if ($bad) { throw "檢查沒過：`n  $($bad -join "`n  ")" }
  Write-Host "$pass 項全部通過，包含真實滑鼠事件"
}

# 只認得暫存資料夾裡的程式，不會碰到平常使用的
function Mine($exe) { @(Get-CimInstance Win32_Process -Filter "Name='PawPointer.exe'" | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($exe, 'OrdinalIgnoreCase') }) }
function Stop-Mine { Mine "$tmp\" | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue } }

# 在乾淨的資料夾放一份「舊版」，讓它下載動物、更新自己、重新啟動。$from 空白 = 真的從網站
function Try-Update($name, $from) {
  $dir = "$tmp\$name"; $exe = "$dir\PawPointer.exe"; $made = "$tmp\$name-build\"; New-Item -ItemType Directory -Force "$dir\animals" | Out-Null
  $more = @(if ($from) { "-p:Site=$from" }); $o = dotnet build $proj -c Release -p:Build=1 $kind "-p:OutDir=$made" @more 2>&1; if ($LASTEXITCODE) { $o | Write-Host; throw '舊版建置失敗' }
  Copy-Item "$made\PawPointer.exe", "$made\PawPointer.exe.config" $dir; if ((Hash $exe) -eq $want) { throw '舊版和新版相同，測不出來' }
  if (-not $from) { Copy-Item "$bin\animals\dog-*.sprites" "$dir\animals" } # 圖檔上傳時已核對過，不必再下載一次
  [IO.File]::WriteAllText("$dir\settings.json", "{`"Animal`":`"dog`",`"Size`":90,`"Marker`":0,`"Outline`":true,`"Free`":false,`"Update`":false}")
  function Pet { (Mine $exe | Where-Object { $_.CommandLine -match '--tray' }).ProcessId }
  function Update { $p = Start-Process $exe '--update now' -PassThru; $null = $p.Handle; if (-not $p.WaitForExit(180000)) { $p.Kill(); throw '更新太久' }; $p.ExitCode }
  try {
    Start-Process $exe '--tray --paused' # 暫停中：不出現、不換鼠標
    for ($i = 0; $i -lt 120 -and -not (Test-Path "$dir\animals\dog-*.sprites"); $i++) { Start-Sleep 1 }
    if (@(Get-ChildItem "$dir\animals").Count -ne 1 -or -not (Test-Path "$dir\animals\dog-*.sprites")) { throw '沒有正確下載選到的動物' }
    Start-Sleep 2; $before = Pet; if (@($before).Count -ne 1) { throw '舊版沒有在執行' }
    $code = Update; if ($code -ne 3) { throw "更新結束代碼 $code" }
    if ((Hash $exe) -ne $want) { throw '程式沒有換成新版' }
    for ($i = 0; $i -lt 20; $i++) { Start-Sleep 1; $after = Pet; if (@($after).Count -eq 1 -and $after -ne $before -and -not (Test-Path "$dir\PawPointer.old*.exe")) { break } }
    if (@($after).Count -ne 1 -or $after -eq $before) { throw "更新後沒有重新啟動 ($before > $after)" }
    if (Test-Path "$dir\PawPointer.old*.exe") { throw '舊程式沒有清掉' }
    if (-not $from) { $code = Update; if ($code -ne 0) { throw "已是最新版時結束代碼 $code" } }
  } finally { Mine "$dir\" | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue } }
  Write-Host '下載動物、更新、重新啟動都正常'
}

# 網站上的說明檔和程式要和這次做的完全相同。剛換上時可能還是舊的，多等一下
function Confirm-Site($at) {
  $text = [IO.File]::ReadAllText("$tmp\manifest.txt"); $got = "$tmp\got.exe"
  for ($i = 0; $i -lt 24; $i++) {
    try { $m = (Invoke-WebRequest "$site$at/manifest.txt" -UserAgent 'PawPointer').Content; if ($m -is [byte[]]) { $m = [Text.Encoding]::UTF8.GetString($m) }
      Invoke-WebRequest "$site$at/PawPointer.exe" -UserAgent 'PawPointer' -OutFile $got; if ($m -eq $text -and (Hash $got) -eq $want) { Write-Host "$at 核對正確"; return } } catch { }
    Start-Sleep 5
  }
  throw "$at 的檔案和這次做的不同"
}

$tag0 = $env:PAWPOINTER_TEST; $done = $false
try {
  Say "準備發布$種類 $version（$build）"
  Login; Repo fetch -q --tags origin; $sha = Repo rev-parse HEAD
  $dirty = Repo status --porcelain; if ($dirty) { if (-not $試跑) { throw "還有沒提交的修改：`n$($dirty -join "`n")" }; Write-Host '有沒提交的修改(試跑，繼續)' }
  $pushed = (Repo rev-parse origin/main) -eq $sha
  if ($formal) {
    if (-not $pushed -and -not $試跑) { throw '目前的程式碼還沒推到 GitHub 的 main，正式版的標籤會對不上' }
    if (Find-Release $tag) { throw "$tag 已經發布過，請先把 PawPointer.csproj 的 Version 加大" }
    if ((Api GET '/releases/latest').body.Replace("`r", '').Trim() -eq (Get-Content "$root/RELEASE.md" -Raw).Replace("`r", '').Trim()) { throw 'RELEASE.md 還是上一版的說明' }
  } elseif (-not $pushed) { Write-Host '提醒：目前的程式碼和 GitHub 的 main 不同' }

  Get-ChildItem (Split-Path $tmp) -ErrorAction SilentlyContinue | Where-Object { $_.CreationTime -lt (Get-Date).AddMinutes(-30) } | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue # 以前沒過時留下的報告

  Say '建置'
  New-Item -ItemType Directory -Force $tmp | Out-Null; $bin = "$tmp\app"
  dotnet build $proj -c Release "-p:Build=$build" $kind "-p:OutDir=$bin\" | Select-Object -Last 5 | Write-Host; if ($LASTEXITCODE) { throw '建置失敗' }
  $exe = "$tmp\PawPointer.exe"; Copy-Item "$bin\PawPointer.exe" $exe; $want = Hash $exe
  [IO.File]::WriteAllText("$tmp\manifest.txt", ((@("build $build", "exe $want") + (Get-Content "$proj/obj/animals.txt")) -join "`n") + "`n")

  Say '檢查(約一分半鐘)'
  $env:PAWPOINTER_TEST = "publish$PID"; Run-Checks $bin

  Say '用舊版實際更新一次(本機)'
  $web = "$tmp\web"; foreach ($d in 'download\dev', 'latest\download') { New-Item -ItemType Directory -Force "$web\$d" | Out-Null; Copy-Item $exe, "$tmp\manifest.txt" "$web\$d" }
  Copy-Item "$bin\animals" "$web\download\animals" -Recurse
  Try-Update 'try' ([Uri]"$web\").AbsoluteUri
  if ((Hash $exe) -ne $want -or (Hash "$bin\PawPointer.exe") -ne $want) { throw '檢查過的程式和要上傳的不同' }

  if ($試跑) { Say '試跑完成，沒有上傳任何東西'; $done = $true; return }

  Say '上傳'
  $animals = Find-Release 'animals'; if (-not $animals) { throw '找不到 animals 發布頁' }
  $page = if ($formal) { 'test' } else { 'dev' } # test：1.7.0 以前勾了「也收測試版」的電腦還在看這裡，所以放正式版，讓他們換回來
  $test = Find-Release $page; if (-not $test -and $formal) { throw '找不到 test 發布頁' }
  if (-not $test) { $test = Api POST '/releases' @{ tag_name = $page; target_commitish = (Repo rev-parse origin/main); name = '開發測試用'; body = '開發者自己測試用的版本，可能有問題。請下載最新的正式版。'; prerelease = $true } }
  $have = (Assets $animals).name; $new = @(Get-ChildItem "$bin\animals\*.sprites" | Where-Object { $have -notcontains $_.Name })
  foreach ($f in $new) { Send $animals $f.FullName $f.Name | Out-Null }; Write-Host "動物圖檔：新上傳 $($new.Count) 個，其餘已經在"
  if ($formal) {
    $zip = "$tmp\PawPointer-full.zip"; Compress-Archive -CompressionLevel NoCompression -DestinationPath $zip -Path $exe, "$bin\animals"
    $rel = Api POST '/releases' @{ tag_name = $tag; target_commitish = $sha; name = $tag; body = (Get-Content "$root/RELEASE.md" -Raw); draft = $true } # 檔案都傳好才公開
    try { foreach ($f in $exe, "$tmp\manifest.txt", $zip) { Send $rel $f (Split-Path $f -Leaf) | Out-Null }; Api PATCH "/releases/$($rel.id)" @{ draft = $false; make_latest = 'true' } | Out-Null }
    catch { Api DELETE "/releases/$($rel.id)" | Out-Null; throw }
  }
  Replace $test @($exe, "$tmp\manifest.txt")

  Say '從網站核對'
  Confirm-Site "download/$page"; if ($formal) { Confirm-Site 'latest/download' }
  Try-Update 'real' ''
  Say "$種類 $version（$build）發布完成：$site$(if ($formal) { "tag/$tag" } else { 'tag/dev' })"; $done = $true
}
catch { Write-Host "`n停止：$($_.Exception.Message)" -ForegroundColor Red; Write-Host "報告和截圖：$tmp"; exit 1 }
finally {
  $env:PAWPOINTER_TEST = $tag0; Stop-Mine; $head = $null
  if ($done) { Start-Sleep 1; Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue }
}
