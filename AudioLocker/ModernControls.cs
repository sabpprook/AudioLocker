using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;

namespace AudioLocker;

/// <summary>
/// Windows 10/11 原生淺色標題列、標題列底色與視窗圓角 DWM 外觀設定工具（GitHub Primer Light）。
/// Windows 10/11 Desktop Window Manager (DWM) helper applying light title bars, Primer canvas caption color, and rounded corners.
/// </summary>
internal static class NativeWindowTheme
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;
    private const int DwmwcpRound = 2;

    // Win32 COLORREF 格式為 0x00BBGGRR
    private const int PrimerCanvasColorRef = 0x00FAF8F6; // #F6F8FA
    private const int PrimerInkColorRef = 0x0028231F;    // #1F2328

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int attribute,
        ref int attributeValue,
        int attributeSize);

    public static void ApplyLightTheme(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            int useDark = 0;
            _ = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));

            int corner = DwmwcpRound;
            _ = DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref corner, sizeof(int));

            int captionColor = PrimerCanvasColorRef;
            _ = DwmSetWindowAttribute(handle, DwmwaCaptionColor, ref captionColor, sizeof(int));

            int textColor = PrimerInkColorRef;
            _ = DwmSetWindowAttribute(handle, DwmwaTextColor, ref textColor, sizeof(int));
        }
        catch
        {
            // 舊版 Windows 不支援該 DWM 屬性時靜默略過
        }
    }
}

/// <summary>
/// High DPI 繪圖縮放與圓角幾何路徑輔助類別。
/// High-DPI GDI+ coordinate scaling and rounded-rectangle path helpers.
/// </summary>
internal static class GraphicsExtensions
{
    public static float ScaleF(Control control, float logicalPx)
        => logicalPx * (control.DeviceDpi / 96f);

    public static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0f || rect.Width <= 0f || rect.Height <= 0f)
        {
            path.AddRectangle(rect);
            return path;
        }

        float diameter = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        var arc = new RectangleF(rect.Location, new SizeF(diameter, diameter));

        path.AddArc(arc, 180, 90);
        arc.X = rect.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = rect.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = rect.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Color ResolveSurfaceColor(Control? parent)
    {
        var color = (parent as ModernCardPanel)?.FillColor
            ?? parent?.BackColor
            ?? Color.FromArgb(246, 248, 250);
        return color.A < 255 ? Color.FromArgb(246, 248, 250) : color;
    }
}

/// <summary>
/// 圓角卡片容器控制項（GitHub Primer Light），支援 PerMonitorV2 High DPI 縮放與 Visual Studio 設計工具即時預覽。
/// Rounded card container control (GitHub Primer Light) with PerMonitorV2 High-DPI scaling and Visual Studio Designer support.
/// </summary>
public sealed class ModernCardPanel : Panel
{
    private int _cornerRadius = 10;
    private Color _fillColor = Color.FromArgb(255, 255, 255);
    private Color _borderColor = Color.FromArgb(209, 217, 224);

    [Category("外觀")]
    [Description("卡片四個角落的圓角半徑（邏輯像素，將自動隨 DPI 縮放）。")]
    [DefaultValue(10)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = Math.Max(0, value); Invalidate(); }
    }

    [Category("外觀")]
    [Description("卡片內部填滿顏色。")]
    [DefaultValue(typeof(Color), "255, 255, 255")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color FillColor
    {
        get => _fillColor;
        set { _fillColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("卡片外框顏色。")]
    [DefaultValue(typeof(Color), "209, 217, 224")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color BorderColor
    {
        get => _borderColor;
        set { _borderColor = value; Invalidate(); }
    }

    public ModernCardPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.Transparent;
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        float borderWidth = GraphicsExtensions.ScaleF(this, 1f);
        float half = borderWidth * 0.5f;
        float radius = GraphicsExtensions.ScaleF(this, _cornerRadius);
        var rect = new RectangleF(half, half, Width - borderWidth - 0.5f, Height - borderWidth - 0.5f);

        using var path = GraphicsExtensions.CreateRoundedRect(rect, radius);
        using var fillBrush = new SolidBrush(_fillColor);
        using var borderPen = new Pen(_borderColor, borderWidth);

        e.Graphics.FillPath(fillBrush, path);
        e.Graphics.DrawPath(borderPen, path);
    }
}

/// <summary>
/// 支援圓角、滑鼠懸停／按下互動回饋與 High DPI 縮放的現代化扁平按鈕（GitHub Primer Light）。
/// Rounded flat-style button supporting hover/pressed states and PerMonitorV2 High-DPI scaling (GitHub Primer Light).
/// </summary>
public sealed class ModernButton : Button
{
    private int _cornerRadius = 6;
    private Color _normalBackColor = Color.FromArgb(31, 136, 61);
    private Color _hoverBackColor = Color.FromArgb(26, 127, 55);
    private Color _pressedBackColor = Color.FromArgb(22, 108, 46);
    private Color _borderColor = Color.Transparent;
    private float _borderThickness;

    private bool _isHovered;
    private bool _isPressed;

    [Category("外觀")]
    [Description("按鈕圓角半徑（邏輯像素，將自動隨 DPI 縮放）。")]
    [DefaultValue(6)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = Math.Max(0, value); Invalidate(); }
    }

    [Category("外觀")]
    [Description("按鈕一般狀態的背景顏色。")]
    [DefaultValue(typeof(Color), "31, 136, 61")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color NormalBackColor
    {
        get => _normalBackColor;
        set { _normalBackColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("滑鼠懸停時的背景顏色。")]
    [DefaultValue(typeof(Color), "26, 127, 55")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color HoverBackColor
    {
        get => _hoverBackColor;
        set { _hoverBackColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("按鈕按下時的背景顏色。")]
    [DefaultValue(typeof(Color), "22, 108, 46")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color PressedBackColor
    {
        get => _pressedBackColor;
        set { _pressedBackColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("按鈕外框顏色。")]
    [DefaultValue(typeof(Color), "Transparent")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color BorderColor
    {
        get => _borderColor;
        set { _borderColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("按鈕外框粗細（邏輯像素，設為 0 表示不顯示外框）。")]
    [DefaultValue(0f)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public float BorderThickness
    {
        get => _borderThickness;
        set { _borderThickness = Math.Max(0f, value); Invalidate(); }
    }

    public ModernButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        ResizeRedraw = true;
        ForeColor = Color.White;
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _isHovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _isHovered = false;
        _isPressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left)
        {
            _isPressed = true;
            Invalidate();
        }

        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _isPressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(GraphicsExtensions.ResolveSurfaceColor(Parent));

        var fill = !Enabled
            ? Color.FromArgb(239, 242, 245)
            : _isPressed
                ? _pressedBackColor
                : _isHovered
                    ? _hoverBackColor
                    : _normalBackColor;

        float scaledBorder = GraphicsExtensions.ScaleF(this, _borderThickness);
        float inset = scaledBorder > 0f ? scaledBorder * 0.5f + 0.5f : 0.5f;
        float radius = GraphicsExtensions.ScaleF(this, _cornerRadius);
        var rect = new RectangleF(inset, inset, Width - inset * 2f - 0.5f, Height - inset * 2f - 0.5f);

        using var path = GraphicsExtensions.CreateRoundedRect(rect, radius);
        using var fillBrush = new SolidBrush(fill);
        g.FillPath(fillBrush, path);

        if (scaledBorder > 0f && _borderColor.A > 0)
        {
            using var pen = new Pen(_borderColor, scaledBorder);
            g.DrawPath(pen, path);
        }

        var textColor = Enabled ? ForeColor : Color.FromArgb(129, 139, 152);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            ClientRectangle,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

/// <summary>
/// 膠囊狀語意狀態徽章控制項（含狀態指示圓點、半透明染色背景與 High DPI 縮放）。
/// Pill-shaped semantic status badge control with status indicator dot, tinted fill, and High-DPI scaling.
/// </summary>
public sealed class StatusBadge : Control
{
    private string _badgeText = "初始化中";
    private Color _accentColor = Color.FromArgb(26, 127, 55);
    private Color _surfaceBackColor = Color.FromArgb(246, 248, 250);

    [Category("外觀")]
    [Description("徽章顯示的狀態文字。")]
    [DefaultValue("初始化中")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public string BadgeText
    {
        get => _badgeText;
        set
        {
            var next = value ?? string.Empty;
            if (_badgeText != next)
            {
                _badgeText = next;
                Invalidate();
            }
        }
    }

    [Category("外觀")]
    [Description("徽章的強調色（同時套用於圓點、文字與半透明底色）。")]
    [DefaultValue(typeof(Color), "26, 127, 55")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color AccentColor
    {
        get => _accentColor;
        set
        {
            if (_accentColor != value)
            {
                _accentColor = value;
                Invalidate();
            }
        }
    }

    [Category("外觀")]
    [Description("徽章外部背景色，用於消除圓角邊緣鋸齒。")]
    [DefaultValue(typeof(Color), "246, 248, 250")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color SurfaceBackColor
    {
        get => _surfaceBackColor;
        set { _surfaceBackColor = value; Invalidate(); }
    }

    public StatusBadge()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Size = new Size(104, 26);
        Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold);
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_surfaceBackColor);

        float borderWidth = GraphicsExtensions.ScaleF(this, 1f);
        float half = borderWidth * 0.5f;
        var rect = new RectangleF(half, half, Width - borderWidth - 0.5f, Height - borderWidth - 0.5f);
        float radius = (Height - borderWidth) / 2f;

        using var path = GraphicsExtensions.CreateRoundedRect(rect, radius);
        using var fillBrush = new SolidBrush(Color.FromArgb(26, _accentColor));
        using var borderPen = new Pen(Color.FromArgb(80, _accentColor), borderWidth);
        using var dotBrush = new SolidBrush(_accentColor);

        g.FillPath(fillBrush, path);
        g.DrawPath(borderPen, path);

        float dotSize = GraphicsExtensions.ScaleF(this, 7f);
        float dotX = GraphicsExtensions.ScaleF(this, 11f);
        float dotY = (Height - dotSize) / 2f;
        g.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);

        int textLeft = LogicalToDeviceUnits(23);
        int textRightPad = LogicalToDeviceUnits(8);
        var textRect = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft - textRightPad), Height);
        TextRenderer.DrawText(
            g,
            _badgeText,
            Font,
            textRect,
            _accentColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>
/// 圓角自繪下拉選單（GitHub Primer Light，採用離屏雙重緩衝消除 Win32 原生閃爍，含向量箭頭、離線預留文字與 High DPI 縮放）。
/// Flicker-free off-screen double-buffered rounded ComboBox (GitHub Primer Light) with vector chevron, placeholder text, and High-DPI scaling.
/// </summary>
public sealed class ModernComboBox : ComboBox
{
    private const int WmEraseBkgnd = 0x0014;

    private int _cornerRadius = 6;
    private int _baseItemHeight = 24;
    private Color _borderColor = Color.FromArgb(209, 217, 224);
    private Color _focusBorderColor = Color.FromArgb(9, 105, 218);
    private Color _arrowColor = Color.FromArgb(89, 99, 110);
    private Color _highlightColor = Color.FromArgb(221, 244, 255);
    private Color _highlightForeColor = Color.FromArgb(9, 105, 218);
    private string _placeholderText = string.Empty;
    private Color _placeholderColor = Color.FromArgb(129, 139, 152);
    private bool _isHovered;

    [Category("外觀")]
    [Description("下拉選單圓角半徑（邏輯像素，將自動隨 DPI 縮放）。")]
    [DefaultValue(6)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = Math.Max(0, value); Invalidate(); }
    }

    [Category("外觀")]
    [Description("邏輯像素的項目高度（96 DPI 基準，會自動隨目前顯示器 DPI 縮放）。")]
    [DefaultValue(24)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public int BaseItemHeight
    {
        get => _baseItemHeight;
        set
        {
            _baseItemHeight = Math.Clamp(value, 14, 64);
            ApplyScaledItemHeight();
        }
    }

    [Category("外觀")]
    [Description("一般狀態的外框顏色。")]
    [DefaultValue(typeof(Color), "209, 217, 224")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color BorderColor
    {
        get => _borderColor;
        set { _borderColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("焦點、展開或滑鼠懸停時的外框顏色。")]
    [DefaultValue(typeof(Color), "9, 105, 218")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color FocusBorderColor
    {
        get => _focusBorderColor;
        set { _focusBorderColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("右側下拉箭頭顏色。")]
    [DefaultValue(typeof(Color), "89, 99, 110")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color ArrowColor
    {
        get => _arrowColor;
        set { _arrowColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("展開清單中選取項目的反白背景色。")]
    [DefaultValue(typeof(Color), "221, 244, 255")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color HighlightColor
    {
        get => _highlightColor;
        set { _highlightColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("展開清單中選取項目的文字顏色。")]
    [DefaultValue(typeof(Color), "9, 105, 218")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color HighlightForeColor
    {
        get => _highlightForeColor;
        set { _highlightForeColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("尚未選取項目時顯示的預留文字。")]
    [DefaultValue("")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public string PlaceholderText
    {
        get => _placeholderText;
        set
        {
            var next = value ?? string.Empty;
            if (_placeholderText != next)
            {
                _placeholderText = next;
                Invalidate();
            }
        }
    }

    [Category("外觀")]
    [Description("預留文字的顯示顏色。")]
    [DefaultValue(typeof(Color), "129, 139, 152")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color PlaceholderColor
    {
        get => _placeholderColor;
        set { _placeholderColor = value; Invalidate(); }
    }

    public ModernComboBox()
    {
        SetStyle(
            ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;

        DrawMode = DrawMode.OwnerDrawFixed;
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        ItemHeight = _baseItemHeight;
        BackColor = Color.FromArgb(255, 255, 255);
        ForeColor = Color.FromArgb(31, 35, 40);
        Cursor = Cursors.Hand;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyScaledItemHeight();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        ApplyScaledItemHeight();
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _isHovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _isHovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnSelectedIndexChanged(EventArgs e)
    {
        base.OnSelectedIndexChanged(e);
        Invalidate();
    }

    protected override void OnDropDownClosed(EventArgs e)
    {
        base.OnDropDownClosed(e);
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        // 未展開下拉清單時忽略滑鼠滾輪，避免誤觸更改使用者綁定的音訊裝置
        if (!DroppedDown)
        {
            if (e is HandledMouseEventArgs handled)
            {
                handled.Handled = true;
            }

            return;
        }

        base.OnMouseWheel(e);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        var isDropdownItem = (e.State & DrawItemState.ComboBoxEdit) != DrawItemState.ComboBoxEdit;
        var isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        var isHighlighted = isDropdownItem && isSelected;
        var bgColor = isHighlighted ? _highlightColor : BackColor;
        var fgColor = isHighlighted ? _highlightForeColor : ForeColor;

        using var bgBrush = new SolidBrush(bgColor);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        if (e.Index >= 0 && e.Index < Items.Count)
        {
            int leftPad = LogicalToDeviceUnits(8);
            int rightPad = LogicalToDeviceUnits(4);
            var text = GetItemText(Items[e.Index]);
            var textRect = new Rectangle(
                e.Bounds.X + leftPad,
                e.Bounds.Y,
                Math.Max(0, e.Bounds.Width - leftPad - rightPad),
                e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                text,
                Font,
                textRect,
                fgColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        // 由雙重緩衝的 OnPaint 一次完成背景與本體繪製，避免原生底色閃爍
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        DrawCustomChrome(e.Graphics);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmEraseBkgnd)
        {
            m.Result = 1;
            return;
        }

        base.WndProc(ref m);
    }

    private void ApplyScaledItemHeight()
    {
        int scaled = Math.Max(16, LogicalToDeviceUnits(_baseItemHeight));
        if (ItemHeight != scaled)
        {
            ItemHeight = scaled;
        }
    }

    private void DrawCustomChrome(Graphics g)
    {
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(GraphicsExtensions.ResolveSurfaceColor(Parent));

        float borderWidth = GraphicsExtensions.ScaleF(this, 1f);
        float half = borderWidth * 0.5f;
        float radius = GraphicsExtensions.ScaleF(this, _cornerRadius);
        var rect = new RectangleF(half, half, Width - borderWidth - 0.5f, Height - borderWidth - 0.5f);
        var borderColor = Focused || DroppedDown || _isHovered ? _focusBorderColor : _borderColor;

        using var path = GraphicsExtensions.CreateRoundedRect(rect, radius);
        using var fillBrush = new SolidBrush(BackColor);
        using var borderPen = new Pen(borderColor, borderWidth);

        g.FillPath(fillBrush, path);
        g.DrawPath(borderPen, path);

        bool hasSelection = SelectedIndex >= 0 && SelectedItem is not null;
        string displayText = hasSelection ? GetItemText(SelectedItem) ?? string.Empty : _placeholderText;
        Color textColor = !Enabled
            ? Color.FromArgb(129, 139, 152)
            : hasSelection
                ? ForeColor
                : _placeholderColor;

        int textLeft = LogicalToDeviceUnits(10);
        int textRightReserve = LogicalToDeviceUnits(28);
        var textRect = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft - textRightReserve), Height);
        TextRenderer.DrawText(
            g,
            displayText,
            Font,
            textRect,
            textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

        // 右側向量下拉箭頭（隨 DPI 縮放）
        float centerX = Width - GraphicsExtensions.ScaleF(this, 16f);
        float centerY = Height / 2f;
        float armX = GraphicsExtensions.ScaleF(this, 4f);
        float armY = GraphicsExtensions.ScaleF(this, 2f);
        using var arrowPen = new Pen(
            Focused || DroppedDown ? _focusBorderColor : _arrowColor,
            GraphicsExtensions.ScaleF(this, 1.6f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        g.DrawLines(arrowPen,
        [
            new PointF(centerX - armX, centerY - armY),
            new PointF(centerX, centerY + armY),
            new PointF(centerX + armX, centerY - armY)
        ]);
    }
}

/// <summary>
/// 圓角數值微調控制項（GitHub Primer Light，內建 − / + 步進按鈕、實作 <see cref="ISupportInitialize"/> 相容 VS 設計工具並支援 High DPI 縮放）。
/// Rounded numeric stepper control (GitHub Primer Light) with integrated −/+ buttons, <see cref="ISupportInitialize"/> Designer support, and High-DPI scaling.
/// </summary>
[DefaultEvent(nameof(ValueChanged))]
[DefaultProperty(nameof(Value))]
public sealed class ModernNumericUpDown : Control, ISupportInitialize
{
    private const int LogicalButtonWidth = 26;

    private readonly TextBox _textBox;

    private bool _initializing;
    private decimal _minimum = 0m;
    private decimal _maximum = 100m;
    private decimal _increment = 1m;
    private int _decimalPlaces = 1;
    private decimal _value = 0m;

    private int _cornerRadius = 6;
    private Color _fillColor = Color.FromArgb(255, 255, 255);
    private Color _borderColor = Color.FromArgb(209, 217, 224);
    private Color _focusBorderColor = Color.FromArgb(9, 105, 218);
    private Color _buttonHoverColor = Color.FromArgb(239, 242, 245);
    private Color _symbolColor = Color.FromArgb(89, 99, 110);

    private int _hoveredButton; // 0: none, -1: minus, 1: plus
    private int _pressedButton;
    private bool _isHovered;

    [Category("行為")]
    [Description("當數值變更時引發。")]
    public event EventHandler? ValueChanged;

    [Category("資料")]
    [Description("允許輸入的最小值。")]
    [DefaultValue(typeof(decimal), "0")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public decimal Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            if (!_initializing && _minimum <= _maximum && _value < _minimum)
            {
                Value = _minimum;
            }
        }
    }

    [Category("資料")]
    [Description("允許輸入的最大值。")]
    [DefaultValue(typeof(decimal), "100")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public decimal Maximum
    {
        get => _maximum;
        set
        {
            _maximum = value;
            if (!_initializing && _minimum <= _maximum && _value > _maximum)
            {
                Value = _maximum;
            }
        }
    }

    [Category("資料")]
    [Description("每次點擊 − / + 按鈕或滾動滑鼠滾輪時的增減量。")]
    [DefaultValue(typeof(decimal), "1")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public decimal Increment
    {
        get => _increment;
        set => _increment = Math.Max(0.01m, value);
    }

    [Category("外觀")]
    [Description("顯示的小數位數（0 至 4）。")]
    [DefaultValue(1)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public int DecimalPlaces
    {
        get => _decimalPlaces;
        set
        {
            _decimalPlaces = Math.Clamp(value, 0, 4);
            UpdateTextBoxValue();
        }
    }

    [Category("資料")]
    [Description("目前的數值。")]
    [DefaultValue(typeof(decimal), "0")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public decimal Value
    {
        get => _value;
        set
        {
            if (_initializing)
            {
                _value = value;
                return;
            }

            ApplyValue(value, raiseEvent: true);
        }
    }

    [Category("外觀")]
    [Description("控制項圓角半徑（邏輯像素，將自動隨 DPI 縮放）。")]
    [DefaultValue(6)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = Math.Max(0, value); Invalidate(); }
    }

    [Category("外觀")]
    [Description("輸入框內部填滿顏色。")]
    [DefaultValue(typeof(Color), "255, 255, 255")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color FillColor
    {
        get => _fillColor;
        set
        {
            _fillColor = value;
            if (_textBox is not null)
            {
                _textBox.BackColor = value;
            }

            Invalidate();
        }
    }

    [Category("外觀")]
    [Description("一般狀態的外框顏色。")]
    [DefaultValue(typeof(Color), "209, 217, 224")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color BorderColor
    {
        get => _borderColor;
        set { _borderColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("取得焦點或滑鼠懸停時的外框顏色。")]
    [DefaultValue(typeof(Color), "9, 105, 218")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color FocusBorderColor
    {
        get => _focusBorderColor;
        set { _focusBorderColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("滑鼠懸停於 − / + 按鈕時的背景顏色。")]
    [DefaultValue(typeof(Color), "239, 242, 245")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color ButtonHoverColor
    {
        get => _buttonHoverColor;
        set { _buttonHoverColor = value; Invalidate(); }
    }

    [Category("外觀")]
    [Description("− / + 按鈕符號的顏色（按下時自動切換為白色）。")]
    [DefaultValue(typeof(Color), "89, 99, 110")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color SymbolColor
    {
        get => _symbolColor;
        set { _symbolColor = value; Invalidate(); }
    }

    public ModernNumericUpDown()
    {
        // 必須先建立 _textBox，避免後續設定 Size/Font/ForeColor 觸發事件時發生 NullReferenceException
        _textBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = _fillColor,
            ForeColor = Color.FromArgb(31, 35, 40),
            TextAlign = HorizontalAlignment.Left
        };
        _textBox.GotFocus += (_, _) => Invalidate();
        _textBox.LostFocus += (_, _) =>
        {
            CommitEdit();
            Invalidate();
        };
        _textBox.KeyDown += TextBox_KeyDown;
        _textBox.MouseEnter += (_, _) => { _isHovered = true; Invalidate(); };
        _textBox.MouseLeave += (_, _) => { _isHovered = false; Invalidate(); };
        _textBox.MouseWheel += (_, e) => StepByWheel(e.Delta);

        DoubleBuffered = true;
        ResizeRedraw = true;
        Controls.Add(_textBox);

        Size = new Size(136, 30);
        ForeColor = Color.FromArgb(31, 35, 40);
        Font = new Font("Microsoft JhengHei UI", 9F);

        UpdateTextBoxValue();
        UpdateTextBoxLayout();
    }

    public void BeginInit()
    {
        _initializing = true;
    }

    public void EndInit()
    {
        _initializing = false;
        ApplyValue(_value, raiseEvent: false);
        UpdateTextBoxLayout();
        Invalidate();
    }

    public void CommitEdit()
    {
        if (_textBox is null)
        {
            return;
        }

        var raw = _textBox.Text.Trim();
        if (decimal.TryParse(raw, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed)
            || decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
        {
            Value = parsed;
        }
        else
        {
            UpdateTextBoxValue();
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateTextBoxLayout();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        UpdateTextBoxLayout();
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (_textBox is not null)
        {
            _textBox.Font = Font;
        }

        UpdateTextBoxLayout();
    }

    protected override void OnForeColorChanged(EventArgs e)
    {
        base.OnForeColorChanged(e);
        if (_textBox is not null)
        {
            _textBox.ForeColor = ForeColor;
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _isHovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _isHovered = false;
        _hoveredButton = 0;
        _pressedButton = 0;
        Cursor = Cursors.Default;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var hit = HitTestButton(e.Location);
        if (hit != _hoveredButton)
        {
            _hoveredButton = hit;
            Cursor = hit != 0 ? Cursors.Hand : Cursors.IBeam;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            var hit = HitTestButton(e.Location);
            if (hit != 0)
            {
                CommitEdit();
                _pressedButton = hit;
                Value += hit * _increment;
                Invalidate();
            }
            else
            {
                _textBox?.Focus();
            }
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_pressedButton != 0)
        {
            _pressedButton = 0;
            Invalidate();
        }

        base.OnMouseUp(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        StepByWheel(e.Delta);
        base.OnMouseWheel(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(GraphicsExtensions.ResolveSurfaceColor(Parent));

        float borderWidth = GraphicsExtensions.ScaleF(this, 1f);
        float half = borderWidth * 0.5f;
        float radius = GraphicsExtensions.ScaleF(this, _cornerRadius);
        var rect = new RectangleF(half, half, Width - borderWidth - 0.5f, Height - borderWidth - 0.5f);
        var borderColor = (_textBox?.Focused == true) || _isHovered || _hoveredButton != 0
            ? _focusBorderColor
            : _borderColor;

        using var path = GraphicsExtensions.CreateRoundedRect(rect, radius);
        using var fillBrush = new SolidBrush(_fillColor);
        g.FillPath(fillBrush, path);

        var minusRect = GetMinusButtonRect();
        var plusRect = GetPlusButtonRect();

        using (var clipRegion = new Region(path))
        {
            g.Clip = clipRegion;

            if (_hoveredButton == -1 || _pressedButton == -1)
            {
                using var hoverBrush = new SolidBrush(_pressedButton == -1 ? _focusBorderColor : _buttonHoverColor);
                g.FillRectangle(hoverBrush, minusRect);
            }

            if (_hoveredButton == 1 || _pressedButton == 1)
            {
                using var hoverBrush = new SolidBrush(_pressedButton == 1 ? _focusBorderColor : _buttonHoverColor);
                g.FillRectangle(hoverBrush, plusRect);
            }

            g.ResetClip();
        }

        float dividerInset = GraphicsExtensions.ScaleF(this, 5f);
        using var dividerPen = new Pen(_borderColor, borderWidth);
        g.DrawLine(dividerPen, minusRect.Left, dividerInset, minusRect.Left, Height - dividerInset - 1f);
        g.DrawLine(dividerPen, plusRect.Left, dividerInset, plusRect.Left, Height - dividerInset - 1f);

        using var borderPen = new Pen(borderColor, borderWidth);
        g.DrawPath(borderPen, path);

        DrawSymbol(g, minusRect, isPlus: false, _pressedButton == -1);
        DrawSymbol(g, plusRect, isPlus: true, _pressedButton == 1);
    }

    private void ApplyValue(decimal value, bool raiseEvent)
    {
        var clamped = _minimum <= _maximum
            ? Math.Clamp(value, _minimum, _maximum)
            : value;
        clamped = Math.Round(clamped, _decimalPlaces, MidpointRounding.AwayFromZero);

        bool changed = clamped != _value;
        _value = clamped;
        UpdateTextBoxValue();

        if (raiseEvent && changed)
        {
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void TextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Up)
        {
            CommitEdit();
            Value += _increment;
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Down)
        {
            CommitEdit();
            Value -= _increment;
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Enter)
        {
            CommitEdit();
            e.SuppressKeyPress = true;
        }
    }

    private void StepByWheel(int delta)
    {
        if (delta == 0)
        {
            return;
        }

        CommitEdit();
        Value += delta > 0 ? _increment : -_increment;
    }

    private void UpdateTextBoxValue()
    {
        if (_textBox is null)
        {
            return;
        }

        var formatted = _value.ToString($"F{_decimalPlaces}", CultureInfo.InvariantCulture);
        if (_textBox.Text != formatted)
        {
            _textBox.Text = formatted;
        }
    }

    private int GetScaledButtonWidth()
        => Math.Max(18, LogicalToDeviceUnits(LogicalButtonWidth));

    private void UpdateTextBoxLayout()
    {
        if (_textBox is null)
        {
            return;
        }

        int btnWidth = GetScaledButtonWidth();
        int leftPad = LogicalToDeviceUnits(10);
        int innerGap = LogicalToDeviceUnits(4);
        int textWidth = Math.Max(20, Width - btnWidth * 2 - leftPad - innerGap);
        int textHeight = _textBox.PreferredHeight;
        int textY = Math.Max(1, (Height - textHeight) / 2);
        _textBox.SetBounds(leftPad, textY, textWidth, textHeight);
    }

    private RectangleF GetMinusButtonRect()
    {
        int btnWidth = GetScaledButtonWidth();
        return new RectangleF(Width - btnWidth * 2 - 1, 1, btnWidth, Math.Max(0, Height - 2));
    }

    private RectangleF GetPlusButtonRect()
    {
        int btnWidth = GetScaledButtonWidth();
        return new RectangleF(Width - btnWidth - 1, 1, btnWidth, Math.Max(0, Height - 2));
    }

    private int HitTestButton(Point p)
    {
        if (GetPlusButtonRect().Contains(p))
        {
            return 1;
        }

        if (GetMinusButtonRect().Contains(p))
        {
            return -1;
        }

        return 0;
    }

    private void DrawSymbol(Graphics g, RectangleF bounds, bool isPlus, bool pressed)
    {
        float cx = bounds.Left + bounds.Width / 2f;
        float cy = bounds.Top + bounds.Height / 2f;
        float half = GraphicsExtensions.ScaleF(this, 4f);
        var color = pressed ? Color.White : _symbolColor;

        using var pen = new Pen(color, GraphicsExtensions.ScaleF(this, 1.5f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(pen, cx - half, cy, cx + half, cy);
        if (isPlus)
        {
            g.DrawLine(pen, cx, cy - half, cx, cy + half);
        }
    }
}
