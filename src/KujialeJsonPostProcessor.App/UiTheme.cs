using System.Drawing;
using System.Windows.Forms;

namespace KujialeJsonPostProcessor.App;

internal static class UiTheme
{
    public static readonly Color Background = Color.FromArgb(244, 247, 250);
    public static readonly Color Surface = Color.White;
    public static readonly Color Ink = Color.FromArgb(28, 43, 57);
    public static readonly Color Muted = Color.FromArgb(86, 104, 122);
    public static readonly Color Border = Color.FromArgb(199, 213, 224);
    public static readonly Color Header = Color.FromArgb(22, 54, 79);
    public static readonly Color HeaderSubtle = Color.FromArgb(193, 216, 232);
    public static readonly Color Accent = Color.FromArgb(26, 105, 84);
    public static readonly Color AccentHover = Color.FromArgb(20, 88, 70);
    public static readonly Color Success = Color.FromArgb(23, 102, 74);
    public static readonly Color SuccessBg = Color.FromArgb(224, 244, 235);
    public static readonly Color Warning = Color.FromArgb(143, 91, 8);
    public static readonly Color WarningBg = Color.FromArgb(255, 246, 220);
    public static readonly Color Error = Color.FromArgb(164, 37, 43);
    public static readonly Color ErrorBg = Color.FromArgb(253, 233, 233);
    public static readonly Color InfoBg = Color.FromArgb(232, 240, 247);
    public static readonly Color GridAlt = Color.FromArgb(245, 248, 251);
    public static readonly Color GridSelection = Color.FromArgb(218, 234, 246);
    public static readonly Color GridHeader = Color.FromArgb(31, 75, 103);

    public static Font Ui(float size = 9.5f, FontStyle style = FontStyle.Regular)
        => new("Microsoft YaHei UI", size, style, GraphicsUnit.Point);

    public static Button SecondaryButton(string text)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = false,
            Height = 36,
            FlatStyle = FlatStyle.Flat,
            BackColor = Surface,
            ForeColor = Ink,
            Font = Ui(9.5f, FontStyle.Regular),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            TabStop = true
        };
        b.FlatAppearance.BorderColor = Border;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(235, 242, 247);
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(220, 232, 240);
        return b;
    }

    public static Button PrimaryButton(string text)
    {
        var b = SecondaryButton(text);
        b.BackColor = Accent;
        b.ForeColor = Color.White;
        b.Font = Ui(10f, FontStyle.Bold);
        b.FlatAppearance.BorderColor = Accent;
        b.FlatAppearance.MouseOverBackColor = AccentHover;
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(16, 72, 58);
        return b;
    }

    /// <summary>主操作按钮的禁用状态使用明确的灰底/灰字，而不仅是禁止点击。</summary>
    public static void SetPrimaryAvailable(Button button, bool enabled)
    {
        var disabledBack = Color.FromArgb(224, 231, 238);
        button.BackColor = enabled ? Accent : disabledBack;
        button.ForeColor = enabled ? Color.White : Muted;
        button.FlatAppearance.BorderColor = enabled ? Accent : Border;
        button.FlatAppearance.MouseOverBackColor = enabled ? AccentHover : disabledBack;
        button.FlatAppearance.MouseDownBackColor = enabled ? Color.FromArgb(16, 72, 58) : disabledBack;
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

    public static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Color.FromArgb(226, 233, 239);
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
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(5, 3, 5, 3);
        grid.DefaultCellStyle.Font = Ui(9f);
        grid.DefaultCellStyle.ForeColor = Ink;
        grid.DefaultCellStyle.BackColor = Color.White;
        grid.DefaultCellStyle.SelectionBackColor = GridSelection;
        grid.DefaultCellStyle.SelectionForeColor = Ink;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.Padding = new Padding(5, 5, 5, 5);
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