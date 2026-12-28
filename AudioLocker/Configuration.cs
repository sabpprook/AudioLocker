using System.Text.Json;
using Microsoft.Win32;

namespace AudioLocker;

/// <summary>
/// 設定儲存介面，隔離組態讀寫實作以利維護與擴充。
/// Configuration persistence interface decoupling settings storage from UI and audio engine logic.
/// </summary>
public interface IConfigStore
{
    string ConfigFilePath { get; }
    AppConfig Load();
    void Save(AppConfig config);
}

/// <summary>
/// 以原子寫入（Atomic Write）方式將設定保存為 JSON（預設位於 <c>%LocalAppData%\AudioLocker\config.json</c>）。
/// 首次啟動時若無 JSON 設定檔，會自動遷移舊版 <c>HKCU\Software\AudioLocker</c> 登錄檔紀錄。
/// Crash-safe JSON configuration store using write-temp-then-atomic-rename persistence,
/// with automatic one-time migration from legacy <c>HKCU\Software\AudioLocker</c> registry values.
/// </summary>
public sealed class JsonConfigStore : IConfigStore
{
    private const string LegacyRegistryPath = @"Software\AudioLocker";
    private const string LegacyDeviceIdValue = "DeviceId";
    private const string LegacyDeviceNameValue = "DeviceName";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string ConfigFilePath { get; }

    public JsonConfigStore(string? configFilePath = null)
    {
        ConfigFilePath = string.IsNullOrWhiteSpace(configFilePath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AudioLocker",
                "config.json")
            : configFilePath;
    }

    public AppConfig Load()
    {
        if (File.Exists(ConfigFilePath))
        {
            try
            {
                var json = File.ReadAllText(ConfigFilePath);
                var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                return (config ?? new AppConfig()).Sanitize();
            }
            catch
            {
                // 設定檔損毀時回退至安全預設值 / Fall back to safe defaults if JSON is corrupted
                return new AppConfig().Sanitize();
            }
        }

        var migrated = new AppConfig
        {
            BoundDevice = TryLoadLegacyRegistryBinding()
        }.Sanitize();

        Save(migrated);
        return migrated;
    }

    public void Save(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        try
        {
            var sanitized = config.Sanitize();
            var directory = Path.GetDirectoryName(ConfigFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // 先寫入暫存檔再原子覆蓋目標檔，避免重開機或異常斷電造成設定檔空白損毀
            // Write to a temporary file first, then atomically replace target file to prevent corruption on sudden reboot/power loss
            var json = JsonSerializer.Serialize(sanitized, JsonOptions);
            var tempPath = ConfigFilePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, ConfigFilePath, overwrite: true);
        }
        catch
        {
            // 設定檔寫入失敗不應中斷主程式防休眠運作 / Do not crash the application on transient file I/O errors
        }
    }

    private static DeviceBinding? TryLoadLegacyRegistryBinding()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(LegacyRegistryPath, writable: false);
            var id = key?.GetValue(LegacyDeviceIdValue) as string;
            if (!DeviceBinding.IsValidIdentifier(id))
            {
                return null;
            }

            var name = key?.GetValue(LegacyDeviceNameValue) as string;
            return new DeviceBinding(id, DeviceBinding.IsValidIdentifier(name) ? name : id);
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// 管理 Windows 使用者層級（HKCU）開機自動啟動登錄檔項目。
/// Manages per-user Windows auto-start registration under <c>HKCU\...\CurrentVersion\Run</c>.
/// </summary>
public static class StartupManager
{
    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValue = "AudioLocker";

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: false);
            var value = key?.GetValue(StartupValue) as string;
            return !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }

    public static void SetAutoStart(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunRegistryPath);
            if (key is null)
            {
                return;
            }

            if (enabled)
            {
                // Single-File EXE 必須使用 Environment.ProcessPath 並加上雙引號，相容含空白路徑
                // Single-file published EXEs require Environment.ProcessPath (quoted for paths with spaces)
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(StartupValue, $"\"{exePath}\"", RegistryValueKind.String);
                }
            }
            else
            {
                key.DeleteValue(StartupValue, throwOnMissingValue: false);
            }
        }
        catch
        {
            // 忽略權限不足或登錄檔存取異常 / Ignore registry permission errors safely
        }
    }
}
