namespace AudioLocker;

/// <summary>
/// 集中管理音訊防休眠鎖定相關的所有預設常數、安全邊界與串流健康偵測門檻。
/// Centralized compile-time constants for keep-alive signal synthesis, WASAPI buffering,
/// retry timer intervals, and ASIO / WASAPI Exclusive health-heartbeat thresholds.
/// </summary>
/// <remarks>
/// 提示 / Note:
/// 1. 標註為「預設值 (Default)」的參數在首次建立 <c>%LocalAppData%\AudioLocker\config.json</c> 時生效；
///    若電腦上已有舊的 <c>config.json</c>，執行期會優先讀取設定檔內的數值。
///    Parameters prefixed with <c>Default*</c> seed initial values when <c>config.json</c> is created;
///    existing values in <c>config.json</c> take precedence at runtime.
/// 2. 標註為「門檻 / 倍率 (Threshold / Multiplier)」的常數會在重新編譯後直接生效。
///    Engine health-check thresholds and multipliers take effect immediately upon recompilation.
/// </remarks>
public static class AudioLockConstants
{
    // =========================================================================
    // 1. 防休眠正弦波訊號參數 / Keep-Alive Sine Wave Signal Parameters
    // =========================================================================

    /// <summary>
    /// 預設防休眠正弦波頻率（Hz）。60 Hz 遠離人耳最敏感頻段（1~4 kHz），亦不會對後級造成極低頻（&lt;20 Hz）衝程負擔。
    /// Default keep-alive sine wave frequency in Hz. 60 Hz sits well below peak human hearing sensitivity
    /// while avoiding sub-20 Hz excursion stress on DC-coupled amplifiers and woofers.
    /// </summary>
    public const double DefaultFrequencyHz = 60.0;

    /// <summary>
    /// 允許設定的最低頻率（Hz）。
    /// Minimum allowed keep-alive frequency in Hz.
    /// </summary>
    public const double MinFrequencyHz = 10.0;

    /// <summary>
    /// 允許設定的最高頻率（Hz）。建議：部分 DAC 對 19000~20000 Hz 極高頻同樣無感且遠離音樂主頻段，亦可作為替代方案。
    /// Maximum allowed keep-alive frequency in Hz. Tip: 19000~20000 Hz ultrasonic-edge tones are another viable option on some DACs.
    /// </summary>
    public const double MaxFrequencyHz = 20000.0;

    /// <summary>
    /// 主視窗頻率微調按鈕（− / +）每次增減的步進值（Hz）。
    /// Step increment in Hz for the UI frequency numeric stepper.
    /// </summary>
    public const decimal FrequencyUiStepHz = 5.0m;

    /// <summary>
    /// 預設輸出音量電平（dBFS）。-100 dBFS 在 24-bit / 32-bit 輸出下完全不可聞，但足以觸發 Amanero Combo768 等 DAC 繼電器鎖定。
    /// 建議：若使用 16-bit 輸出模式（量化底噪約 -96 dBFS）或 DAC 零資料偵測門檻較高，建議調高至 -80.0 ~ -66.0 dBFS。
    /// Default output amplitude in dBFS. -100 dBFS is completely inaudible on 24/32-bit DACs while reliably preventing
    /// Zero-Data-Detect (ZDD) auto-mute on Amanero Combo768. For 16-bit endpoints, raise to -80.0 ~ -66.0 dBFS.
    /// </summary>
    public const double DefaultLevelDb = -100.0;

    /// <summary>
    /// 允許設定的最低音量電平（dBFS）。24-bit 理論動態範圍極限約為 -144 dBFS。
    /// Minimum allowed output level in dBFS (approaching the -144 dBFS theoretical floor of 24-bit PCM).
    /// </summary>
    public const double MinLevelDb = -140.0;

    /// <summary>
    /// 允許設定的最高音量電平（dBFS），限制上限以保護聽力與音響設備。
    /// Maximum allowed output level in dBFS, capped to protect hearing and audio equipment.
    /// </summary>
    public const double MaxLevelDb = -10.0;

    /// <summary>
    /// 主視窗音量微調按鈕（− / +）每次增減的步進值（dBFS）。
    /// Step increment in dBFS for the UI level numeric stepper.
    /// </summary>
    public const decimal LevelUiStepDb = 1.0m;

    /// <summary>
    /// 串流啟動時的線性淡入時間（毫秒），避免開始輸出或繼電器吸合瞬間產生暫態爆音（Pop / Click）。
    /// Linear fade-in ramp duration in milliseconds on stream startup to eliminate transient clicks or pops.
    /// </summary>
    public const int DefaultFadeInMs = 20;

    /// <summary>
    /// 允許設定的最短淡入時間（毫秒）。
    /// Minimum allowed fade-in duration in milliseconds.
    /// </summary>
    public const int MinFadeInMs = 0;

    /// <summary>
    /// 允許設定的最長淡入時間（毫秒）。
    /// Maximum allowed fade-in duration in milliseconds.
    /// </summary>
    public const int MaxFadeInMs = 1000;

    // =========================================================================
    // 2. WASAPI 串流與緩衝設定 / WASAPI Stream & Buffering Settings
    // =========================================================================

    /// <summary>
    /// WASAPI 共用模式緩衝區延遲（毫秒）。200 ms 能大幅降低背景音訊執行緒喚醒頻率，使 CPU 佔用趨近 0%。
    /// WASAPI Shared Mode buffer latency in milliseconds. 200 ms minimizes audio thread wakeups for near-zero CPU load.
    /// </summary>
    public const int DefaultLatencyMs = 200;

    /// <summary>
    /// 允許設定的最短 WASAPI 緩衝區延遲（毫秒）。
    /// Minimum allowed WASAPI buffer latency in milliseconds.
    /// </summary>
    public const int MinLatencyMs = 50;

    /// <summary>
    /// 允許設定的最長 WASAPI 緩衝區延遲（毫秒）。
    /// Maximum allowed WASAPI buffer latency in milliseconds.
    /// </summary>
    public const int MaxLatencyMs = 1000;

    /// <summary>
    /// 是否使用 WASAPI 事件驅動同步（<c>AUDCLNT_STREAMFLAGS_EVENTCALLBACK</c>）。
    /// 強烈建議維持 <c>true</c>：除了更省電外，當硬體時脈被 ASIO 接管時也能精準反映緩衝區停止消耗的狀態。
    /// Whether to use WASAPI event-driven buffer synchronization. Strongly recommended to keep <c>true</c>
    /// for lower CPU overhead and accurate hardware buffer-stall detection when ASIO takes over.
    /// </summary>
    public const bool UseWasapiEventSync = true;

    // =========================================================================
    // 3. 計時器與獨佔／ASIO 恢復設定 / Retry Timer & Exclusive/ASIO Recovery
    // =========================================================================

    /// <summary>
    /// 背景重試與健康檢查計時器預設間隔（毫秒），預設為 1000 ms（1 秒）。
    /// 調校建議：若外部播放器（如 foobar2000 ASIO / Exclusive）停止播放後，你的 DAC 繼電器在 0.5~1.0 秒內就會斷開，
    /// 可將此值與 <c>config.json</c> 內的 <c>RetryIntervalMs</c> 調降至 <c>300</c> ~ <c>800</c> ms，即可在繼電器跳開前無縫接手鎖定。
    /// Default background retry and health-check timer interval in milliseconds (1000 ms = 1 seconds).
    /// Tuning tip: If your DAC's mute relay drops within 0.5~1.0 seconds after external ASIO/Exclusive playback stops,
    /// lower this (and <c>RetryIntervalMs</c> in <c>config.json</c>) to <c>300</c>~<c>800</c> ms for seamless re-locking before relay drop.
    /// </summary>
    public const int DefaultRetryIntervalMs = 1000;

    /// <summary>
    /// 允許設定的最短背景重試間隔（毫秒）。不建議低於 100 ms 以避免外部獨佔播放期間過度探測驅動程式。
    /// Minimum allowed background retry interval in milliseconds (kept &gt;= 100 ms to avoid probing drivers aggressively).
    /// </summary>
    public const int MinRetryIntervalMs = 100;

    /// <summary>
    /// 允許設定的最長背景重試間隔（毫秒）。
    /// Maximum allowed background retry interval in milliseconds.
    /// </summary>
    public const int MaxRetryIntervalMs = 5000;

    /// <summary>
    /// 重建 WASAPI 串流前的選用穩定等待延遲（毫秒），預設為 0（立即重建）。
    /// 調校建議：若你的 USB DAC（CPLD / XMOS / Amanero）在外部播放器由 DSD 或不同取樣率切回 PCM 的瞬間容易爆音或初始化失敗，
    /// 可設為 <c>100</c> ~ <c>200</c> ms 讓硬體時脈先穩定再建立防休眠串流。
    /// Optional settle delay in milliseconds before initializing a new WASAPI stream (default 0 = immediate).
    /// Tuning tip: Set to <c>100</c>~<c>200</c> ms if your USB bridge needs extra clock-switching settle time from DSD back to PCM.
    /// </summary>
    public const int StreamReopenSettleDelayMs = 0;

    // =========================================================================
    // 4. 串流消耗心跳與停滯偵測門檻 / Stream Drain Heartbeat & Stall Thresholds
    // =========================================================================

    /// <summary>
    /// 啟動 WASAPI 播放時，等待硬體實際消耗緩衝區的最短驗證逾時（毫秒）。
    /// 正常狀態下約 15~30 ms 即會完成第 2 次讀取並提前通過驗證；若裝置被 ASIO / 獨佔佔用則會在逾時後安全釋放。
    /// Minimum startup verification timeout in milliseconds when waiting for genuine hardware buffer consumption.
    /// Healthy streams typically pass within 15~30 ms; pre-empted streams time out cleanly and release handles.
    /// </summary>
    public const int StartupVerifyMinTimeoutMs = 400;

    /// <summary>
    /// 啟動驗證逾時相對於 <c>LatencyMs</c> 的倍率（實際逾時取 <c>max(StartupVerifyMinTimeoutMs, LatencyMs * 倍率)</c>）。
    /// Multiplier applied to <c>LatencyMs</c> when computing startup verification timeout.
    /// </summary>
    public const int StartupVerifyLatencyMultiplier = 2;

    /// <summary>
    /// 啟動階段判定硬體確實開始消耗音訊所需的最小 <c>Read</c> 呼叫次數。
    /// （第 1 次為 <c>AudioClient.Start()</c> 前的預先填滿；第 2 次代表硬體時脈已實際消耗緩衝區並請求新資料。）
    /// Minimum <c>Read</c> invocations required during startup verification (call #1 is pre-fill before <c>Start()</c>;
    /// call #2 proves hardware DMA is actively draining samples).
    /// </summary>
    public const long StartupMinReadCalls = 2;

    /// <summary>
    /// 串流啟動後進入穩定狀態檢查的暖機寬限時間（毫秒）。
    /// Warm-up grace duration in milliseconds after stream start before enforcing steady-state read counts.
    /// </summary>
    public const long HealthCheckWarmupMs = 800;

    /// <summary>
    /// 超過暖機時間後，健康串流應累積的最小 <c>Read</c> 呼叫次數。
    /// Minimum cumulative <c>Read</c> calls expected once <see cref="HealthCheckWarmupMs"/> has elapsed.
    /// </summary>
    public const long SteadyStateMinReadCalls = 3;

    /// <summary>
    /// 判定音訊串流因外部 ASIO / 獨佔模式搶佔而停滯的最短無讀取容許時間（毫秒）。
    /// Minimum allowed gap in milliseconds without any buffer read before declaring the stream stalled/pre-empted.
    /// </summary>
    public const int MaxStreamStallMinMs = 1200;

    /// <summary>
    /// 最大無讀取容許時間相對於 <c>LatencyMs</c> 的倍率（實際門檻取 <c>max(MaxStreamStallMinMs, LatencyMs * 倍率)</c>）。
    /// Multiplier applied to <c>LatencyMs</c> when computing the maximum allowed read-stall gap.
    /// </summary>
    public const int MaxStreamStallLatencyMultiplier = 4;

    // =========================================================================
    // 5. 系統常駐與路徑常數 / Application Identity & System Constants
    // =========================================================================

    /// <summary>
    /// 單一執行個體保護用的本機具名 Mutex 名稱。
    /// Named local mutex identifier ensuring only a single AudioLocker instance runs per user session.
    /// </summary>
    public const string SingleInstanceMutexName = @"Local\AudioLocker_SingleInstance_Mutex";

    /// <summary>
    /// Windows 系統匣 <c>NotifyIcon.Text</c> 的 API 字元長度上限（63 字元）。
    /// Maximum character length allowed by Windows Shell API for <c>NotifyIcon.Text</c> tooltips.
    /// </summary>
    public const int NotifyIconMaxTextLength = 63;
}
