using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace KujialeJsonPostProcessor.App;

internal static class UiTheme
{
    public static readonly Color Background = Color.FromArgb(241, 246, 250);
    public static readonly Color Surface = Color.White;
    public static readonly Color SurfaceSoft = Color.FromArgb(248, 251, 253);
    public static readonly Color Ink = Color.FromArgb(23, 42, 59);
    public static readonly Color Muted = Color.FromArgb(88, 109, 128);
    public static readonly Color Border = Color.FromArgb(205, 219, 231);
    public static readonly Color Header = Color.FromArgb(14, 47, 73);
    public static readonly Color HeaderEnd = Color.FromArgb(15, 112, 120);
    public static readonly Color HeaderSubtle = Color.FromArgb(190, 225, 233);
    public static readonly Color Accent = Color.FromArgb(12, 122, 106);
    public static readonly Color AccentHover = Color.FromArgb(9, 101, 88);
    public static readonly Color AccentDown = Color.FromArgb(7, 82, 73);
    public static readonly Color Success = Color.FromArgb(16, 114, 84);
    public static readonly Color SuccessBg = Color.FromArgb(226, 246, 236);
    public static readonly Color Warning = Color.FromArgb(146, 94, 13);
    public static readonly Color WarningBg = Color.FromArgb(255, 245, 218);
    public static readonly Color Error = Color.FromArgb(167, 39, 48);
    public static readonly Color ErrorBg = Color.FromArgb(253, 234, 236);
    public static readonly Color InfoBg = Color.FromArgb(233, 243, 249);
    public static readonly Color GridAlt = Color.FromArgb(246, 249, 252);
    public static readonly Color GridSelection = Color.FromArgb(218, 238, 242);
    public static readonly Color GridHeader = Color.FromArgb(26, 77, 104);
    public static readonly Color BadgeBack = Color.FromArgb(238, 247, 247);
    public static readonly Color BadgeBorder = Color.FromArgb(204, 226, 231);
    public static readonly Color CardBorder = Color.FromArgb(219, 229, 238);

    public static Font Ui(float size = 9.5f, FontStyle style = FontStyle.Regular)
        => new("Microsoft YaHei UI", size, style, GraphicsUnit.Point);

    public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float r = Math.Max(0f, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f));
        if (r <= 0.01f)
        {
            path.AddRectangle(bounds);
            return path;
        }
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

    public static Button SecondaryButton(string text)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = false,
            Height = 36,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(233, 242, 248),
            ForeColor = Ink,
            Font = Ui(9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            TabStop = true,
            Padding = new Padding(8, 0, 8, 0)
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(218, 234, 244);
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(201, 223, 238);
        RoundControl(b, 11);
        return b;
    }

    public static Button PrimaryButton(string text)
    {
        var b = SecondaryButton(text);
        b.BackColor = Accent;
        b.ForeColor = Color.White;
        b.Font = Ui(10f, FontStyle.Bold);
        b.FlatAppearance.MouseOverBackColor = AccentHover;
        b.FlatAppearance.MouseDownBackColor = AccentDown;
        return b;
    }

    /// <summary>主操作按钮的禁用状态使用明确的灰底/灰字，而不仅是禁止点击。</summary>
    public static void SetPrimaryAvailable(Button button, bool enabled)
    {
        var disabledBack = Color.FromArgb(225, 233, 241);
        button.BackColor = enabled ? Accent : disabledBack;
        button.ForeColor = enabled ? Color.White : Color.FromArgb(122, 141, 159);
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = enabled ? AccentHover : disabledBack;
        button.FlatAppearance.MouseDownBackColor = enabled ? AccentDown : disabledBack;
        button.Cursor = enabled ? Cursors.Hand : Cursors.Default;
    }

    public static Label TextLabel(string text, Font? font = null, Color? color = null, int marginBottom = 0)
    {
        var l = new Label
        {
            Text = text,
            AutoSize = true,
            Font = font ?? Ui(),
            ForeColor = color ?? Ink,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, marginBottom)
        };
        return l;
    }

    /// <summary>在渐变标题右侧画低对比度的几何光晕，为页面增加层次感。</summary>
    public static void PaintHeaderArt(Control header, Color glow)
    {
        header.Paint += (_, e) =>
        {
            var g = e.Graphics;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = header.ClientSize.Width;
            int h = header.ClientSize.Height;
            using (var fill = new SolidBrush(Color.FromArgb(18, 255, 255, 255)))
                g.FillEllipse(fill, w - 224, -120, 330, 330);
            using (var ring = new Pen(Color.FromArgb(28, 255, 255, 255), 1.4f))
                g.DrawEllipse(ring, w - 308, -70, 300, 300);
            using (var glowFill = new SolidBrush(Color.FromArgb(34, glow)))
                g.FillEllipse(glowFill, w - 115, h - 58, 154, 154);
            g.SmoothingMode = oldMode;
        };
    }

    public static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Color.FromArgb(229, 236, 242);
        grid.RowHeadersVisible = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = true;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 44;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = GridHeader;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = GridHeader;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = Ui(9f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 3, 6, 3);
        grid.DefaultCellStyle.Font = Ui(9f);
        grid.DefaultCellStyle.ForeColor = Ink;
        grid.DefaultCellStyle.BackColor = Color.White;
        grid.DefaultCellStyle.SelectionBackColor = GridSelection;
        grid.DefaultCellStyle.SelectionForeColor = Ink;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.Padding = new Padding(6, 6, 6, 6);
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

/// <summary>水平渐变背景的标题栏。</summary>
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

/// <summary>带柔和边框与圆角的卡片面板；背景色改变时仍由 Region 保持圆角。</summary>
internal sealed class RoundedPanel : Panel
{
    public int CornerRadius { get; set; } = 16;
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
