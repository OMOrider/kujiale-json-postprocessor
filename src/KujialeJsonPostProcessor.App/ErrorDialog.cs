using System.Drawing;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.App;

public sealed class ErrorDialog : Form
{
    public ErrorDialog(ProcessingException failure, string inputPath, string? outputPath)
    {
        Text = "处理失败 — 处理已停止";
        Icon = SystemIcons.Error;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = UiTheme.Ui();
        BackColor = UiTheme.Background;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(880, 520);
        MinimumSize = new Size(760, 480);
        DoubleBuffered = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = UiTheme.Background
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));

        var header = new GradientPanel
        {
            Dock = DockStyle.Fill,
            GradientStart = Color.FromArgb(109, 28, 38),
            GradientEnd = Color.FromArgb(177, 52, 63),
            Margin = Padding.Empty
        };
        UiTheme.PaintHeaderArt(header, Color.FromArgb(255, 178, 178));
        var title = new Label
        {
            AutoSize = true,
            Text = "! 处理已停止",
            Font = UiTheme.Ui(20f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Location = new Point(26, 11)
        };
        var subtitle = new Label
        {
            AutoSize = true,
            Text = "本次操作失败，未显示成功报告；关闭本窗口后本次操作结束，不自动重试。",
            Font = UiTheme.Ui(9.5f),
            ForeColor = Color.FromArgb(255, 224, 224),
            BackColor = Color.Transparent,
            Location = new Point(29, 48)
        };
        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        root.Controls.Add(header, 0, 0);

        var body = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Padding = new Padding(26, 18, 26, 12), Margin = Padding.Empty, AutoScroll = true };
        var bodyLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UiTheme.Surface,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        bodyLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        bodyLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bodyLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bodyLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        string guaranteeText = failure.CommitStateUnknown
            ? "程序未能确认输出的提交/清理状态，请核对目标文件及临时文件；不会自动重试。"
            : failure.TemporaryFilePath is not null
                ? "程序未修改原输入，但临时文件清理失败；请按下方路径检查，并核对提交阶段的目标文件。"
                : "原文件未修改；输出目标未覆盖；也没有生成新副本或留下临时文件。";
        var guarantee = new Label
        {
            AutoSize = true,
            Text = guaranteeText,
            Font = UiTheme.Ui(11f, FontStyle.Bold),
            ForeColor = UiTheme.Error,
            BackColor = UiTheme.ErrorBg,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0, 0, 0, 14),
            MaximumSize = new Size(790, 0)
        };
        bodyLayout.Controls.Add(guarantee, 0, 0);

        var details = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 4,
            BackColor = UiTheme.Surface,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112F));
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (int i = 0; i < 4; i++) details.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        string objectText = string.IsNullOrEmpty(failure.ObjectPath) && string.IsNullOrEmpty(failure.ObjectId)
            ? "—"
            : (failure.ObjectPath ?? "") + (string.IsNullOrEmpty(failure.ObjectId) ? "" : "（id：" + failure.ObjectId + "）");
        string relevantFile = string.IsNullOrEmpty(failure.FilePath) ? inputPath :
            (failure.FilePath.Equals(inputPath, StringComparison.OrdinalIgnoreCase) ? inputPath : failure.FilePath + "\r\n输入：" + inputPath);
        if (failure.TemporaryFilePath is not null) relevantFile += "\r\n临时文件：" + failure.TemporaryFilePath;
        AddDetailRow(details, 0, "失败阶段：", failure.Stage);
        AddDetailRow(details, 1, "原因：", failure.Message);
        AddDetailRow(details, 2, "相关文件：", relevantFile);
        AddDetailRow(details, 3, "对象：", objectText);
        bodyLayout.Controls.Add(details, 0, 1);

        body.Controls.Add(bodyLayout);
        root.Controls.Add(body, 0, 1);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Background, Margin = Padding.Empty };
        var okay = UiTheme.PrimaryButton("确定");
        okay.Name = "btnErrorOk";
        okay.AccessibleName = "确定";
        okay.Width = 108;
        okay.Height = 40;
        okay.Anchor = AnchorStyles.Right;
        okay.Location = new Point(footer.Width - okay.Width - 28, 12);
        okay.DialogResult = DialogResult.OK;
        footer.Controls.Add(okay);
        footer.Resize += (_, _) => okay.Location = new Point(footer.ClientSize.Width - okay.Width - 28, 12);
        root.Controls.Add(footer, 0, 2);

        Controls.Add(root);
        AcceptButton = okay;
        CancelButton = okay;
        Shown += (_, _) => okay.Focus();
    }

    private static void AddDetailRow(TableLayoutPanel table, int row, string labelText, string valueText)
    {
        var label = new Label
        {
            Text = labelText,
            AutoSize = true,
            Font = UiTheme.Ui(9.5f, FontStyle.Bold),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 7, 8, 7),
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        var value = new Label
        {
            Text = valueText,
            AutoSize = true,
            Font = UiTheme.Ui(9.5f),
            ForeColor = UiTheme.Ink,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 7, 0, 7),
            MaximumSize = new Size(710, 0),
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };
        table.Controls.Add(label, 0, row);
        table.Controls.Add(value, 1, row);
    }
}
