#nullable enable

namespace AudioLocker;

partial class MainForm
{
    private System.ComponentModel.IContainer? components = null;

    private Label TitleLabel = null!;
    private Label SubtitleLabel = null!;
    private StatusBadge StatusBadge = null!;

    private ModernCardPanel DeviceCard = null!;
    private Label DeviceSectionLabel = null!;
    private ModernComboBox DeviceComboBox = null!;
    private Label StatusDetailLabel = null!;

    private ModernCardPanel SignalCard = null!;
    private Label SignalSectionLabel = null!;
    private Label FrequencyLabel = null!;
    private ModernNumericUpDown FrequencyInput = null!;
    private Label LevelLabel = null!;
    private ModernNumericUpDown LevelInput = null!;
    private ModernButton ApplyButton = null!;

    private CheckBox AutoStartCheckBox = null!;
    private ModernButton OpenConfigButton = null!;
    private ModernButton ToggleButton = null!;

    private System.Windows.Forms.Timer RetryTimer = null!;
    private NotifyIcon TrayIcon = null!;
    private ContextMenuStrip TrayMenu = null!;
    private ToolStripMenuItem ShowMenuItem = null!;
    private ToolStripMenuItem ToggleMenuItem = null!;
    private ToolStripMenuItem OpenConfigMenuItem = null!;
    private ToolStripSeparator MenuSeparator = null!;
    private ToolStripMenuItem ExitMenuItem = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CleanupResources();
            components?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        TitleLabel = new Label();
        SubtitleLabel = new Label();
        StatusBadge = new AudioLocker.StatusBadge();
        DeviceCard = new AudioLocker.ModernCardPanel();
        DeviceSectionLabel = new Label();
        DeviceComboBox = new AudioLocker.ModernComboBox();
        StatusDetailLabel = new Label();
        SignalCard = new AudioLocker.ModernCardPanel();
        SignalSectionLabel = new Label();
        FrequencyLabel = new Label();
        FrequencyInput = new AudioLocker.ModernNumericUpDown();
        LevelLabel = new Label();
        LevelInput = new AudioLocker.ModernNumericUpDown();
        ApplyButton = new AudioLocker.ModernButton();
        AutoStartCheckBox = new CheckBox();
        OpenConfigButton = new AudioLocker.ModernButton();
        ToggleButton = new AudioLocker.ModernButton();
        RetryTimer = new System.Windows.Forms.Timer(components);
        TrayIcon = new NotifyIcon(components);
        TrayMenu = new ContextMenuStrip(components);
        ShowMenuItem = new ToolStripMenuItem();
        ToggleMenuItem = new ToolStripMenuItem();
        OpenConfigMenuItem = new ToolStripMenuItem();
        MenuSeparator = new ToolStripSeparator();
        ExitMenuItem = new ToolStripMenuItem();

        DeviceCard.SuspendLayout();
        SignalCard.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)FrequencyInput).BeginInit();
        ((System.ComponentModel.ISupportInitialize)LevelInput).BeginInit();
        TrayMenu.SuspendLayout();
        SuspendLayout();

        // TitleLabel
        TitleLabel.AutoSize = true;
        TitleLabel.Font = new Font("Microsoft JhengHei UI", 13F, FontStyle.Bold);
        TitleLabel.ForeColor = Color.FromArgb(31, 35, 40);
        TitleLabel.Location = new Point(16, 14);
        TitleLabel.Name = "TitleLabel";
        TitleLabel.Size = new Size(118, 24);
        TitleLabel.TabIndex = 0;
        TitleLabel.Text = "AudioLocker";

        // SubtitleLabel
        SubtitleLabel.AutoSize = true;
        SubtitleLabel.Font = new Font("Microsoft JhengHei UI", 8.5F);
        SubtitleLabel.ForeColor = Color.FromArgb(89, 99, 110);
        SubtitleLabel.Location = new Point(18, 40);
        SubtitleLabel.Name = "SubtitleLabel";
        SubtitleLabel.Size = new Size(118, 15);
        SubtitleLabel.TabIndex = 1;
        SubtitleLabel.Text = "DAC 防休眠鎖定工具";

        // StatusBadge
        StatusBadge.AccentColor = Color.FromArgb(26, 127, 55);
        StatusBadge.BadgeText = "初始化中";
        StatusBadge.Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold);
        StatusBadge.Location = new Point(314, 21);
        StatusBadge.Name = "StatusBadge";
        StatusBadge.Size = new Size(110, 26);
        StatusBadge.SurfaceBackColor = Color.FromArgb(246, 248, 250);
        StatusBadge.TabIndex = 2;

        // DeviceCard
        DeviceCard.BackColor = Color.Transparent;
        DeviceCard.BorderColor = Color.FromArgb(209, 217, 224);
        DeviceCard.Controls.Add(StatusDetailLabel);
        DeviceCard.Controls.Add(DeviceComboBox);
        DeviceCard.Controls.Add(DeviceSectionLabel);
        DeviceCard.CornerRadius = 10;
        DeviceCard.FillColor = Color.White;
        DeviceCard.Location = new Point(16, 68);
        DeviceCard.Name = "DeviceCard";
        DeviceCard.Size = new Size(408, 100);
        DeviceCard.TabIndex = 3;

        // DeviceSectionLabel
        DeviceSectionLabel.AutoSize = true;
        DeviceSectionLabel.BackColor = Color.White;
        DeviceSectionLabel.Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold);
        DeviceSectionLabel.ForeColor = Color.FromArgb(89, 99, 110);
        DeviceSectionLabel.Location = new Point(14, 12);
        DeviceSectionLabel.Name = "DeviceSectionLabel";
        DeviceSectionLabel.Size = new Size(76, 15);
        DeviceSectionLabel.TabIndex = 0;
        DeviceSectionLabel.Text = "音訊輸出裝置";

        // DeviceComboBox
        DeviceComboBox.ArrowColor = Color.FromArgb(89, 99, 110);
        DeviceComboBox.BackColor = Color.White;
        DeviceComboBox.BaseItemHeight = 24;
        DeviceComboBox.BorderColor = Color.FromArgb(209, 217, 224);
        DeviceComboBox.CornerRadius = 6;
        DeviceComboBox.DrawMode = DrawMode.OwnerDrawFixed;
        DeviceComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        DeviceComboBox.FlatStyle = FlatStyle.Flat;
        DeviceComboBox.FocusBorderColor = Color.FromArgb(9, 105, 218);
        DeviceComboBox.ForeColor = Color.FromArgb(31, 35, 40);
        DeviceComboBox.HighlightColor = Color.FromArgb(221, 244, 255);
        DeviceComboBox.HighlightForeColor = Color.FromArgb(9, 105, 218);
        DeviceComboBox.Location = new Point(14, 34);
        DeviceComboBox.Name = "DeviceComboBox";
        DeviceComboBox.PlaceholderColor = Color.FromArgb(129, 139, 152);
        DeviceComboBox.PlaceholderText = "";
        DeviceComboBox.Size = new Size(380, 30);
        DeviceComboBox.TabIndex = 1;
        DeviceComboBox.SelectionChangeCommitted += DeviceComboBox_SelectionChangeCommitted;
        DeviceComboBox.DropDownClosed += DeviceComboBox_DropDownClosed;

        // StatusDetailLabel
        StatusDetailLabel.AutoEllipsis = true;
        StatusDetailLabel.BackColor = Color.White;
        StatusDetailLabel.Font = new Font("Microsoft JhengHei UI", 8.5F);
        StatusDetailLabel.ForeColor = Color.FromArgb(89, 99, 110);
        StatusDetailLabel.Location = new Point(14, 72);
        StatusDetailLabel.Name = "StatusDetailLabel";
        StatusDetailLabel.Size = new Size(380, 18);
        StatusDetailLabel.TabIndex = 2;
        StatusDetailLabel.Text = "WASAPI 共用模式｜初始化中...";

        // SignalCard
        SignalCard.BackColor = Color.Transparent;
        SignalCard.BorderColor = Color.FromArgb(209, 217, 224);
        SignalCard.Controls.Add(ApplyButton);
        SignalCard.Controls.Add(LevelInput);
        SignalCard.Controls.Add(LevelLabel);
        SignalCard.Controls.Add(FrequencyInput);
        SignalCard.Controls.Add(FrequencyLabel);
        SignalCard.Controls.Add(SignalSectionLabel);
        SignalCard.CornerRadius = 10;
        SignalCard.FillColor = Color.White;
        SignalCard.Location = new Point(16, 180);
        SignalCard.Name = "SignalCard";
        SignalCard.Size = new Size(408, 96);
        SignalCard.TabIndex = 4;

        // SignalSectionLabel
        SignalSectionLabel.AutoSize = true;
        SignalSectionLabel.BackColor = Color.White;
        SignalSectionLabel.Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold);
        SignalSectionLabel.ForeColor = Color.FromArgb(89, 99, 110);
        SignalSectionLabel.Location = new Point(14, 12);
        SignalSectionLabel.Name = "SignalSectionLabel";
        SignalSectionLabel.Size = new Size(76, 15);
        SignalSectionLabel.TabIndex = 0;
        SignalSectionLabel.Text = "訊號參數設定";

        // FrequencyLabel
        FrequencyLabel.AutoSize = true;
        FrequencyLabel.BackColor = Color.White;
        FrequencyLabel.Font = new Font("Microsoft JhengHei UI", 8.5F);
        FrequencyLabel.ForeColor = Color.FromArgb(31, 35, 40);
        FrequencyLabel.Location = new Point(14, 33);
        FrequencyLabel.Name = "FrequencyLabel";
        FrequencyLabel.Size = new Size(57, 15);
        FrequencyLabel.TabIndex = 1;
        FrequencyLabel.Text = "頻率 (Hz)";

        // FrequencyInput
        FrequencyInput.BorderColor = Color.FromArgb(209, 217, 224);
        FrequencyInput.ButtonHoverColor = Color.FromArgb(239, 242, 245);
        FrequencyInput.CornerRadius = 6;
        FrequencyInput.DecimalPlaces = 1;
        FrequencyInput.FillColor = Color.White;
        FrequencyInput.FocusBorderColor = Color.FromArgb(9, 105, 218);
        FrequencyInput.Font = new Font("Microsoft JhengHei UI", 9F);
        FrequencyInput.ForeColor = Color.FromArgb(31, 35, 40);
        FrequencyInput.Increment = new decimal(new int[] { 5, 0, 0, 0 });
        FrequencyInput.Location = new Point(14, 52);
        FrequencyInput.Maximum = new decimal(new int[] { 20000, 0, 0, 0 });
        FrequencyInput.Minimum = new decimal(new int[] { 10, 0, 0, 0 });
        FrequencyInput.Name = "FrequencyInput";
        FrequencyInput.Size = new Size(136, 30);
        FrequencyInput.SymbolColor = Color.FromArgb(89, 99, 110);
        FrequencyInput.TabIndex = 2;
        FrequencyInput.Value = new decimal(new int[] { 600, 0, 0, 65536 });

        // LevelLabel
        LevelLabel.AutoSize = true;
        LevelLabel.BackColor = Color.White;
        LevelLabel.Font = new Font("Microsoft JhengHei UI", 8.5F);
        LevelLabel.ForeColor = Color.FromArgb(31, 35, 40);
        LevelLabel.Location = new Point(166, 33);
        LevelLabel.Name = "LevelLabel";
        LevelLabel.Size = new Size(69, 15);
        LevelLabel.TabIndex = 3;
        LevelLabel.Text = "音量 (dBFS)";

        // LevelInput
        LevelInput.BorderColor = Color.FromArgb(209, 217, 224);
        LevelInput.ButtonHoverColor = Color.FromArgb(239, 242, 245);
        LevelInput.CornerRadius = 6;
        LevelInput.DecimalPlaces = 1;
        LevelInput.FillColor = Color.White;
        LevelInput.FocusBorderColor = Color.FromArgb(9, 105, 218);
        LevelInput.Font = new Font("Microsoft JhengHei UI", 9F);
        LevelInput.ForeColor = Color.FromArgb(31, 35, 40);
        LevelInput.Increment = new decimal(new int[] { 1, 0, 0, 0 });
        LevelInput.Location = new Point(166, 52);
        LevelInput.Maximum = new decimal(new int[] { 10, 0, 0, -2147483648 });
        LevelInput.Minimum = new decimal(new int[] { 140, 0, 0, -2147483648 });
        LevelInput.Name = "LevelInput";
        LevelInput.Size = new Size(136, 30);
        LevelInput.SymbolColor = Color.FromArgb(89, 99, 110);
        LevelInput.TabIndex = 4;
        LevelInput.Value = new decimal(new int[] { 1000, 0, 0, -2147418112 });

        // ApplyButton
        ApplyButton.BorderColor = Color.Transparent;
        ApplyButton.BorderThickness = 0F;
        ApplyButton.CornerRadius = 6;
        ApplyButton.Cursor = Cursors.Hand;
        ApplyButton.FlatStyle = FlatStyle.Flat;
        ApplyButton.Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold);
        ApplyButton.ForeColor = Color.White;
        ApplyButton.HoverBackColor = Color.FromArgb(26, 127, 55);
        ApplyButton.Location = new Point(318, 52);
        ApplyButton.Name = "ApplyButton";
        ApplyButton.NormalBackColor = Color.FromArgb(31, 136, 61);
        ApplyButton.PressedBackColor = Color.FromArgb(22, 108, 46);
        ApplyButton.Size = new Size(76, 30);
        ApplyButton.TabIndex = 5;
        ApplyButton.Text = "套用";
        ApplyButton.UseVisualStyleBackColor = false;
        ApplyButton.Click += ApplyButton_Click;

        // AutoStartCheckBox
        AutoStartCheckBox.AutoSize = true;
        AutoStartCheckBox.ForeColor = Color.FromArgb(31, 35, 40);
        AutoStartCheckBox.Location = new Point(18, 297);
        AutoStartCheckBox.Name = "AutoStartCheckBox";
        AutoStartCheckBox.Size = new Size(99, 19);
        AutoStartCheckBox.TabIndex = 5;
        AutoStartCheckBox.Text = "開機自動啟動";
        AutoStartCheckBox.UseVisualStyleBackColor = true;
        AutoStartCheckBox.CheckedChanged += AutoStartCheckBox_CheckedChanged;

        // OpenConfigButton
        OpenConfigButton.BorderColor = Color.FromArgb(209, 217, 224);
        OpenConfigButton.BorderThickness = 1F;
        OpenConfigButton.CornerRadius = 6;
        OpenConfigButton.Cursor = Cursors.Hand;
        OpenConfigButton.FlatStyle = FlatStyle.Flat;
        OpenConfigButton.Font = new Font("Microsoft JhengHei UI", 9F);
        OpenConfigButton.ForeColor = Color.FromArgb(31, 35, 40);
        OpenConfigButton.HoverBackColor = Color.FromArgb(239, 242, 245);
        OpenConfigButton.Location = new Point(244, 291);
        OpenConfigButton.Name = "OpenConfigButton";
        OpenConfigButton.NormalBackColor = Color.White;
        OpenConfigButton.PressedBackColor = Color.FromArgb(230, 234, 238);
        OpenConfigButton.Size = new Size(82, 32);
        OpenConfigButton.TabIndex = 6;
        OpenConfigButton.Text = "設定檔";
        OpenConfigButton.UseVisualStyleBackColor = false;
        OpenConfigButton.Click += OpenConfigButton_Click;

        // ToggleButton
        ToggleButton.BorderColor = Color.FromArgb(209, 217, 224);
        ToggleButton.BorderThickness = 1F;
        ToggleButton.CornerRadius = 6;
        ToggleButton.Cursor = Cursors.Hand;
        ToggleButton.FlatStyle = FlatStyle.Flat;
        ToggleButton.Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold);
        ToggleButton.ForeColor = Color.FromArgb(31, 35, 40);
        ToggleButton.HoverBackColor = Color.FromArgb(239, 242, 245);
        ToggleButton.Location = new Point(334, 291);
        ToggleButton.Name = "ToggleButton";
        ToggleButton.NormalBackColor = Color.White;
        ToggleButton.PressedBackColor = Color.FromArgb(230, 234, 238);
        ToggleButton.Size = new Size(90, 32);
        ToggleButton.TabIndex = 7;
        ToggleButton.Text = "暫停鎖定";
        ToggleButton.UseVisualStyleBackColor = false;
        ToggleButton.Click += ToggleButton_Click;

        // RetryTimer
        RetryTimer.Interval = 2000;
        RetryTimer.Tick += RetryTimer_Tick;

        // TrayMenu
        TrayMenu.Items.AddRange(new ToolStripItem[]
        {
            ShowMenuItem,
            ToggleMenuItem,
            OpenConfigMenuItem,
            MenuSeparator,
            ExitMenuItem
        });
        TrayMenu.Name = "TrayMenu";
        TrayMenu.Size = new Size(141, 98);

        // ShowMenuItem
        ShowMenuItem.Name = "ShowMenuItem";
        ShowMenuItem.Size = new Size(140, 22);
        ShowMenuItem.Text = "顯示主視窗";
        ShowMenuItem.Click += ShowMenuItem_Click;

        // ToggleMenuItem
        ToggleMenuItem.Name = "ToggleMenuItem";
        ToggleMenuItem.Size = new Size(140, 22);
        ToggleMenuItem.Text = "暫停鎖定";
        ToggleMenuItem.Click += ToggleButton_Click;

        // OpenConfigMenuItem
        OpenConfigMenuItem.Name = "OpenConfigMenuItem";
        OpenConfigMenuItem.Size = new Size(140, 22);
        OpenConfigMenuItem.Text = "開啟設定檔";
        OpenConfigMenuItem.Click += OpenConfigButton_Click;

        // MenuSeparator
        MenuSeparator.Name = "MenuSeparator";
        MenuSeparator.Size = new Size(137, 6);

        // ExitMenuItem
        ExitMenuItem.Name = "ExitMenuItem";
        ExitMenuItem.Size = new Size(140, 22);
        ExitMenuItem.Text = "結束程式";
        ExitMenuItem.Click += ExitMenuItem_Click;

        // TrayIcon
        TrayIcon.ContextMenuStrip = TrayMenu;
        TrayIcon.Text = "AudioLocker - DAC 防休眠鎖定工具";
        TrayIcon.Visible = false;
        TrayIcon.MouseDoubleClick += TrayIcon_MouseDoubleClick;

        // MainForm
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(246, 248, 250);
        ClientSize = new Size(440, 344);
        Controls.Add(ToggleButton);
        Controls.Add(OpenConfigButton);
        Controls.Add(AutoStartCheckBox);
        Controls.Add(SignalCard);
        Controls.Add(DeviceCard);
        Controls.Add(StatusBadge);
        Controls.Add(SubtitleLabel);
        Controls.Add(TitleLabel);
        Font = new Font("Microsoft JhengHei UI", 9F);
        ForeColor = Color.FromArgb(31, 35, 40);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Name = "MainForm";
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        Text = "AudioLocker";
        FormClosed += MainForm_FormClosed;
        Resize += MainForm_Resize;

        DeviceCard.ResumeLayout(false);
        DeviceCard.PerformLayout();
        SignalCard.ResumeLayout(false);
        SignalCard.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)FrequencyInput).EndInit();
        ((System.ComponentModel.ISupportInitialize)LevelInput).EndInit();
        TrayMenu.ResumeLayout(false);
        ResumeLayout(false);
        PerformLayout();
    }
}
