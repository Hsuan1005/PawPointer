# 爪爪鼠標 PawPointer

一隻會追著鼠標跑的小狼。鼠標是地上的一個點，牠會從任何方向走過去、跑過去，停在點的旁邊看著它。

![小狼的動作](docs/preview.png)

靈感來自 [Cat Cursor](https://www.catcursor.space/)，程式與小狼模型都是另外製作的。

## 小狼會做什麼

| 你做的事 | 小狼的反應 |
|---|---|
| 慢慢移動鼠標 | 走過去 |
| 快速移動鼠標 | 加速跑過去，快追到時再慢下來 |
| 左鍵 / 右鍵 / 中鍵 | 左掌 / 右掌 / 雙掌拍地 |
| 按住拖曳 | 手掌壓著點跟著走 |
| 滾輪 | 翻滾，方向跟著滾輪 |
| 快速左右搖晃 | 頭暈 |
| 停一會兒 | 坐下，約 15 秒後躺下睡覺 |

按 `Ctrl + Alt + P` 可以暫停或繼續；點兩下系統匣圖示可以調整大小、標記和外框。

## 系統需求

Windows 10（1903 以後）或 Windows 11，不需要另外安裝執行環境。程式只會暫時替換鼠標圖案，結束時會還原。

## 自己建置

需要 [.NET SDK](https://dotnet.microsoft.com/download)：

```
cd PawPointer
dotnet build -c Release
```

完成後執行 `PawPointer/bin/Release/net48/PawPointer.exe`。加上 `--check 報告.png` 可以跑自動檢查。

## 重新產生小狼的動作圖

一般建置不需要這一步，動作圖 `PawPointer/wolf.sprites` 已經附上。要修改動作時才需要 Node.js、Python（含 Pillow）、Git Bash 和 Microsoft Edge：

```
cd Wolf3D
npm install
bash sprites.sh "暫存資料夾的完整路徑"
cp dist/wolf.sprites ../PawPointer/
```

## 資料夾

- `PawPointer/`：程式本體（C#、.NET Framework 4.8）
- `Wolf3D/`：小狼的 3D 模型、姿勢，以及拍成動作圖的工具
