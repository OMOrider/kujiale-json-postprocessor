using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace KujialeJsonPostProcessor.App;

internal enum UiButtonVariant { Primary, Secondary, Quiet, Nav }

internal static class UiTheme
{
    // v2.1.0 — 更低饱和的桌面产品色板。
    public static readonly Color Background = Color.FromArgb(243, 246, 247);
    public static readonly Color Surface = Color.White;
    public static readonly Color SurfaceSoft = Color.FromArgb(247, 249, 250);
    public static readonly Color Ink = Color.FromArgb(24, 40, 47);
    public static readonly Color Muted = Color.FromArgb(86, 105, 113);
    public static readonly Color Border = Color.FromArgb(214, 224, 227);
    public static readonly Color BorderStrong = Color.FromArgb(192, 207, 212);
    public static readonly Color Header = Color.FromArgb(18, 60, 67);
    public static readonly Color HeaderEnd = Color.FromArgb(21, 94, 99);
    public static readonly Color HeaderSubtle = Color.FromArgb(200, 225, 228);
    public static readonly Color Accent = Color.FromArgb(15, 118, 110);
    public static readonly Color AccentHover = Color.FromArgb(11, 101, 95);
    public static readonly Color AccentDown = Color.FromArgb(9, 83, 78);
    public static readonly Color AccentSoft = Color.FromArgb(231, 243, 241);
    public static readonly Color Focus = Color.FromArgb(47, 111, 237);
    public static readonly Color DisabledBack = Color.FromArgb(230, 235, 237);
    public static readonly Color DisabledText = Color.FromArgb(101, 118, 125);
    public static readonly Color Success = Color.FromArgb(23, 112, 82);
    public static readonly Color SuccessBg = Color.FromArgb(234, 246, 239);
    public static readonly Color Warning = Color.FromArgb(138, 90, 18);
    public static readonly Color WarningBg = Color.FromArgb(255, 245, 223);
    public static readonly Color Error = Color.FromArgb(174, 46, 58);
    public static readonly Color ErrorBg = Color.FromArgb(252, 236, 239);
    public static readonly Color InfoBg = Color.FromArgb(237, 243, 245);
    public static readonly Color GridAlt = Color.FromArgb(248, 250, 251);
    public static readonly Color GridSelection = Color.FromArgb(225, 240, 237);
    public static readonly Color GridHeader = Color.FromArgb(38, 69, 76);
    public static readonly Color BadgeBack = AccentSoft;
    public static readonly Color BadgeBorder = Color.FromArgb(204, 226, 224);
    public static readonly Color CardBorder = Border;

    public static Font Ui(float size = 9.5f, FontStyle style = FontStyle.Regular)
        => new("Microsoft YaHei UI", size, style, GraphicsUnit.Point);

    public static Font Mono(float size = 10f)
        => new("Consolas", size, FontStyle.Regular, GraphicsUnit.Point);

    public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float r = Math.Max(0f, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f));
        if (r <= 0.01f) { path.AddRectangle(bounds); return path; }
        float d = r * 2f;
        var arc = new RectangleF(bounds.Location, new SizeF(d, d));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - d;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - d;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>给标准控件应用抗锯齿外观所需的圆角裁剪；不改变控件语义、Text 或可访问性名称。</summary>
    public static void RoundControl(Control control, int radius = 11)
    {
        void Apply()
        {
            if (control.Width < 2 || control.Height < 2) return;
            using var path = RoundedRect(new RectangleF(0f, 0f, control.Width, control.Height), radius);
            control.Region = new Region(path);
        }
        control.HandleCreated += (_, _) => Apply();
        control.SizeChanged += (_, _) => Apply();
        if (control.IsHandleCreated) Apply();
    }

    public static Button SecondaryButton(string text) => new UiButton(UiButtonVariant.Secondary)
    {
        Text = text,
        Height = 40,
        Font = Ui(9.5f, FontStyle.Bold),
        Padding = new Padding(8, 0, 8, 0)
    };

    public static Button PrimaryButton(string text) => new UiButton(UiButtonVariant.Primary)
    {
        Text = text,
        Height = 40,
        Font = Ui(9.75f, FontStyle.Bold),
        Padding = new Padding(8, 0, 8, 0)
    };

    public static Button QuietButton(string text) => new UiButton(UiButtonVariant.Quiet)
    {
        Text = text,
        Height = 36,
        Font = Ui(9.25f, FontStyle.Bold),
        Padding = new Padding(8, 0, 8, 0)
    };

    public static void SetButtonVariant(Button button, UiButtonVariant variant)
    {
        if (button is UiButton styled) styled.SetVariant(variant);
    }

    /// <summary>主按钮禁用时使用明确灰底灰字；启用时恢复主色。</summary>
    public static void SetPrimaryAvailable(Button button, bool enabled)
    {
        button.Enabled = enabled;
        button.Invalidate();
    }

    public static Label TextLabel(string text, Font? font = null, Color? color = null, int marginBottom = 0)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Font = font ?? Ui(),
            ForeColor = color ?? Ink,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, marginBottom)
        };
    }

    /// <summary>v2.1.0 统一对话框头部：中性表面 + 4px 状态色条，不以大面积渐变压住正文。</summary>
    public static Panel DialogHeader(string titleText, string subtitleText, Color accent)
    {
        var header = new Panel { Dock = DockStyle.Fill, BackColor = Surface, Margin = Padding.Empty };
        header.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 4, BackColor = accent });
        header.Controls.Add(new Label
        {
            AutoSize = true,
            Text = titleText,
            Font = Ui(18f, FontStyle.Bold),
            ForeColor = Ink,
            BackColor = Surface,
            Location = new Point(24, 14),
            UseMnemonic = false
        });
        header.Controls.Add(new Label
        {
            AutoSize = false,
            AutoEllipsis = true,
            Height = 24,
            Text = subtitleText,
            Font = Ui(9.5f),
            ForeColor = Muted,
            BackColor = Surface,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(26, 43),
            Width = 800,
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
            UseMnemonic = false
        });
        header.Resize += (_, _) =>
        {
            foreach (Control child in header.Controls)
                if (child is Label label && !label.AutoSize) label.Width = Math.Max(50, header.ClientSize.Width - 52);
        };
        return header;
    }

    /// <summary>报告汇总：一个连续表面、等宽八格与细分隔线；不再用八张彩条卡互相竞争。</summary>
    public static Panel SummaryStrip((string Caption, int Value)[] metrics)
    {
        var outer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Background,
            Padding = new Padding(24, 0, 24, 12),
            Margin = Padding.Empty
        };
        var strip = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Surface,
            BorderColor = CardBorder,
            BorderWidth = 1f,
            CornerRadius = 12,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = metrics.Length * 2 - 1,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Surface
        };
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        for (int i = 0; i < metrics.Length; i++)
        {
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / metrics.Length));
            int col = i * 2;
            var cell = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = new Padding(12, 7, 8, 6),
                BackColor = Surface,
                AccessibleName = metrics[i].Caption + "：" + metrics[i].Value
            };
            cell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            cell.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            cell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            cell.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                Text = metrics[i].Value.ToString(),
                Font = Ui(18f, FontStyle.Bold),
                ForeColor = Ink,
                BackColor = Surface,
                TextAlign = ContentAlignment.BottomLeft,
                Margin = Padding.Empty
            }, 0, 0);
            cell.Controls.Add(new Label
            {
                AutoSize = true,
                Text = metrics[i].Caption,
                Font = Ui(8.5f),
                ForeColor = Muted,
                BackColor = Surface,
                Margin = new Padding(0, 1, 0, 0)
            }, 0, 1);
            table.Controls.Add(cell, col, 0);
            if (i < metrics.Length - 1)
            {
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1F));
                table.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Border, Margin = new Padding(0, 11, 0, 11) }, col + 1, 0);
            }
        }
        strip.Controls.Add(table);
        outer.Controls.Add(strip);
        return outer;
    }

    public static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Surface;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Color.FromArgb(231, 237, 239);
        grid.RowHeadersVisible = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = true;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 40;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = GridHeader;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = GridHeader;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = Ui(9f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 3, 8, 3);
        grid.DefaultCellStyle.Font = Ui(9f);
        grid.DefaultCellStyle.ForeColor = Ink;
        grid.DefaultCellStyle.BackColor = Color.White;
        grid.DefaultCellStyle.SelectionBackColor = GridSelection;
        grid.DefaultCellStyle.SelectionForeColor = Ink;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.Padding = new Padding(8, 7, 8, 7);
        grid.AlternatingRowsDefaultCellStyle.BackColor = GridAlt;
        grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
        grid.ShowCellToolTips = true;
    }

    public static DataGridViewTextBoxColumn Column(string name, string header, int width, DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft)
    {
        return new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = header,
            Width = width,
            MinimumWidth = Math.Min(48, width),
            ReadOnly = true,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = { Alignment = align },
            ValueType = typeof(string)
        };
    }
}

/// <summary>保留给旧主题调用方的渐变面板类型；v2.1.0 的现行界面不再用大面积渐变。</summary>
internal sealed class GradientPanel : Panel
{
    public Color GradientStart { get; set; } = UiTheme.Header;
    public Color GradientEnd { get; set; } = UiTheme.HeaderEnd;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (ClientRectangle.Width <= 0 || ClientRectangle.Height <= 0) return;
        using var brush = new LinearGradientBrush(ClientRectangle, GradientStart, GradientEnd, LinearGradientMode.Horizontal);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }
}

/// <summary>带 1px 边框与圆角的表面容器；背景改变时由 Region 保持圆角。</summary>
internal sealed class RoundedPanel : Panel
{
    public int CornerRadius { get; set; } = 12;
    public Color BorderColor { get; set; } = UiTheme.CardBorder;
    public float BorderWidth { get; set; } = 1f;

    public RoundedPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2) return;
        using var path = UiTheme.RoundedRect(new RectangleF(0f, 0f, Width, Height), CornerRadius);
        Region = new Region(path);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (BorderWidth <= 0f || BorderColor.A == 0) return;
        var oldMode = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(BorderWidth / 2f, BorderWidth / 2f, Width - BorderWidth, Height - BorderWidth);
        using var path = UiTheme.RoundedRect(rect, Math.Max(0f, CornerRadius - BorderWidth / 2f));
        using var pen = new Pen(BorderColor, BorderWidth);
        e.Graphics.DrawPath(pen, path);
        e.Graphics.SmoothingMode = oldMode;
    }
}

/// <summary>
/// 继承标准 Button 的圆角按钮：自绘背景/边框/键盘焦点，但仍走 Button 的 Click、DialogResult、
/// TabStop、AccessibleName 与键盘激活语义。导航按钮用 Selected 表示当前标签。
/// </summary>
internal sealed class UiButton : Button
{
    private UiButtonVariant _variant;
    private bool _selected;
    private bool _hover;
    private bool _down;

    public UiButton(UiButtonVariant variant)
    {
        _variant = variant;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        BackColor = Color.Transparent;
        TabStop = true;
        Cursor = Cursors.Hand;
        FlatAppearance.BorderSize = 0;
    }

    internal UiButtonVariant Variant => _variant;
    internal bool Selected => _selected;
    public void SetVariant(UiButtonVariant variant) { if (_variant != variant) { _variant = variant; Invalidate(); } }
    public void SetSelected(bool selected) { if (_selected != selected) { _selected = selected; Invalidate(); } }
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) { _hover = false; _down = false; }
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        base.OnEnabledChanged(e);
        Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs mevent) { _down = true; Invalidate(); base.OnMouseDown(mevent); }
    protected override void OnMouseUp(MouseEventArgs mevent) { _down = false; Invalidate(); base.OnMouseUp(mevent); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    private Color ParentBackColor()
    {
        Control? p = Parent;
        while (p is not null && p.BackColor.A < 255) p = p.Parent;
        return p?.BackColor ?? UiTheme.Background;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(ParentBackColor());
        float w = Width, h = Height;
        if (w <= 2 || h <= 2) return;
        Color back, fore, border;
        float radius = _variant == UiButtonVariant.Nav ? 9f : _variant == UiButtonVariant.Primary ? 10f : 9f;
        bool navSelected = _variant == UiButtonVariant.Nav && _selected;

        if (!Enabled)
        {
            fore = UiTheme.DisabledText;
            if (_variant == UiButtonVariant.Primary) { back = UiTheme.DisabledBack; border = UiTheme.DisabledBack; }
            else if (_variant == UiButtonVariant.Secondary) { back = UiTheme.DisabledBack; border = UiTheme.DisabledBack; }
            else if (_variant == UiButtonVariant.Quiet) { back = Color.Transparent; border = Color.Transparent; }
            else { back = Color.Transparent; border = Color.Transparent; }
        }
        else if (_variant == UiButtonVariant.Primary)
        {
            back = _down ? UiTheme.AccentDown : _hover ? UiTheme.AccentHover : UiTheme.Accent;
            fore = Color.White; border = back;
        }
        else if (_variant == UiButtonVariant.Secondary)
        {
            back = _down ? Color.FromArgb(213, 234, 230) : _hover ? UiTheme.AccentSoft : UiTheme.Surface;
            fore = UiTheme.Ink; border = _hover || _down ? Color.FromArgb(154, 199, 195) : UiTheme.Border;
        }
        else if (_variant == UiButtonVariant.Quiet)
        {
            back = _down ? UiTheme.AccentSoft : _hover ? Color.FromArgb(232, 241, 241) : Color.Transparent;
            fore = _hover ? UiTheme.Ink : UiTheme.Muted; border = Color.Transparent;
        }
        else // Nav tab
        {
            if (navSelected)
            {
                back = _down ? Color.FromArgb(211, 233, 228) : _hover ? Color.FromArgb(221, 240, 235) : UiTheme.AccentSoft;
                fore = UiTheme.Accent; border = Color.Transparent;
            }
            else
            {
                back = _down ? Color.FromArgb(220, 236, 235) : _hover ? Color.FromArgb(237, 245, 244) : Color.Transparent;
                fore = _hover ? UiTheme.Ink : Color.FromArgb(45, 75, 81); border = Color.Transparent;
            }
        }

        var rect = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
        using (var path = UiTheme.RoundedRect(rect, radius))
        {
            if (back.A > 0) using (var b = new SolidBrush(back)) g.FillPath(b, path);
            if (border.A > 0) using (var p = new Pen(border, 1f)) g.DrawPath(p, path);
            if (navSelected)
            {
                var barW = Math.Max(24f, Math.Min(44f, w * 0.28f));
                using var b = new SolidBrush(UiTheme.Accent);
                var bar = new RectangleF((w - barW) / 2f, h - 4f, barW, 3f);
                using var barPath = UiTheme.RoundedRect(bar, 1.5f);
                g.FillPath(b, barPath);
            }
        }

        if (Focused && Enabled)
        {
            var fr = new RectangleF(1.5f, 1.5f, w - 3f, h - 3f);
            using var fp = UiTheme.RoundedRect(fr, Math.Max(2f, radius - 1f));
            using var ring = new Pen(UiTheme.Focus, 2f);
            g.DrawPath(ring, fp);
            if (_variant == UiButtonVariant.Primary)
            {
                var ir = new RectangleF(4f, 4f, w - 8f, h - 8f);
                using var ip = UiTheme.RoundedRect(ir, Math.Max(2f, radius - 3f));
                using var white = new Pen(Color.FromArgb(235, 255, 255, 255), 1f);
                g.DrawPath(white, ip);
            }
        }

        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        var textRect = new Rectangle(0, 0, Width, Height);
        if (Enabled && _variant == UiButtonVariant.Primary && Padding.Left != 0) textRect = new Rectangle(0, 0, Width, Height - 1);
        TextRenderer.DrawText(g, Text, Font, textRect, fore, flags);
    }
}
