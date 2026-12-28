# AudioLocker

[![Release](https://img.shields.io/github/v/release/sabpprook/AudioLocker?display_name=tag)](https://github.com/sabpprook/AudioLocker/releases/latest)
[![Build and Release](https://github.com/sabpprook/AudioLocker/actions/workflows/release.yml/badge.svg)](https://github.com/sabpprook/AudioLocker/actions/workflows/release.yml)
[![License: MPL 2.0](https://img.shields.io/badge/License-MPL_2.0-brightgreen.svg)](LICENSE)

**AudioLocker** 是一款專為外接 USB DAC（如 **Amanero Combo768**）及各類具備自動靜音繼電器（Auto-Mute Relay / Zero-Data-Detect）的音訊設備所打造的 Windows 防休眠鎖定工具。

---

## 下載與安裝

本專案透過 GitHub Actions 自動編譯並發佈最新版本的單一執行檔，請直接前往 Releases 頁面下載：

👉 **[前往 GitHub Releases 下載最新版本](https://github.com/sabpprook/AudioLocker/releases/latest)**

### 版本對照

| 檔案名稱 | 適用平台 | 說明 |
| :--- | :---: | :--- |
| `AudioLocker-v*-win-x64.zip` | Windows 64 位元（x64） | 一般桌上型／筆記型電腦（最常用） |
| `AudioLocker-v*-win-x86.zip` | Windows 32 位元（x86） | 舊款 32 位元系統 |
| `AudioLocker-v*-win-arm64.zip` | Windows ARM64 | Snapdragon / ARM 架構 Windows 裝置 |
| `SHA256SUMS.txt` | 全部平台 | 各壓縮檔之 SHA-256 完整性校驗值 |

> **系統需求**：Release 提供的版本為 **.NET 框架相依單一執行檔（Framework-Dependent Single-File EXE）**，執行前請確認電腦已安裝 **[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)**。解壓縮後直接執行 `AudioLocker.exe` 即可常駐於工作列右下角系統匣（壓縮檔內已隨附 `README.md` 與 `LICENSE`）。

---

## 本專案做了什麼？

許多外接 USB 數位介面與高階 DAC（例如搭配 Amanero Combo768 的 ESS Sabre、AKM 或 R2R DAC）內建硬體 **零資料偵測（Zero-Data-Detect, ZDD）** 與輸出保護繼電器：

1. **純靜音無法鎖定繼電器**：當 Windows 沒有播放音訊，或傳統防休眠工具僅輸出**全零數位靜音（Digital Silence，`0` 值樣本）** 時，DAC 會判定無訊號而切斷輸出繼電器或進入待命。

2. **開頭無聲與繼電器切換**：下次開始播放音樂或系統通知音效時，DAC 繼電器重新吸合不僅會發出「啪／咔」機械聲與暫態雜音，還會吃掉開頭約 0.5～2 秒的聲音。

3. **獨佔播放衝突**：發燒友常搭配 foobar2000、Roon、HQPlayer 使用 **ASIO** 或 **WASAPI Exclusive（獨佔模式）** 播放音樂，一般防休眠工具常在獨佔播放結束後失效。

**AudioLocker 的做法**：
透過 WASAPI 共用模式持續合成並輸出**人耳完全不可聞的極低音量正弦波**（預設為 **`60 Hz / -100 dBFS`**）。在不影響音質、不產生底噪且不與 ASIO / 獨佔播放器衝突的前提下，讓 DAC 隨時維持鎖定就緒。

---

## 使用了哪些核心工程技巧？

### 1. 原生 `MixFormat` 零重採樣訊號合成（Zero-Allocation & Zero-Resampling）

- 直接解析目標端點的原生 `AudioClient.MixFormat`，包含識別 `WaveFormatExtensible` 的 `KSDATAFORMAT_SUBTYPE_IEEE_FLOAT` 子格式 GUID（`00000003-0000-0010-8000-00aa00389b71`），同時相容 32-bit IEEE Float 與 8 / 16 / 24 / 32-bit PCM。

- 於 NAudio 3.4.0 零拷貝 `IWaveProvider.Read(Span<byte>)` 回呼中，針對 32-bit IEEE Float 採用 `MemoryMarshal.Cast<byte, float>` 高速路徑直接寫入正弦波樣本並套用啟動線性淡入（Fade-In），搭配 `WasapiPlayer`（支援 MMCSS 執行緒優先級與零拷貝緩衝區）與 `AudioSessionControl.SetDuckingPreference(true)`（防止 Windows 通訊降音衰減保活訊號），完全不產生 GC 記憶體配置，亦不觸發 Windows DMO 重採樣器，即使在 `192 kHz` / `384 kHz` 下 CPU 佔用率仍趨近 **0%**。

### 2. 破解 ASIO (DirectKS) / WASAPI Exclusive 搶佔與 NAudio 狀態殘留陷阱（三重健康驗證）

- **問題背景**：Amanero 的 `asio64.dll` 採用 DirectKS 核心串流架構；而 `NAudio` 的 `WasapiOut.PlayThread` 在遇到獨佔拒絕擲出 `COMException` 時會跳過狀態重設，導致已死亡的 `WasapiOut` 仍永遠回傳 `PlaybackState == Playing`，此外部分驅動被 ASIO 搶佔時不會拋出例外，而是讓共用緩衝區靜默停滯（Buffer Stall）。

- **三重健康度驗證（`PlaybackSession`）**：

  1. **執行個體級失效封裝**：以獨立 `PlaybackSession` 封裝單次串流，一旦觸發 `PlaybackStopped` 即永久標記該工作階段失效，徹底繞過 NAudio 的狀態殘留問題。

  2. **Windows 音訊工作階段事件（`IAudioSessionEventsHandler`）**：註冊 `AudioSessionControl` 監聽 `OnSessionDisconnected`（如 `DisconnectReasonExclusiveModeOverride`、格式變更）與 `AudioSessionStateExpired`，被獨佔搶佔時立即釋放底層控制代碼，進入 **「獨佔讓出」** 狀態，確保外部播放器擁有純淨的硬體存取權。

  3. **無鎖硬體緩衝區消耗心跳（Buffer-Drain Heartbeat）**：透過 `Interlocked` 記錄實際被硬體拉取的 `ReadCallCount` 與 `LastReadTickMs`（區分 `Start()` 前的第 1 次預填與第 2 次以後的真實硬體消耗）。一旦硬體時脈被 ASIO 接管導致緩衝區停止消耗，即刻判定停滯並釋放；待音樂播放結束釋放硬體後，於重試週期（預設 2 秒）內自動建立全新串流並恢復鎖定。

### 3. 精準偏好裝置綁定與防誤覆蓋機制

- **避開 NAudio 與多螢幕同名陷阱**：實測標準端點在 NAudio 中的 `MMDevice.InstanceId` 恆回傳 `"Unknown"`，且同一張顯示卡的多台螢幕會共用相同的 `DeviceFriendlyName`（如 `"NVIDIA High Definition Audio"`）。程式明確過濾 `"Unknown"` 並排除單獨比對介面卡名稱，杜絕拔除 DAC 時誤匹配至螢幕音訊並覆蓋設定檔的問題。

- **三層智慧識別與 USB 換孔自癒**：依序比對 `DeviceId` → 完整 `FriendlyName` → 唯一正規化 `FriendlyName`（透過 `[GeneratedRegex]` 僅忽略 Windows 因更換 USB 連接埠自動加上的 `"2- "` 等編號前綴，如 `喇叭 (2- Amanero Combo768)` ↔ `喇叭 (Amanero Combo768)`）。

- **離線等待與非同步快照保護**：使用者手動選定的偏好裝置離線時，下拉選單會重設為未選取並顯示「`（未連線）`」預留文字、進入等待模式，絕不自動跳往其他音訊裝置；背景重新整理回寫前亦會核對綁定快照版本，避免非同步競態覆蓋使用者操作。

---

## 參數設定與調校指南

本專案提供兩個層級的參數設定方式：

1. **執行期設定檔（`%LocalAppData%\AudioLocker\config.json`）與主視窗介面**：可隨時修改頻率、音量電平、淡入時間、WASAPI 延遲與背景重試間隔（點擊主視窗「設定檔」按鈕即可開啟）。

2. **編譯期常數集中檔（`AudioLocker/AudioLockConstants.cs`）**：集中管理所有預設值、安全上下限與串流心跳偵測門檻，並附有完整中英文註解。

### `config.json` 設定範例
```json
{
  "KeepAlive": {
    "FrequencyHz": 60.0,
    "LevelDb": -100.0,
    "FadeInMs": 20,
    "LatencyMs": 200
  },
  "BoundDevice": {
    "DeviceId": "{0.0.0.00000000}.{0ac03551-e507-40bc-8be1-a9d055814abe}",
    "FriendlyName": "喇叭 (Amanero Combo768)",
    "IsUserPreferred": true
  },
  "RetryIntervalMs": 1000
}
```

### 常用參數與調校建議

| 參數名稱 (`AudioLockConstants.cs` / `config.json`) | 預設值 | 有效範圍 | 調校建議與說明 |
| :--- | :---: | :---: | :--- |
| `DefaultFrequencyHz` / `FrequencyHz` | `60.0` | `10` ~ `20000` Hz | **防休眠頻率**。`40`~`60 Hz` 人耳極不敏感且不傷單體；部分 DAC 亦可嘗試 `19500 Hz` 超高頻邊緣。 |
| `DefaultLevelDb` / `LevelDb` | `-100.0` | `-140` ~ `-10` dBFS | **輸出電平**。24/32-bit DAC（如 Amanero Combo768）於 `-100 dBFS` 即可鎖定；若使用 **16-bit** 模式或系統音量較低，建議調高至 `-80` ~ `-66 dBFS`。 |
| `DefaultFadeInMs` / `FadeInMs` | `20` | `0` ~ `1000` ms | **啟動淡入時間**。消除串流開啟瞬間的暫態爆音，一般維持 `20 ms` 即可。 |
| `DefaultLatencyMs` / `LatencyMs` | `200` | `50` ~ `1000` ms | **WASAPI 緩衝區延遲**。`200 ms` 兼顧極低 CPU 喚醒頻率與快速釋放。 |
| `DefaultRetryIntervalMs` / `RetryIntervalMs` | `1000` | `100` ~ `5000` ms | **背景重試計時器間隔**。若外部 ASIO / 獨佔播放停止後，你的 DAC 繼電器在 1.0 秒內就會跳開，建議調降至 **`500` ~ `800` ms** 以無縫接手。 |
| `StreamReopenSettleDelayMs`（僅常數檔） | `0` | `0` ~ `1000` ms | **重建串流穩定延遲**。若 USB 介面由 DSD 切回 PCM 瞬間容易初始化失敗，可改為 `100` ~ `200` ms。 |
| `StartupVerifyMinTimeoutMs`（僅常數檔） | `400` | `>= 200` ms | **啟動消耗驗證逾時**。確認硬體實際拉取音訊（非被 ASIO 靜默攔截）的最短等待時間。 |
| `MaxStreamStallMinMs`（僅常數檔） | `1200` | `>= 500` ms | **緩衝區停滯判定門檻**。超過此時間無任何硬體緩衝區讀取即判定被外部接管並主動釋放。 |

> **Windows 音效設定建議**：建議在 Windows 音效控制台將 DAC 音效裝置的共用模式預設格式設為 **24-bit 或 32-bit**，讓 `-100 dBFS` 擁有充裕的數位動態解析度；若平時由 DAC／前級硬體控制音量，建議將 Windows 主音量維持在 **100%**。

---

## 專案檔案結構

```text
AudioLocker/
├── AudioLockConstants.cs   # 集中管理所有音訊鎖定預設值、計時器間隔與心跳門檻常數（中英雙語註解）
├── Program.cs              # 單一執行個體 Mutex 保護與程式進入點
├── Models.cs               # AudioDevice、DeviceBinding（三層精準比對）、KeepAliveOptions、AppConfig
├── Configuration.cs        # IConfigStore 介面、JsonConfigStore（原子寫入）、StartupManager
├── DeviceMonitor.cs        # NAudio 3.4 MMDeviceNotificationClient 端點事件與系統休眠喚醒監視器
├── AudioEngine.cs          # KeepAliveWaveProvider (Span<float> 高速路徑) 與 WasapiPlayer 三重健康驗證引擎
├── ModernControls.cs       # GitHub 2026 Primer Light DWM 淺色圓角視窗與無閃爍雙重緩衝 High DPI 自繪控制項庫
├── MainForm.cs             # 主視窗與系統匣非同步背景狀態協調邏輯
└── MainForm.Designer.cs    # Visual Studio WinForms 設計工具版面配置定義
```

---

## 開發與發佈方式

### 環境需求
- Windows 10 (20H1+) / Windows 11 (x64 / x86 / ARM64)
- .NET 10 SDK
- Visual Studio 2026（或支援 .NET 10 SDK 的 Visual Studio / CLI）
  - *設計工具提示：在 Visual Studio 開啟 `MainForm` 設計畫面之前，請先執行一次 **建置方案（Build Solution）** 以載入 `ModernControls` 自訂控制項。*

### GitHub Actions 自動建置與發佈
專案內建 [`.github/workflows/release.yml`](.github/workflows/release.yml)，可自動編譯 `win-x64`、`win-x86` 與 `win-arm64` 三種架構之框架相依單一執行檔（版本資訊自動附加 7 碼 Git Commit Hash，如 `2.1.0+198e6a6`），並產生 `SHA256SUMS.txt` 發佈至 GitHub Releases：

```powershell
git tag v2.1.0
git push origin v2.1.0
```

亦可於 GitHub 網頁的 **Actions → Build and Release → Run workflow** 手動觸發建置或指定標籤發佈。

---

## 授權條款 (License)

本專案採用 **Mozilla Public License Version 2.0 (MPL-2.0)** 授權條款發佈，詳細條文請參閱專案根目錄之 [LICENSE](LICENSE) 檔案。

- **允許**：自由使用、複製、修改、散佈與用於商業用途。

- **條件**：若修改本專案的原始碼檔案並公開散佈，須保留原版權聲明，並將所修改之原始碼檔案同樣以 MPL-2.0 授權公開；可與其他授權的獨立檔案組合成較大作品（Larger Work）。

- **免責聲明**：本軟體以「現狀（AS IS）」提供，不附帶任何明示或默示之擔保。

### 第三方套件致謝
- [NAudio.Wasapi](https://github.com/naudio/NAudio) — MIT License
