using System.Text.RegularExpressions;

namespace AudioLocker;

/// <summary>
/// 代表一個處於啟用狀態的 Windows Core Audio (WASAPI) 音訊輸出端點。
/// Represents an active Windows Core Audio (WASAPI) render endpoint device.
/// </summary>
/// <param name="Id">Windows MMDevice 端點唯一識別碼 / Endpoint GUID string.</param>
/// <param name="FriendlyName">完整顯示名稱（例如「喇叭 (Amanero Combo768)」）/ Full endpoint friendly name.</param>
/// <param name="DeviceFriendlyName">底層介面卡名稱（例如「Amanero Combo768」）/ Underlying audio adapter name.</param>
public sealed record AudioDevice(
    string Id,
    string FriendlyName,
    string DeviceFriendlyName = "")
{
    public bool Equals(AudioDevice? other)
        => other is not null && string.Equals(Id, other.Id, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode()
        => StringComparer.OrdinalIgnoreCase.GetHashCode(Id);

    public override string ToString() => FriendlyName;
}

/// <summary>
/// 音訊裝置綁定紀錄，支援 USB 換孔重新編號或驅動重裝後的自動識別，並保證絕不誤匹配其他裝置。
/// Persistent audio device binding record supporting automatic recovery across USB port changes
/// or driver reinstalls while strictly preventing false matches against unrelated devices.
/// </summary>
public sealed partial record DeviceBinding(
    string? DeviceId,
    string? FriendlyName,
    string? DeviceFriendlyName = null,
    bool IsUserPreferred = false)
{
    /// <summary>
    /// 匹配 Windows 因更換 USB 連接埠而在括號內或開頭自動加上之編號前綴（例如 "2- "）。
    /// Matches Windows USB port-enumeration numeric prefixes (such as "2- ") at start or after '('.
    /// </summary>
    [GeneratedRegex(@"(?<=^|\()\d+-\s*", RegexOptions.CultureInvariant)]
    private static partial Regex UsbPortPrefixRegex();

    /// <summary>
    /// 供介面顯示的裝置名稱（優先取完整端點名稱）。
    /// Human-readable display name for UI status and offline placeholders.
    /// </summary>
    public string DisplayName
        => IsValidIdentifier(FriendlyName)
            ? FriendlyName!
            : IsValidIdentifier(DeviceFriendlyName)
                ? DeviceFriendlyName!
                : DeviceId ?? "(未知裝置)";

    /// <summary>
    /// 由執行期 <see cref="AudioDevice"/> 建立綁定資訊。
    /// Creates a <see cref="DeviceBinding"/> snapshot from a live <see cref="AudioDevice"/>.
    /// </summary>
    public static DeviceBinding FromDevice(AudioDevice device, bool isUserPreferred = false)
    {
        ArgumentNullException.ThrowIfNull(device);
        return new DeviceBinding(
            device.Id,
            device.FriendlyName,
            IsValidIdentifier(device.DeviceFriendlyName) ? device.DeviceFriendlyName : null,
            isUserPreferred);
    }

    /// <summary>
    /// 依三層嚴格優先順序比對同一實體音訊輸出端點：
    /// 1. <c>DeviceId</c> 完全相同（最快、最精確）
    /// 2. <c>FriendlyName</c> 完全相同（處理驅動重裝後端點 GUID 變更）
    /// 3. 唯一的正規化 <c>FriendlyName</c>（僅忽略 USB 換孔數字前綴，如「喇叭 (2- Amanero Combo768)」）
    /// Resolves the bound device against currently active endpoints using a strict 3-tier strategy:
    /// (1) exact <c>DeviceId</c>, (2) exact <c>FriendlyName</c>, (3) unique USB-prefix-normalized <c>FriendlyName</c>.
    /// Deliberately avoids NAudio's <c>InstanceId</c> (which returns literal "Unknown" on standard endpoints)
    /// and bare <c>DeviceFriendlyName</c> (which collides across multiple HDMI/DP monitors on the same GPU).
    /// </summary>
    public AudioDevice? ResolveMatch(IReadOnlyList<AudioDevice> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);

        // Tier 1: Exact MMDevice Endpoint ID match
        if (IsValidIdentifier(DeviceId))
        {
            var byId = devices.FirstOrDefault(d =>
                string.Equals(d.Id, DeviceId, StringComparison.OrdinalIgnoreCase));
            if (byId is not null)
            {
                return byId;
            }
        }

        // Tier 2 & 3: Exact FriendlyName match, then unique USB-port-normalized FriendlyName match
        if (IsValidIdentifier(FriendlyName))
        {
            var byFriendly = devices.FirstOrDefault(d =>
                IsValidIdentifier(d.FriendlyName)
                && string.Equals(d.FriendlyName, FriendlyName, StringComparison.OrdinalIgnoreCase));
            if (byFriendly is not null)
            {
                return byFriendly;
            }

            var normFriendly = NormalizeUsbName(FriendlyName);
            if (!string.IsNullOrEmpty(normFriendly))
            {
                var uniqueByNormFriendly = FindUnique(
                    devices,
                    d => IsValidIdentifier(d.FriendlyName)
                        && string.Equals(NormalizeUsbName(d.FriendlyName), normFriendly, StringComparison.OrdinalIgnoreCase));
                if (uniqueByNormFriendly is not null)
                {
                    return uniqueByNormFriendly;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 確認識別字串非空白且非 NAudio 預設佔位字串 <c>"Unknown"</c>。
    /// Checks that an identifier is non-empty and not NAudio's fallback literal <c>"Unknown"</c>.
    /// </summary>
    internal static bool IsValidIdentifier(string? value)
        => !string.IsNullOrWhiteSpace(value)
            && !string.Equals(value.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase);

    private static AudioDevice? FindUnique(IReadOnlyList<AudioDevice> devices, Func<AudioDevice, bool> predicate)
    {
        AudioDevice? match = null;
        int count = 0;
        foreach (var device in devices)
        {
            if (predicate(device))
            {
                match = device;
                count++;
                if (count > 1)
                {
                    return null;
                }
            }
        }

        return count == 1 ? match : null;
    }

    private static string NormalizeUsbName(string? name)
    {
        if (!IsValidIdentifier(name))
        {
            return string.Empty;
        }

        return UsbPortPrefixRegex().Replace(name!.Trim(), string.Empty).Trim();
    }
}

/// <summary>
/// 防休眠正弦波訊號與 WASAPI 緩衝設定（預設值引用自 <see cref="AudioLockConstants"/>）。
/// Keep-alive sine wave synthesis and WASAPI buffer configuration options (defaults defined in <see cref="AudioLockConstants"/>).
/// </summary>
public sealed record KeepAliveOptions(
    double FrequencyHz = AudioLockConstants.DefaultFrequencyHz,
    double LevelDb = AudioLockConstants.DefaultLevelDb,
    int FadeInMs = AudioLockConstants.DefaultFadeInMs,
    int LatencyMs = AudioLockConstants.DefaultLatencyMs)
{
    /// <summary>
    /// 將所有參數限制於 <see cref="AudioLockConstants"/> 定義的安全範圍內，防止手動編輯 JSON 時輸入異常值。
    /// Clamps all option values to the safe ranges defined in <see cref="AudioLockConstants"/>.
    /// </summary>
    public KeepAliveOptions Sanitize() => new(
        FrequencyHz: double.IsFinite(FrequencyHz)
            ? Math.Clamp(FrequencyHz, AudioLockConstants.MinFrequencyHz, AudioLockConstants.MaxFrequencyHz)
            : AudioLockConstants.DefaultFrequencyHz,
        LevelDb: double.IsFinite(LevelDb)
            ? Math.Clamp(LevelDb, AudioLockConstants.MinLevelDb, AudioLockConstants.MaxLevelDb)
            : AudioLockConstants.DefaultLevelDb,
        FadeInMs: Math.Clamp(FadeInMs, AudioLockConstants.MinFadeInMs, AudioLockConstants.MaxFadeInMs),
        LatencyMs: Math.Clamp(LatencyMs, AudioLockConstants.MinLatencyMs, AudioLockConstants.MaxLatencyMs));
}

/// <summary>
/// 應用程式完整組態結構（對應 <c>config.json</c>）。
/// Root application configuration model persisted to <c>config.json</c>.
/// </summary>
public sealed class AppConfig
{
    public KeepAliveOptions KeepAlive { get; set; } = new();
    public DeviceBinding? BoundDevice { get; set; }
    public int RetryIntervalMs { get; set; } = AudioLockConstants.DefaultRetryIntervalMs;

    /// <summary>
    /// 校正並正規化整份設定結構。
    /// Validates and normalizes all nested configuration properties.
    /// </summary>
    public AppConfig Sanitize()
    {
        KeepAlive = (KeepAlive ?? new KeepAliveOptions()).Sanitize();
        RetryIntervalMs = Math.Clamp(
            RetryIntervalMs,
            AudioLockConstants.MinRetryIntervalMs,
            AudioLockConstants.MaxRetryIntervalMs);
        return this;
    }
}
