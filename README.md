# CodeDiffReport

> 把兩個 git reference 之間的差異，產生可離線打開的 **side-by-side** HTML 或 PDF 報告。雙擊即看，方便寄信、列印、給非工程師 review。

![HTML overview](docs/screenshots/html-overview.png)

## 特色

- **Side-by-side 對照**：左舊右新，行號對齊，一眼看出每一處改動
- **語法高亮**：30+ 語言（C#、JS/TS、Python、Go、Rust、SQL、HTML、CSS、Markdown…）
- **檔案 sidebar + 即時搜尋**：點檔案跳轉、可摺疊
- **統計摘要**：檔案數、`+/−` 行數
- **HTML 或 PDF**：副檔名自動切換，PDF 內容跟 HTML 完全一致
- **單一檔案、完全離線**：highlight.js 與樣式內嵌，沒有 CDN、不需要網路
- **單一 exe**：self-contained 打包，目標機器不需要安裝 .NET

## 截圖

| HTML 全覽 | Diff 細節 |
|---|---|
| ![overview](docs/screenshots/html-overview.png) | ![detail](docs/screenshots/html-diff-detail.png) |

PDF 版本（隱藏 sidebar、單欄展開、保留所有顏色與語法高亮）：

![PDF preview](docs/screenshots/pdf-preview.png)

## 安裝

從 [Releases](../../releases) 下載 `gitdiff-report.exe`，放到任意位置。建議加進 PATH：

```powershell
[Environment]::SetEnvironmentVariable(
    "Path",
    [Environment]::GetEnvironmentVariable("Path", "User") + ";C:\path\to\folder",
    "User"
)
```

關掉再重開 PowerShell。

## 用法

```
gitdiff-report <base> <target> [options]

Arguments:
  <base>    起始 git reference (commit SHA / branch / tag)
  <target>  目標 git reference (commit SHA / branch / tag)

Options:
  -o, --output <path>   輸出路徑。副檔名 .pdf 走 PDF；其他輸出 HTML。預設 ./gitdiff-report.html
  -r, --repo <path>     git repository 路徑。預設目前工作目錄
  --open                完成後用預設程式打開報告
  -h, --help            顯示說明
```

### 範例

```powershell
# 比兩個 branch，輸出 HTML 並打開
gitdiff-report main feature-x --open

# 比兩個 commit，輸出 PDF
gitdiff-report 7a3f9b2 HEAD -o release.pdf

# 比兩個 tag，指定其他資料夾的 repo
gitdiff-report v1.0 v1.1 -r D:\my-project -o D:\my-project\release-notes.html

# 看離目前 5 個 commit 以前到現在改了什麼
gitdiff-report HEAD~5 HEAD --open
```

> **報告只顯示「終態差異」** — 不管 base 跟 target 之間經過幾個 commit，報告只呈現兩個 snapshot 的差異，不會列出中間的 commit。

## PDF 輸出需要 Chrome 或 Edge

PDF 是用本機的 **headless Chrome / Edge** 印出來的（這台機器才需要，收 PDF 的人不用）。

- 程式優先用 Chrome，找不到才嘗試 Edge
- 已知問題：某些 Edge 版本的 `--print-to-pdf` 會 silently 失敗（exit 0 但沒檔案）。如果遇到，請安裝 Chrome
- 兩個都沒裝會直接報錯

## 從原始碼建置

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)。

```powershell
git clone <repo-url>
cd CodeDiffReport
dotnet run -c Release -- <base> <target>
```

打包單一 self-contained exe（不需 .NET runtime）：

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o publish
```

產出在 `publish/gitdiff-report.exe`（約 76 MB，含 .NET runtime + LibGit2Sharp native binaries）。

## 技術依賴

| 套件 | 用途 |
|---|---|
| [LibGit2Sharp](https://github.com/libgit2/libgit2sharp) | 讀 git repository / diff |
| [DiffPlex](https://github.com/mmanela/diffplex) | 計算 side-by-side diff |
| [System.CommandLine](https://github.com/dotnet/command-line-api) | CLI 參數解析 |
| [highlight.js](https://highlightjs.org/) | 程式碼語法高亮（內嵌） |

## 授權

MIT
