using System.ComponentModel;
using System.Diagnostics;

namespace AudioLocker;

/// <summary>
/// 主視窗與系統匣常駐控制器，以全非同步背景工作協調裝置監聽、偏好裝置綁定與防休眠播放引擎。
/// Main configuration window and system-tray controller orchestrating device monitoring,
/// user-preferred device binding, and keep-alive playback asynchronously off the UI thread.
/// </summary>
public partial class MainForm : Form
{
    // GitHub 2026 Primer Light 語意狀態配色
    private static readonly Color AccentGreen = Color.FromArgb(26, 127, 55);   // #1A7F37 Success
    private static readonly Color AccentAmber = Color.FromArgb(154, 103, 0);   // #9A6700 Attention
    private static readonly Color AccentSlate = Color.FromArgb(89, 99, 110);   // #59636E Neutral
    private static readonly Color AccentRed = Color.FromArgb(209, 36, 47);     // #D1242F Danger

    private readonly IConfigStore? _configStore;
    private readonly AppConfig? _config;
    private readonly AudioEngine? _engine;
    private readonly DeviceMonitor? _deviceMonitor;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);

    private List<AudioDevice> _lastDevices = [];
    private AudioDevice? _selectedDevice;
    private bool _isPaused;
    private bool _isUpdatingDeviceList;
    private bool _allowShowDisplay;
    private bool _suppressAutoStartEvent;
    private bool _cleanedUp;
    private volatile bool _needsDeviceRescan = true;
    private volatile bool _refreshRequestedAgain;

    private sealed record RefreshResult(
        IReadOnlyList<AudioDevice> Devices,
        AudioDevice? Target,
        DeviceBinding? UpdatedBinding,
        string BadgeText,
        string DetailText,
        Color AccentColor);

    /// <summary>
    /// 無參數建構子，供 Visual Studio WinForms 設計工具載入。
    /// </summary>
    public MainForm() : this(null)
    {
    }

    public MainForm(IConfigStore? configStore)
    {
        InitializeComponent();

        if (IsDesignTime())
        {
            return;
        }

        _configStore = configStore ?? new JsonConfigStore();
        _config = _configStore.Load();
        _engine = new AudioEngine();
        _deviceMonitor = new DeviceMonitor();

        var appIcon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath)
            ?? SystemIcons.Application;
        Icon = appIcon;
        TrayIcon.Icon = appIcon;

        // 自 AudioLockConstants 與設定檔同步數值範圍、步進與背景重試計時器間隔
        // Synchronize numeric bounds, step increments, and retry timer interval from AudioLockConstants & loaded config
        FrequencyInput.Minimum = (decimal)AudioLockConstants.MinFrequencyHz;
        FrequencyInput.Maximum = (decimal)AudioLockConstants.MaxFrequencyHz;
        FrequencyInput.Increment = AudioLockConstants.FrequencyUiStepHz;
        FrequencyInput.Value = (decimal)_config.KeepAlive.FrequencyHz;

        LevelInput.Minimum = (decimal)AudioLockConstants.MinLevelDb;
        LevelInput.Maximum = (decimal)AudioLockConstants.MaxLevelDb;
        LevelInput.Increment = AudioLockConstants.LevelUiStepDb;
        LevelInput.Value = (decimal)_config.KeepAlive.LevelDb;

        RetryTimer.Interval = _config.RetryIntervalMs;

        InitializeBackgroundLocking();
    }

    private bool IsDesignTime()
        => LicenseManager.UsageMode == LicenseUsageMode.Designtime || DesignMode;

    /// <summary>
    /// 執行期間啟動時直接常駐系統匣，避免主視窗短暫閃爍；於 Visual Studio 設計工具中則保持可見。
    /// Suppresses initial window visibility at runtime for flash-free tray startup while staying visible in VS Designer.
    /// </summary>
    protected override void SetVisibleCore(bool value)
    {
        if (IsDesignTime())
        {
            base.SetVisibleCore(value);
            return;
        }

        base.SetVisibleCore(_allowShowDisplay && value);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        if (!IsDesignTime())
        {
            NativeWindowTheme.ApplyLightTheme(Handle);
        }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);

        if (!IsDesignTime())
        {
            Invalidate(true);
        }
    }

    private void InitializeBackgroundLocking()
    {
        if (_deviceMonitor is null || _engine is null)
        {
            return;
        }

        // 先建立視窗控制代碼，確保在隱藏於系統匣時也能透過 BeginInvoke 即時更新畫面
        _ = Handle;

        _suppressAutoStartEvent = true;
        AutoStartCheckBox.Checked = StartupManager.IsAutoStartEnabled();
        _suppressAutoStartEvent = false;

        TrayIcon.Visible = true;
        _deviceMonitor.Changed += OnDeviceOrPowerChanged;
        _engine.PlaybackStopped += OnPlaybackStopped;

        _ = RefreshAsync(forceRescan: true);
        RetryTimer.Start();
    }

    private void MainForm_Resize(object? sender, EventArgs e)
    {
        if (IsDesignTime())
        {
            return;
        }

        if (WindowState == FormWindowState.Minimized)
        {
            ShowInTaskbar = false;
            Hide();
            TrayIcon.Visible = true;
        }
    }

    private void MainForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        CleanupResources();
    }

    private void RetryTimer_Tick(object? sender, EventArgs e)
    {
        if (_cleanedUp || _isPaused)
        {
            return;
        }

        // 已穩定鎖定且串流讀取心跳正常、未收到裝置異動通知時，直接略過不呼叫任何 COM/WASAPI
        if (!_needsDeviceRescan && _selectedDevice is not null && _engine?.IsHealthyPlaying == true)
        {
            return;
        }

        _ = RefreshAsync(forceRescan: false);
    }

    private void DeviceComboBox_SelectionChangeCommitted(object? sender, EventArgs e)
    {
        if (_isUpdatingDeviceList || _config is null || _configStore is null)
        {
            return;
        }

        if (DeviceComboBox.SelectedItem is not AudioDevice device)
        {
            return;
        }

        // 僅有使用者手動切換下拉選單時，才覆寫使用者偏好裝置
        _selectedDevice = device;
        _config.BoundDevice = DeviceBinding.FromDevice(device, isUserPreferred: true);
        _configStore.Save(_config);

        if (_isPaused)
        {
            UpdateStatusUi("已暫停", "已暫停輸出訊號", AccentSlate);
        }

        _needsDeviceRescan = true;
        _ = RefreshAsync(forceRescan: false);
    }

    private void DeviceComboBox_DropDownClosed(object? sender, EventArgs e)
    {
        if (IsDesignTime() || _cleanedUp || IsDisposed || !IsHandleCreated)
        {
            return;
        }

        // 若使用者展開清單後按 Esc 或點擊外部取消（未觸發 SelectionChangeCommitted），還原為目前實際鎖定/等待狀態
        BeginInvoke(() =>
        {
            if (!_cleanedUp && !IsDisposed && !Equals(DeviceComboBox.SelectedItem as AudioDevice, _selectedDevice))
            {
                SelectDeviceInComboBox(_selectedDevice);
            }
        });
    }

    private void ApplyButton_Click(object? sender, EventArgs e)
    {
        if (_config is null || _configStore is null)
        {
            return;
        }

        FrequencyInput.CommitEdit();
        LevelInput.CommitEdit();

        _config.KeepAlive = (_config.KeepAlive with
        {
            FrequencyHz = (double)FrequencyInput.Value,
            LevelDb = (double)LevelInput.Value
        }).Sanitize();

        _configStore.Save(_config);

        if (_isPaused)
        {
            UpdateStatusUi("已暫停", "已暫停輸出訊號（設定已儲存）", AccentSlate);
            return;
        }

        _ = RefreshAsync(forceRescan: false);
    }

    private void AutoStartCheckBox_CheckedChanged(object? sender, EventArgs e)
    {
        if (IsDesignTime() || _suppressAutoStartEvent)
        {
            return;
        }

        StartupManager.SetAutoStart(AutoStartCheckBox.Checked);
    }

    private void OpenConfigButton_Click(object? sender, EventArgs e)
    {
        if (_configStore is null || _config is null)
        {
            return;
        }

        try
        {
            if (!File.Exists(_configStore.ConfigFilePath))
            {
                _configStore.Save(_config);
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = _configStore.ConfigFilePath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"無法開啟設定檔：{_configStore.ConfigFilePath}\n{ex.Message}",
                "AudioLocker",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void ToggleButton_Click(object? sender, EventArgs e)
    {
        _isPaused = !_isPaused;

        var label = _isPaused ? "恢復鎖定" : "暫停鎖定";
        ToggleButton.Text = label;
        ToggleMenuItem.Text = label;

        if (_isPaused)
        {
            UpdateStatusUi("已暫停", "已暫停輸出訊號", AccentSlate);
        }

        _ = RefreshAsync(forceRescan: false);
    }

    private void ShowMenuItem_Click(object? sender, EventArgs e)
    {
        RestoreFromTray();
    }

    private void ExitMenuItem_Click(object? sender, EventArgs e)
    {
        CleanupResources();
        Application.Exit();
    }

    private void TrayIcon_MouseDoubleClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            RestoreFromTray();
        }
    }

    private void OnDeviceOrPowerChanged()
    {
        _needsDeviceRescan = true;
        ScheduleRefreshOnUiThread();
    }

    private void OnPlaybackStopped()
    {
        if (_cleanedUp || _isPaused)
        {
            return;
        }

        // 播放被外部 ASIO / WASAPI Exclusive 中斷時，立即在背景釋放舊控制代碼並更新狀態，後續交由 RetryTimer 溫和重試避免高頻搶佔
        _ = Task.Run(() =>
        {
            if (_cleanedUp)
            {
                return;
            }

            _engine?.ReleaseIfUnhealthy();
            ScheduleRefreshOnUiThread();
        });
    }

    private void ScheduleRefreshOnUiThread()
    {
        if (_cleanedUp || IsDisposed || !IsHandleCreated)
        {
            return;
        }

        try
        {
            BeginInvoke(() =>
            {
                if (!_cleanedUp && !IsDisposed)
                {
                    _ = RefreshAsync(forceRescan: false);
                }
            });
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void RestoreFromTray()
    {
        _allowShowDisplay = true;
        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    /// <summary>
    /// 將所有裝置列舉、比對與 WASAPI 啟動／停止排入單一背景佇列執行，避免跨執行緒 COM 呼叫卡死 STA UI 執行緒。
    /// Serializes all Core Audio COM enumeration and WASAPI start/stop operations onto a background thread-pool worker
    /// to keep the WinForms STA UI thread completely responsive.
    /// </summary>
    private async Task RefreshAsync(bool forceRescan)
    {
        if (_cleanedUp || IsDisposed || _config is null || _configStore is null || _engine is null)
        {
            return;
        }

        if (forceRescan)
        {
            _needsDeviceRescan = true;
        }

        if (!await _refreshGate.WaitAsync(0))
        {
            _refreshRequestedAgain = true;
            return;
        }

        try
        {
            do
            {
                _refreshRequestedAgain = false;

                if (_cleanedUp || IsDisposed)
                {
                    return;
                }

                var boundSnapshot = _config.BoundDevice;
                var keepAliveSnapshot = _config.KeepAlive;
                var isPausedSnapshot = _isPaused;
                _needsDeviceRescan = false;

                var result = await Task.Run(() => ExecuteRefreshWork(boundSnapshot, keepAliveSnapshot, isPausedSnapshot));

                if (_cleanedUp || IsDisposed)
                {
                    return;
                }

                // 若背景執行期間使用者已手動切換偏好裝置，丟棄舊快照結果並立即重新評估，絕不覆蓋使用者設定
                if (_config.BoundDevice != boundSnapshot)
                {
                    _refreshRequestedAgain = true;
                    continue;
                }

                if (result.UpdatedBinding is not null && result.UpdatedBinding != _config.BoundDevice)
                {
                    _config.BoundDevice = result.UpdatedBinding;
                    _configStore.Save(_config);
                }

                if (!_lastDevices.SequenceEqual(result.Devices))
                {
                    _lastDevices = [.. result.Devices];
                    SyncDeviceComboBox(result.Target);
                }
                else
                {
                    SelectDeviceInComboBox(result.Target);
                }

                _selectedDevice = result.Target;
                UpdateStatusUi(result.BadgeText, result.DetailText, result.AccentColor);
            }
            while (_refreshRequestedAgain && !_cleanedUp && !IsDisposed);
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private RefreshResult ExecuteRefreshWork(
        DeviceBinding? boundSnapshot,
        KeepAliveOptions keepAliveSnapshot,
        bool isPausedSnapshot)
    {
        IReadOnlyList<AudioDevice> currentDevices;
        try
        {
            currentDevices = DeviceMonitor.GetActiveOutputDevices();
        }
        catch (Exception ex)
        {
            _needsDeviceRescan = true;
            return new RefreshResult(
                _lastDevices,
                null,
                null,
                "發生錯誤",
                $"查詢裝置失敗：{ex.Message}",
                AccentRed);
        }

        DeviceBinding? updatedBinding = null;
        AudioDevice? target;

        if (boundSnapshot is not null)
        {
            target = boundSnapshot.ResolveMatch(currentDevices);
            if (target is not null)
            {
                var matchedBinding = DeviceBinding.FromDevice(target, isUserPreferred: boundSnapshot.IsUserPreferred);
                if (matchedBinding != boundSnapshot)
                {
                    // USB 換孔或驅動重裝導致 ID 變更時，自動更新並保留使用者偏好標記
                    updatedBinding = matchedBinding;
                }
            }
        }
        else
        {
            var defaultDevice = DeviceMonitor.TryGetDefaultOutputDevice();
            target = defaultDevice is not null
                ? currentDevices.FirstOrDefault(d => d == defaultDevice) ?? currentDevices.FirstOrDefault()
                : currentDevices.FirstOrDefault();

            if (target is not null)
            {
                updatedBinding = DeviceBinding.FromDevice(target, isUserPreferred: false);
            }
        }

        if (target is null)
        {
            _engine?.Stop();
            var detail = boundSnapshot is not null
                ? $"等待裝置連線：{boundSnapshot.DisplayName}"
                : "找不到可用的音訊輸出裝置";
            var badge = boundSnapshot is not null ? "等待裝置" : "無可用裝置";
            return new RefreshResult(currentDevices, null, updatedBinding, badge, detail, AccentAmber);
        }

        if (isPausedSnapshot)
        {
            _engine?.Stop();
            return new RefreshResult(currentDevices, target, updatedBinding, "已暫停", "已暫停輸出訊號", AccentSlate);
        }

        try
        {
            _engine!.StartOrEnsure(target, keepAliveSnapshot);
            var detail = $"WASAPI 共用模式｜{keepAliveSnapshot.FrequencyHz:0.#} Hz / {keepAliveSnapshot.LevelDb:0.#} dBFS";
            return new RefreshResult(currentDevices, target, updatedBinding, "已鎖定", detail, AccentGreen);
        }
        catch (DeviceBusyException)
        {
            return new RefreshResult(
                currentDevices,
                target,
                updatedBinding,
                "獨佔讓出",
                "外部程式（ASIO / 獨佔模式）使用中，結束後自動恢復鎖定",
                AccentAmber);
        }
        catch (Exception ex)
        {
            _needsDeviceRescan = true;
            return new RefreshResult(currentDevices, target, updatedBinding, "重試中", $"連線重試中：{ex.Message}", AccentRed);
        }
    }

    private void SyncDeviceComboBox(AudioDevice? selected)
    {
        _isUpdatingDeviceList = true;
        DeviceComboBox.BeginUpdate();
        try
        {
            DeviceComboBox.Items.Clear();
            foreach (var device in _lastDevices)
            {
                DeviceComboBox.Items.Add(device);
            }

            ApplyComboBoxSelection(selected);
        }
        finally
        {
            DeviceComboBox.EndUpdate();
            _isUpdatingDeviceList = false;
        }
    }

    private void SelectDeviceInComboBox(AudioDevice? selected)
    {
        _isUpdatingDeviceList = true;
        try
        {
            ApplyComboBoxSelection(selected);
        }
        finally
        {
            _isUpdatingDeviceList = false;
        }
    }

    private void ApplyComboBoxSelection(AudioDevice? selected)
    {
        bool changed = false;

        if (selected is not null)
        {
            int index = DeviceComboBox.Items.IndexOf(selected);
            if (DeviceComboBox.SelectedIndex != index)
            {
                DeviceComboBox.SelectedIndex = index;
                changed = true;
            }

            if (DeviceComboBox.PlaceholderText.Length != 0)
            {
                DeviceComboBox.PlaceholderText = string.Empty;
                changed = true;
            }
        }
        else
        {
            // 明確重設 SelectedIndex = -1，避免 ComboBox 自動跳到其他音訊裝置（如螢幕音訊）
            if (DeviceComboBox.SelectedIndex != -1)
            {
                DeviceComboBox.SelectedIndex = -1;
                changed = true;
            }

            var placeholder = _config?.BoundDevice is not null
                ? $"{_config.BoundDevice.DisplayName}（未連線）"
                : "找不到可用的音訊輸出裝置";
            if (DeviceComboBox.PlaceholderText != placeholder)
            {
                DeviceComboBox.PlaceholderText = placeholder;
                changed = true;
            }
        }

        if (changed)
        {
            DeviceComboBox.Invalidate();
        }
    }

    private void UpdateStatusUi(string badgeText, string detailText, Color accentColor)
    {
        if (StatusBadge.BadgeText != badgeText)
        {
            StatusBadge.BadgeText = badgeText;
        }

        if (StatusBadge.AccentColor != accentColor)
        {
            StatusBadge.AccentColor = accentColor;
        }

        if (StatusDetailLabel.Text != detailText)
        {
            StatusDetailLabel.Text = detailText;
        }

        // NotifyIcon.Text 上限為 63 字元 (Windows Shell API 限制)
        // Enforce Windows Shell NOTIFYICONDATA 63-character tooltip limit
        var trayText = _selectedDevice is not null
            ? $"AudioLocker - {badgeText} {_selectedDevice.FriendlyName}"
            : $"AudioLocker - {badgeText}";
        if (trayText.Length > AudioLockConstants.NotifyIconMaxTextLength)
        {
            trayText = trayText[..AudioLockConstants.NotifyIconMaxTextLength];
        }

        if (TrayIcon.Text != trayText)
        {
            TrayIcon.Text = trayText;
        }
    }

    private void CleanupResources()
    {
        if (_cleanedUp)
        {
            return;
        }

        _cleanedUp = true;
        RetryTimer?.Stop();

        if (_deviceMonitor is not null)
        {
            _deviceMonitor.Changed -= OnDeviceOrPowerChanged;
            _deviceMonitor.Dispose();
        }

        if (_engine is not null)
        {
            _engine.PlaybackStopped -= OnPlaybackStopped;
            _engine.Dispose();
        }

        if (TrayIcon is not null)
        {
            TrayIcon.Visible = false;
        }
    }
}
