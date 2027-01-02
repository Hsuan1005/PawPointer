# 爪爪鼠標 PawPointer

用繁體中文回答。專案介紹、資料夾和製作動物的步驟都在 `README.md`。

## 做法

修改、建置、檢查和發布都在使用者的這台 Windows 電腦上做，不用 GitHub 的自動建置。

**使用者沒說「上傳」或「發布正式版」之前，不要 push，也不要發布。** 已同意過一次，不代表下一次也同意。

| 使用者說 | 要做的事 |
|---|---|
| 要改什麼 | 修改 → `cd PawPointer && dotnet build -c Release` → 跑檢查 → 放進 `PawPointer/dist/` 讓使用者直接測試 |
| 「上傳」 | `git fetch` 確認沒有落後 → 提交 → `pwsh ./publish.ps1 測試版` → 成功後 `git push origin main` |
| 「發布正式版」 | 加大 `PawPointer.csproj` 的 `Version` → 把 `RELEASE.md` 改成這一版的說明 → 提交 → `pwsh ./publish.ps1 正式版 -試跑` → 通過後 push → `pwsh ./publish.ps1 正式版` |

- 測試版只給使用者自己修改和測試，正式版收不到；正式版會送到**所有**開著自動更新的電腦。
- 只給測試版的功能(例如 Storybook)用 `Edition.Formal` 擋住，要不要放進正式版由使用者決定。
- `publish.ps1` 約需 3 分鐘，在背景執行。任何一項沒過就會停止，這時不要改用別的方法硬傳，先告訴使用者原因。
- 開始前先看 `git status`。有不是自己改的內容時先告訴使用者，不要蓋掉。
- 專案要不要改成私人、要不要改名，由使用者決定，不要主動去改。

## 檢查

六個部分同時跑，約一分半鐘；報告是 `<報告>.png.txt`，`FAIL` 開頭的就是沒過：

```powershell
$env:PAWPOINTER_TEST = 'check'
foreach ($p in 'main','story','wolf','dog','shiba','gray') { Start-Process PawPointer/bin/Release/net48/PawPointer.exe "--check <暫存資料夾>\$p.png $p" }
```

設定 `PAWPOINTER_TEST` 後，檢查用的那份會換一組視窗名稱，不碰系統鼠標，和平常使用的互不相認(見 `Globals.cs` 的 `Names`)。改到畫面時，也要打開截圖親眼看過。

## 不要動到使用者平常用的那份

- 不要結束使用者正在執行的 PawPointer，不要改它的 `settings.json`，也不要動開機自動啟動的登記。
- 不要移動使用者的滑鼠，也不要擷取使用者的螢幕。
- 放進 `dist` 時如果 `PawPointer.exe` 正在執行，先改名成 `PawPointer.old<數字>.exe` 再放新的，新版啟動時會自己清掉。`dist/PawPointer.7z` 是使用者的檔案，不要刪。
- 自己建置的版本 `Build` 是 0，不會自動更新，這是故意的。

## Mac 試作版

- `Mac/` 引用 `PawPointer/` 的 `Brain`、`Gfx`、`Sprites` 等檔案(清單在 `PawPointerMac.csproj`)，這些檔案不可以用到 Windows 專用的功能。改過它們就跑一次 `cd Mac && python pack.py`，會檢查動作並打包到 `Mac/dist/`。
- 這台電腦不能執行 Mac 程式，要請使用者的朋友測試。沒有實際測過之前，不要說 Mac 版可以用。
- 兩個 zip 放在單獨的 `mac` 發布頁(標成測試用，不設為最新版)，檔名是 `PawPointer-Mac-M.zip` 和 `PawPointer-Mac-Intel.zip`。`M系列` 在 GitHub 上要改成英文檔名。使用者說要更新 Mac 版時才上傳，不要放進 `dev`、`test` 或正式版的發布頁。

## 發布的格式不可以隨便改

已安裝的程式靠這些更新自己，改了就會讓他們更新不了：

- `animals`：動物圖檔，檔名是 `<代號>-<雜湊值前 8 碼>.sprites`，只加不刪。
- `dev`：測試版的 `PawPointer.exe` 和 `manifest.txt`。
- `test`：**不可以放測試版**。1.7.0 以前勾了「也收測試版」的電腦還在看這裡，發布正式版時放同一份正式版。
- `v<版本>`：正式版，另附 `PawPointer-full.zip`，並設為最新版。
- `manifest.txt`：第一行 `build <yyyyMMddHHmm，UTC>`、第二行 `exe <SHA-256>`，之後每行 `<代號> <SHA-256>`。每行只能有兩欄。
- 動物的代號(`wolf`、`dog`、`shiba`、`gray`)不要改，改了玩家就得重新下載。

## 其他

- 常駐程式要盡量省記憶體和 CPU，不可以在裡面用到 WPF 或網路(見 `Resident.cs`)。
- 這個專案是公開的，不要提交個人資料、登入資訊或別人的品牌名稱。
