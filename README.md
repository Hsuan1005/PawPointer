# 爪爪鼠標 PawPointer

會追著鼠標跑的小動物，目前有小狼和黑狗。鼠標是地上的一個點，牠會從任何方向走過去、跑過去，停在點的旁邊看著它。

![小狼的動作](docs/preview.png)

靈感來自 [Cat Cursor](https://www.catcursor.space/)，程式與動物模型都是另外製作的。

## 動物會做什麼

在設定裡可以選兩種玩法。

### 跟著鼠標

| 你做的事 | 動物的反應 |
|---|---|
| 慢慢移動鼠標 | 走過去 |
| 快速移動鼠標 | 加速跑過去，快追到時再慢下來 |
| 左鍵 / 右鍵 / 中鍵 | 左掌 / 右掌 / 雙掌拍地 |
| 按住拖曳 | 手掌壓著點跟著走 |
| 滾輪 | 翻滾，方向跟著滾輪 |
| 快速左右搖晃 | 踉蹌跌坐、頭暈冒星星，過一下甩甩頭清醒 |
| 停一會兒 | 坐下，約 15 秒後躺下睡覺；有時會打噴嚏、刨地，或咬住鼠標往後拖(拖不動)；黑狗還會追自己的尾巴，偶爾把自己轉到頭暈 |

### 自由走動

動物不理會鼠標，自己在桌面上散步、奔跑、翻滾、坐下和睡覺，有時打噴嚏、刨地，黑狗還會追自己的尾巴，偶爾把自己轉到頭暈，鼠標恢復原本的樣子。

| 你做的事 | 動物的反應 |
|---|---|
| 點牠 | 揮掌；睡著時會醒來 |
| 按住拖動 | 抱起來帶到別處，也可以帶到另一個螢幕；懸空時會隨著手的移動搖晃，放開就輕輕落地站好 |
| 抱著左右搖晃 | 頭暈冒星星，過一下就恢復 |
| 在牠身上滾滾輪 | 翻滾 |
| 在牠身上按右鍵 | 選單：設定、切換玩法、暫停、結束 |

按 `Ctrl + Alt + P` 可以暫停或繼續；點兩下系統匣圖示可以選擇動物，也能調整玩法、大小、標記和外框。

在設定裡勾選「開機自動啟動」，登入 Windows 後動物就會自己出來。要刪除程式時，先取消勾選再刪除檔案。

## 系統需求

Windows 10（1903 以後）或 Windows 11，不需要另外安裝執行環境。程式只會暫時替換鼠標圖案，結束時會還原。

## 自己建置

需要 [.NET SDK](https://dotnet.microsoft.com/download)：

```
cd PawPointer
dotnet build -c Release
```

完成後執行 `PawPointer/bin/Release/net48/PawPointer.exe`。加上 `--check 報告.png` 可以跑自動檢查。

## 重新產生動作圖

一般建置不需要這一步，動作圖已經附在 `PawPointer/animals/`。要修改動作時才需要 Node.js、Python（含 Pillow）、Git Bash 和 Microsoft Edge：

```
cd Wolf3D
npm install
bash sprites.sh wolf "暫存資料夾的完整路徑"
cp dist/wolf.sprites ../PawPointer/animals/
```

## 新增四腳動物

四腳動物共用同一套動作，新動物只要寫一個外形檔：

1. 仿照 `Wolf3D/wolf.mjs` 或 `dog.mjs` 新增 `<動物>.mjs`，寫頭、軀幹、尾巴的形狀與毛色。
2. 在裡面的 `shape` 填身材：腿長、腳距、腿的粗細、尾巴長度與垂下的程度。各項說明在 `actions.mjs`。
3. `node build.mjs <動物>` 看模型，`bash sprites.sh <動物> <暫存資料夾>` 產生全部動作。
4. 把 `dist/<動物>.sprites` 複製到 `PawPointer/animals/`，再到 `PawPointer/Animal.cs` 加一行代號與名稱，選擇畫面就會出現牠。

| 檔案 | 內容 |
|---|---|
| `actions.mjs` | 公版動作 |
| `lib.mjs` | 四腳骨架與形體工具 |
| `wolf.mjs`、`dog.mjs` | 各動物的外形與毛色 |

## 資料夾

- `PawPointer/`：程式本體（C#、.NET Framework 4.8）
- `Wolf3D/`：動物的 3D 模型、公版動作，以及拍成動作圖的工具
