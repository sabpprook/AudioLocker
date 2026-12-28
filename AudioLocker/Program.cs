namespace AudioLocker;

/// <summary>
/// 應用程式進入點，負責單一執行個體檢查與啟動主視窗。
/// Application entry point handling single-instance enforcement and launching the main form.
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // 透過具名 Mutex 防止重複啟動多個背景常駐程序
        // Enforce single running instance via a session-local named mutex
        using var mutex = new Mutex(
            initiallyOwned: true,
            name: AudioLockConstants.SingleInstanceMutexName,
            out bool createdNew);

        if (!createdNew)
        {
            MessageBox.Show(
                "AudioLocker 已在背景執行中，請從工作列右下角的系統匣圖示開啟。",
                "AudioLocker",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        // 初始化 WinForms 環境（自動套用 csproj 中的 PerMonitorV2 High DPI 設定）
        // Initialize WinForms runtime configuration (including PerMonitorV2 High DPI mode)
        ApplicationConfiguration.Initialize();
        IConfigStore configStore = new JsonConfigStore();
        Application.Run(new MainForm(configStore));
    }
}
