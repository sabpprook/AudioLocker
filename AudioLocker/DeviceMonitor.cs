using Microsoft.Win32;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace AudioLocker;

/// <summary>
/// 事件驅動的音訊裝置與系統電源狀態監視器，於開機就緒、USB 熱插拔與休眠喚醒時發出即時通知。
/// Event-driven Windows Core Audio endpoint and system power-resume monitor for zero-polling
/// hotplug, device state transition, and sleep/wake detection.
/// </summary>
public sealed class DeviceMonitor : IMMNotificationClient, IDisposable
{
    private readonly MMDeviceEnumerator _enumerator;
    private bool _disposed;

    /// <summary>
    /// 當音訊端點新增、移除、狀態改變、預設輸出變更或系統自休眠喚醒時觸發（於背景執行緒呼叫）。
    /// Raised (on a background COM or system thread) when render endpoints change or Windows resumes from sleep.
    /// </summary>
    public event Action? Changed;

    public DeviceMonitor()
    {
        _enumerator = new MMDeviceEnumerator();
        _enumerator.RegisterEndpointNotificationCallback(this);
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
        var rawDeviceFriendly = SafeRead(() => mmDevice.DeviceFriendlyName);

        var friendlyName = DeviceBinding.IsValidIdentifier(rawFriendly) ? rawFriendly! : id;
        var deviceFriendlyName = DeviceBinding.IsValidIdentifier(rawDeviceFriendly) ? rawDeviceFriendly! : "";

        return new AudioDevice(id, friendlyName, deviceFriendlyName);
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

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Changed?.Invoke();
        }
    }

    public void OnDeviceStateChanged(string deviceId, DeviceState newState) => Changed?.Invoke();

    public void OnDeviceAdded(string pwstrDeviceId) => Changed?.Invoke();

    public void OnDeviceRemoved(string deviceId) => Changed?.Invoke();

    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow == DataFlow.Render)
        {
            Changed?.Invoke();
        }
    }

    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key)
    {
        // 刻意忽略高頻觸發的音量／峰值屬性變更通知，避免不必要的 COM 重新列舉與效能損耗
        // Deliberately ignore noisy property-change callbacks (volume/meter updates) to prevent redundant enumerations
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;

        try
        {
            _enumerator.UnregisterEndpointNotificationCallback(this);
        }
        catch
        {
            // 程式結束時若底層 COM 物件已卸載則安全忽略 / Safely ignore COM teardown race on exit
        }

        _enumerator.Dispose();
    }
}
