# DeskMemoWallpaper

<p align="center">
  <strong>把待辦清單、富文本隨手記事、iOS 風格月曆、自訂 App Dock 與 3D 互動物理桌布直接融合進 Windows 桌面，並透過私密 GitHub Gist 即時同步到手機 PWA。</strong><br>
  <em>Lightweight Windows 10/11 Interactive Desktop Workspace (60 FPS GPU · ~10–15 MB idle RAM) + Cross-Platform Mobile PWA</em>
</p>

<p align="center">
  <img src="docs/preview-dark.png" alt="DeskMemoWallpaper Dark Liquid Glass Preview" width="49%" />
  <img src="docs/preview-light.png" alt="DeskMemoWallpaper Light Liquid Glass Preview" width="49%" />
</p>

---

## ⚡ 一鍵安裝 / One-Click Install（Windows 10 / 11，約 300 KB，免管理員權限）

> 💡 本程式為純原生 .NET WPF 編譯單檔（Windows 內建 .NET Framework 4.8 即可直接執行，無須安裝任何額外執行環境）。

### 方法一：一鍵安裝精靈（推薦給朋友直接使用）

👉 **[下載 `DeskMemoWallpaper-Setup.exe`](https://github.com/DanielTsai0610/DeskMemoWallpaper/releases/latest/download/DeskMemoWallpaper-Setup.exe)**

1. 下載後雙擊 `DeskMemoWallpaper-Setup.exe`。
2. 點選 **「✨ 一鍵安裝並啟動」**（會自動安裝至 `%LocalAppData%\Programs\DeskMemoWallpaper`、建立桌面與開始功能表捷徑、可選開機自啟，並支援系統「新增或移除程式」完整解除安裝）。
   - *若 Windows SmartScreen 跳出「已保護您的電腦」，點選「**詳細資訊 / More info**」→「**仍要執行 / Run anyway**」即可。*

### 方法二：PowerShell 一行指令自動安裝

開啟 Windows Terminal / PowerShell 貼上執行：

```powershell
irm https://raw.githubusercontent.com/DanielTsai0610/DeskMemoWallpaper/main/install.ps1 | iex
```

### 方法三：免安裝綠色單檔版

👉 **[下載 `DeskMemoWallpaper.exe`](https://github.com/DanielTsai0610/DeskMemoWallpaper/releases/latest/download/DeskMemoWallpaper.exe)**（單檔直接雙擊執行，資料自動儲存於 `%LocalAppData%\DeskMemoWallpaper`）。

---

## ✨ 完整功能介紹

### 1. 左側：待辦清單（支援跨日區間）＋ 富文本隨手記事
- **待辦事項**：
  - 支援 **單日**、**不限期** 與 **跨日日期區間**（例如 `12-1 至 12-6`、快捷 `+3天 / +5天 / +7天`、快速輸入 `12-1` 或 `2026-12-06`），月曆對應日期下方會顯示對稱的橙色跨日底線。
  - 提供 **全部 / 未完成 / 今日 / 已完成** 篩選、重要標記 `!`、雙擊直接修改文字與日期區間。
- **隨手記事（支援多頁分頁 ＋ 特殊文字樣式渲染 ＋ 縮放與平移）**：
  - 預設以優雅排版呈現內容；點擊記事框或右下角 `✎ 編輯` 可進入編輯，點外部、`Esc` 或 `Ctrl+Enter` 自動儲存並立即套用樣式。
  - 支援 **`Ctrl + 滾輪`** 自由縮放記事文字（`70%` ～ `250%`）；放大後**按住滑鼠中鍵 (M3) 拖曳**可雙向平移檢視超出邊界文字，點右下角百分比膠囊、`Ctrl + 中鍵` 或 `Ctrl + 0` 一鍵重設為 `100%`。
  - 點擊標題列右上角 **`?`** 可展開互動式語法指南，**點擊任一列即可一鍵插入範例**：

| 語法 | 效果 | 說明 |
| :--- | :--- | :--- |
| `# 大標題` / `## 副標題` / `### 小標` | 分級標題 | 放大字體與主題色階層 |
| `**重要提醒**` | **粗體字** | 強調重點（不會顯示多餘星號） |
| `==重點標記==` | 螢光筆高亮 | 黃色背景凸顯重點 |
| `!!緊急事項!!` | 紅字警示 | 鮮明紅色加粗提醒 |
| `*斜體備註*` / `~~已完成~~` | *斜體* / ~~刪除線~~ | 備註或已劃掉項目 |
| `` `快捷標籤` `` | 等寬標記 | 程式碼、指令或快捷鍵標示 |
| `> 重點引言` / `---` | 引言區塊 / 分隔線 | 整理筆記段落 |
| `- [ ] 待辦` / `- [x] 完成` | **可點擊核取方塊** | 預覽模式可直接點擊方框打勾 |
| `- 項目` / `1. 編號` | 清單項目 | 無序點列與編號列表 |

### 2. 右側：iOS 風格月曆 ＋ 當日行程／待辦聯動
- 月曆上方點選任意日期可即時瀏覽或新增該日行程，並自動聯動顯示跨日與當日待辦。
- 每個日期下方固定上下分層對齊：**上排**為彩色圓點（不同行程標籤顏色與單日待辦）、**下排**為 `18px` 置中細橙線標示跨日區間待辦。
- 右鍵／點選切換 5 種標籤色（紅、橙、藍、綠、紫），點擊行程文字即可劃掉／取消完成。

### 3. 中央背景與桌布模式（共 9 種模式）
開啟頂部浮動膠囊 **`⚙ 設定`** 可自由切換：
- **原桌面透明疊加模式（完全保留你原本的 Windows 桌布！）**：
  - `純透明穿透 (原桌布)`：桌面兩側顯示記事與月曆，中間透明看得到原本桌布與桌面圖示。
  - `物理積木疊加 (原桌布)` / `聲波疊加 (原桌布)`：在你原本桌布上疊加 3D 互動物件或互動地形聲波。
- **獨立互動桌布模式**：
  - `減壓物理積木 (Physics Toy)`：3D 幾何積木（支援左鍵抓取拋擲、點擊地板衝擊波、右鍵旋轉視角、滾輪縮放景深；靜止時自動休眠 0% 待機 CPU）。
  - `地形等高線／聲波琴弦`、`極夜極光`、`日落暖霞`、`深海藍`、`柔白紙張`、`自訂桌布圖片`。
- **介面風格與透明度**：
  - 提供 **液態玻璃 (`Liquid Glass`)**、**無邊框極簡 (`Borderless`)**、**經典圓角卡片 (`Classic Card`)**，搭配全域**客製化液態玻璃極簡細捲軸**（自動跟隨深淺色與風格）。
  - 不透明度支援 **`25%` ～ `100%`**（搭配 `−` / `＋` 微調鍵與 `40% / 65% / 85% / 100%` 快速預設鍵），拉至 `100%` 可呈現高度遮蔽實心卡片質感。
- **多螢幕切換**：偵測多台螢幕並依各螢幕 DPI 自動縮放，字體與 UI 不會過小或模糊。

### 4. 底部自訂程式 Dock (`App Bar`)
- 自動擷取應用程式原生高清圖示（**不顯示 Windows 捷徑小箭頭**、無多餘框線）。
- 支援**直接拖曳桌面 `.exe` / `.lnk` / 網址 / 資料夾**到 Dock、自訂圖片、右鍵排序，或點 **`✨` AI 智慧掃描**一鍵加入常用軟體（如瀏覽器、Discord、通訊或開發工具），並可為每個捷徑綁定專屬全域快捷鍵。

---

## ⌨️ 快捷鍵與日常操作指南

| 快捷鍵 / 操作 | 功能 |
| :--- | :--- |
| **`Ctrl + Alt + D`** | 桌面記事被隱藏（點了 `—`）或最小化時，**一鍵叫回桌面層**（不會誤觸置頂） |
| **`Ctrl + Alt + L`** | **鎖定／解鎖點擊穿透**（鎖定後可完全不影響操作桌面圖示與其他程式，也可點螢幕上方中央懸浮鎖頭膠囊解鎖） |
| **`Ctrl + 滾輪` / 按住中鍵 (M3)** | 在隨手記事內進行 **`70%`～`250%` 縮放**與**畫布拖曳平移**（`Ctrl + 中鍵` 或點比例膠囊重設） |
| **雙擊桌面 `DeskMemoWallpaper` 捷徑** | 若程式在系統匣隱藏或已完全關閉，**雙擊即可喚醒或重新啟動並回到桌面** |
| **系統匣圖示** | 左鍵：叫回／解鎖視窗；右鍵：切換深淺色、顯示螢幕、暫時置頂、雲端同步或結束 |

> 視窗層級機制：開啟「常駐於桌面底層」時，DeskMemoWallpaper 會精準駐留在 **Windows 桌布圖層之上、所有一般應用程式視窗之下**——永遠看得到桌布卡片，又完全不會擋住瀏覽器或工作視窗。

---

## 📱 手機隨身版 (PWA) ＋ GitHub Gist 雙向雲端同步

出門在外電腦關機也能查看與編輯同份待辦、行程與筆記！手機版已內建託管於 GitHub Pages（**免自己架設伺服器**）：

👉 **手機直接開啟：** **`https://DanielTsai0610.github.io/DeskMemoWallpaper/`**

1. **取得私人 GitHub Token（只需一次，完全私密）**：
   - 登入你自己的 GitHub → **Settings → Developer settings → Personal access tokens → Tokens (classic) → Generate new token (classic)**。
   - **僅勾選 `gist` 權限**，產生並複製 Token。
2. **在電腦版建立專屬私密雲端**：
   - 打開桌面頂部 **⚙ 設定 → ☁️ 手機雲端同步**，貼上你的 Token 後點 **「✨ 建立私密雲端」**（自動於你帳號建立僅自己可見的私密 Gist）。
   - 點 **「📋 複製手機配對碼」**（格式為 `dmw://gist_id|token`）。
3. **手機加入主畫面 (PWA) 並配對**：
   - 用手機瀏覽器打開 `https://DanielTsai0610.github.io/DeskMemoWallpaper/`：
     - **iPhone (Safari)**：點「分享」→ **「加入主畫面」**。
     - **Android (Chrome)**：點右上角選單 → **「安裝應用程式」**。
   - 切到手機版底部 **「☁ 同步」** 分頁 → 貼上配對碼點 **「配對」**，即刻開始電腦與手機雙向加密（HTTPS Private Gist）同步！

---

## 🗑 解除安裝 / Uninstall

- 可於 **Windows 設定 → 應用程式 → 已安裝的應用程式** 搜尋 `DeskMemoWallpaper` 解除安裝，或再次執行 `DeskMemoWallpaper-Setup.exe` 點選 **「🗑 解除安裝」**，或執行 `DeskMemoWallpaper.exe --uninstall`。
- 解除安裝時會詢問是否保留你的本機資料（`%LocalAppData%\DeskMemoWallpaper`），預設為保留。

---

## 🛠 從原始碼自行編譯 / Build from Source

無須安裝 Visual Studio，直接使用 Windows 10/11 內建的 .NET Framework 4.x `csc.exe` 即可一鍵編譯：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

編譯輸出：
- `dist\DeskMemoWallpaper.exe`（主程式）
- `dist\DeskMemoWallpaper-Setup.exe`（單檔一鍵安裝程式）

離線自我檢測（不會修改使用者的真實資料檔）：

```powershell
.\dist\DeskMemoWallpaper.exe --smoke-test
.\dist\DeskMemoWallpaper-Setup.exe --verify-resources
```

---

## 📄 License

[MIT License](LICENSE)
