using Microsoft.Win32;
using NAudio.CoreAudioApi;

namespace AudioLocker;

/// <summary>
/// 事件驅動的音訊裝置與系統電源狀態監視器，於開機就緒、USB 熱插拔與休眠喚醒時發出即時通知。
/// Event-driven Windows Core Audio endpoint and system power-resume monitor using NAudio 3's
/// managed <see cref="MMDeviceNotificationClient"/> for zero-polling hotplug and sleep/wake detection.
/// </summary>
public sealed class DeviceMonitor : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator;
    private readonly MMDeviceNotificationClient _notificationClient;
    private bool _disposed;

    /// <summary>
    /// 當音訊端點新增、移除、狀態改變、預設輸出變更或系統自休眠喚醒時觸發（於背景執行緒呼叫）。
    /// Raised (on a background COM or system thread) when render endpoints change or Windows resumes from sleep.
    /// </summary>
    public event Action? Changed;

    public DeviceMonitor()
    {
        _enumerator = new MMDeviceEnumerator();

        // 停用預設 SynchronizationContext 封送，維持於背景執行緒接收事件並由 MainForm 統一排程至背景佇列
        // Disable SynchronizationContext marshaling so callbacks stay off the UI thread; MainForm serializes updates
        _notificationClient = _enumerator.CreateNotificationClient(useSynchronizationContext: false);
        _notificationClient.DeviceStateChanged += OnEndpointChanged;
        _notificationClient.DeviceAdded += OnEndpointChanged;
        _notificationClient.DeviceRemoved += OnEndpointChanged;
        _notificationClient.DefaultDeviceChanged += OnDefaultDeviceChanged;
        // 刻意不訂閱 PropertyValueChanged（高頻音量／峰值通知），避免無謂的 COM 重新列舉

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    /// <summary>
    /// 列舉目前所有啟用中的音訊播放端點。應於背景執行緒（MTA）呼叫以避免阻塞 UI。
    /// Enumerates all currently active render endpoints. Call from a background thread to avoid STA UI marshaling stalls.
    /// </summary>
    public static IReadOnlyList<AudioDevice> GetActiveOutputDevices()
    {
        using var enumerator = new MMDeviceEnumerator();
        var collection = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);

        var devices = new List<AudioDevice>(collection.Count);
        foreach (var mmDevice in collection)
        {
            using (mmDevice)
            {
                devices.Add(ToAudioDevice(mmDevice));
            }
        }

        return devices;
    }

    /// <summary>
    /// 嘗試取得目前 Windows 預設的多媒體音訊輸出裝置。
    /// Attempts to query the current Windows default multimedia render endpoint.
    /// </summary>
    public static AudioDevice? TryGetDefaultOutputDevice()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            if (!enumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia))
            {
                return null;
            }

            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            return device.State == DeviceState.Active ? ToAudioDevice(device) : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 依裝置 ID 取得處於啟用狀態的原生 <see cref="MMDevice"/>；呼叫端負責呼叫 <c>Dispose()</c>。
    /// Retrieves an active native <see cref="MMDevice"/> by endpoint ID; the caller owns disposal.
    /// </summary>
    public static MMDevice? TryGetActiveMmDevice(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return null;
        }

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            var device = enumerator.GetDevice(deviceId);
            if (device.State == DeviceState.Active)
            {
                return device;
            }

            device.Dispose();
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static AudioDevice ToAudioDevice(MMDevice mmDevice)
    {
        var id = mmDevice.ID;
        var rawFriendly = SafeRead(() => mmDevice.FriendlyName);
        var friendlyName = DeviceBinding.IsValidIdentifier(rawFriendly) ? rawFriendly! : id;

        return new AudioDevice(id, friendlyName);
    }

    private static string? SafeRead(Func<string> getter)
    {
        try
        {
            return getter();
        }
        catch
        {
            // 部分虛擬音訊裝置可能缺少特定 PropertyStore 欄位，安全回傳 null
            // Some virtual audio drivers omit certain PropertyStore keys; safely return null
            return null;
        }
    }

    private void OnEndpointChanged(object? sender, EventArgs e) => Changed?.Invoke();

    private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEventArgs e)
    {
        if (e.Flow == DataFlow.Render)
        {
            Changed?.Invoke();
        }
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Changed?.Invoke();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;

        _notificationClient.DeviceStateChanged -= OnEndpointChanged;
        _notificationClient.DeviceAdded -= OnEndpointChanged;
        _notificationClient.DeviceRemoved -= OnEndpointChanged;
        _notificationClient.DefaultDeviceChanged -= OnDefaultDeviceChanged;

        try
        {
            _notificationClient.Dispose();
        }
        catch
        {
            // 程式結束時若底層 COM 物件已卸載則安全忽略 / Safely ignore COM teardown race on exit
        }

        _enumerator.Dispose();
    }
}
