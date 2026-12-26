using System.Drawing;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.App;

/// <summary>与门板文件流程完全隔离的材质文本工作区：只收发内存文本，显式复制才碰剪贴板。</summary>
public sealed class MaterialTextWorkspace : UserControl
{
    private readonly TextBox _inputBox;
    private readonly TextBox _outputBox;
    private readonly Button _processButton;
    private readonly Button _copyButton;
    private readonly Label _statusLabel;
    private readonly RoundedPanel _statusPanel;
    private readonly ProgressBar _progressBar;
    private readonly Func<string, MaterialTextProcessResult> _processor;
    private readonly Action<string> _copyText;
    private string? _resultText;
    private bool _busy;
    private int _inputVersion;

    public MaterialTextWorkspace()
        : this(MaterialTextProcessor.Process, text => Clipboard.SetText(text, TextDataFormat.UnicodeText))
    {
    }

    internal MaterialTextWorkspace(Func<string, MaterialTextProcessResult> processor, Action<string> copyText)
    {
        ArgumentNullException.ThrowIfNull(processor);
        ArgumentNullException.ThrowIfNull(copyText);
        _processor = processor;
        _copyText = copyText;

        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = UiTheme.Ui();
        BackColor = UiTheme.Background;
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76F));

        var materialFlowHint = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Text = "粘贴 JSON  →  修正材质字段  →  复制结果",
            Font = UiTheme.Ui(9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(34, 85, 104),
            BackColor = UiTheme.BadgeBack,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(10, 0, 10, 0),
            Margin = new Padding(24, 12, 24, 0),
            AutoEllipsis = true,
            UseMnemonic = false
        };
        UiTheme.RoundControl(materialFlowHint, 14);
        root.Controls.Add(materialFlowHint, 0, 0);

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Background,
            Padding = new Padding(24, 14, 24, 10),
            Margin = Padding.Empty
        };
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = UiTheme.Background
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));

        var inputLabel = UiTheme.TextLabel("处理前的 JSON（可编辑）", UiTheme.Ui(10.5f, FontStyle.Bold), UiTheme.Ink, 6);
        inputLabel.Name = "lblMaterialInput";
        content.Controls.Add(inputLabel, 0, 0);

        _inputBox = new TextBox
        {
            Name = "txtMaterialInput",
            AccessibleName = "待处理的 JSON 文本",
            AccessibleDescription = "多行 JSON 文本；可粘贴、编辑；处理仅在本软件内存中进行",
            Multiline = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            AcceptsReturn = true,
            AcceptsTab = true,
            MaxLength = 0,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = UiTheme.Mono(10f),
            BackColor = UiTheme.Surface,
            ForeColor = UiTheme.Ink,
            ShortcutsEnabled = true,
            PlaceholderText = "粘贴处理前的 JSON（Ctrl+V）",
            Margin = Padding.Empty
        };
        _inputBox.TextChanged += OnInputTextChanged;
        var inputShell = MakeTextShell();
        inputShell.Controls.Add(_inputBox);
        content.Controls.Add(inputShell, 0, 1);

        var outputLabel = UiTheme.TextLabel("修正结果（只读）", UiTheme.Ui(10.5f, FontStyle.Bold), UiTheme.Ink, 6);
        outputLabel.Margin = new Padding(0, 12, 0, 6);
        outputLabel.Name = "lblMaterialOutput";
        content.Controls.Add(outputLabel, 0, 2);

        _outputBox = new TextBox
        {
            Name = "txtMaterialOutput",
            AccessibleName = "材质修正结果",
            AccessibleDescription = "只读结果文本；点击“复制结果”后才会写入系统剪贴板",
            Multiline = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            AcceptsReturn = true,
            AcceptsTab = true,
            MaxLength = 0,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = UiTheme.Mono(10f),
            BackColor = UiTheme.SurfaceSoft,
            ForeColor = UiTheme.Ink,
            ShortcutsEnabled = true,
            TabStop = true,
            PlaceholderText = "处理后的结果会显示在这里。",
            Margin = Padding.Empty
        };
        var outputShell = MakeTextShell();
        outputShell.Controls.Add(_outputBox);
        content.Controls.Add(outputShell, 0, 3);

        _statusPanel = new RoundedPanel
        {
            Name = "panelMaterialStatus",
            Dock = DockStyle.Fill,
            BackColor = UiTheme.InfoBg,
            BorderColor = UiTheme.CardBorder,
            BorderWidth = 1f,
            CornerRadius = 10,
            Margin = new Padding(0, 10, 0, 0)
        };
        var statusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(16, 0, 14, 0),
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _statusLabel = new Label
        {
            Name = "lblMaterialStatus",
            AccessibleName = "材质修正状态",
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Font = UiTheme.Ui(9.5f, FontStyle.Bold),
            ForeColor = UiTheme.Ink,
            BackColor = UiTheme.InfoBg,
            Padding = new Padding(0),
            Margin = Padding.Empty,
            UseMnemonic = false
        };
        _progressBar = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 28,
            Width = 124,
            Height = 12,
            Visible = false,
            Anchor = AnchorStyles.Right
        };
        statusLayout.Controls.Add(_statusLabel, 0, 0);
        statusLayout.Controls.Add(_progressBar, 1, 0);
        _statusPanel.Controls.Add(statusLayout);
        content.Controls.Add(_statusPanel, 0, 4);
        body.Controls.Add(content);
        root.Controls.Add(body, 0, 1);

        var footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Surface,
            Margin = Padding.Empty
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.CardBorder, 1f);
            e.Graphics.DrawLine(pen, 0, 0, footer.ClientSize.Width, 0);
        };
        var footerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(24, 15, 24, 15),
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _processButton = UiTheme.PrimaryButton("修正材质字段");
        _processButton.Name = "btnProcessMaterialText";
        _processButton.AccessibleName = "修正材质字段";
        _processButton.Width = 168;
        _processButton.Height = 44;
        _processButton.Margin = Padding.Empty;
        _processButton.Click += async (_, _) => await ProcessMaterialAsync();

        _copyButton = UiTheme.SecondaryButton("复制结果");
        _copyButton.Name = "btnCopyMaterialResult";
        _copyButton.AccessibleName = "复制结果";
        _copyButton.Width = 120;
        _copyButton.Height = 44;
        _copyButton.Margin = new Padding(10, 0, 0, 0);
        _copyButton.Click += (_, _) => CopyResult();

        var footerNote = new Label
        {
            AutoSize = true,
            Text = "不会保存文件；点击“复制结果”后写入剪贴板。",
            Font = UiTheme.Ui(9f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(18, 0, 12, 0),
            UseMnemonic = false
        };

        footerLayout.Controls.Add(_processButton, 0, 0);
        footerLayout.Controls.Add(_copyButton, 1, 0);
        footerLayout.Controls.Add(footerNote, 2, 0);
        footer.Controls.Add(footerLayout);
        root.Controls.Add(footer, 0, 2);

        Controls.Add(root);
        UpdateInteractiveState();
        SetStatus("粘贴处理前的 JSON，然后点击“修正材质字段”。", UiTheme.Ink, UiTheme.InfoBg);
    }

    internal string? ResultText => _resultText;
    internal bool IsBusy => _busy;

    internal event Action? StateChanged;

    internal Button? DefaultButton => _processButton.Enabled ? _processButton : null;

    internal void FocusInitial()
    {
        if (!IsDisposed) _inputBox.Focus();
    }

    internal void WarnBusyClose() =>
        SetStatus("正在处理，完成后才能退出。", UiTheme.Warning, UiTheme.WarningBg);

    private static RoundedPanel MakeTextShell() => new()
    {
        Dock = DockStyle.Fill,
        BackColor = UiTheme.Surface,
        BorderColor = UiTheme.Border,
        BorderWidth = 1f,
        CornerRadius = 10,
        Padding = new Padding(10, 8, 6, 8),
        Margin = Padding.Empty
    };

    private void OnInputTextChanged(object? sender, EventArgs e)
    {
        _inputVersion++;
        _resultText = null;
        _outputBox.Clear();
        if (!_busy)
        {
            SetStatus(string.IsNullOrWhiteSpace(_inputBox.Text)
                    ? "粘贴处理前的 JSON，然后点击“修正材质字段”。"
                    : "输入已修改，请重新处理。",
                UiTheme.Ink, UiTheme.InfoBg);
        }
        UpdateInteractiveState();
    }

    internal async Task ProcessMaterialAsync()
    {
        if (_busy) return;
        string snapshot = _inputBox.Text;
        if (string.IsNullOrWhiteSpace(snapshot))
        {
            _resultText = null;
            _outputBox.Clear();
            SetStatus("请先粘贴非空的 JSON 文本。", UiTheme.Warning, UiTheme.WarningBg);
            UpdateInteractiveState();
            return;
        }

        int version = _inputVersion;
        _busy = true;
        _resultText = null;
        _outputBox.Clear();
        SetStatus("正在解析并修正材质字段…", UiTheme.Ink, UiTheme.InfoBg);
        UpdateInteractiveState();

        try
        {
            MaterialTextProcessResult result = await Task.Run(() => _processor(snapshot));
            if (IsDisposed) return;
            if (result is null || result.OutputText is null)
                throw new InvalidOperationException("处理器未返回有效结果。");

            if (version != _inputVersion || !string.Equals(snapshot, _inputBox.Text, StringComparison.Ordinal))
            {
                _resultText = null;
                _outputBox.Clear();
                SetStatus("输入已变化，本次结果已丢弃；请重新处理。", UiTheme.Warning, UiTheme.WarningBg);
                return;
            }

            _resultText = result.OutputText;
            _outputBox.Text = result.OutputText;
            if (result.ModifiedGroupCount > 0)
            {
                SetStatus($"已修正 {result.ModifiedGroupCount} 组 / {result.ModifiedStringCount} 个字符串，尚未复制。", UiTheme.Success, UiTheme.SuccessBg);
            }
            else
            {
                SetStatus("未发现需要修正的材质字段；输出与输入一致，尚未复制。", UiTheme.Ink, UiTheme.InfoBg);
            }
        }
        catch (ProcessingException ex)
        {
            if (!IsDisposed)
            {
                _resultText = null;
                _outputBox.Clear();
                if (HasInputChangedSince(version, snapshot))
                {
                    SetStatus("输入已变化，本次结果已丢弃；请重新处理。", UiTheme.Warning, UiTheme.WarningBg);
                }
                else
                {
                    SetStatus($"修正失败（{ex.Stage}）：{ex.Message}。输入文本未修改，旧结果已清空。", UiTheme.Error, UiTheme.ErrorBg);
                }
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                _resultText = null;
                _outputBox.Clear();
                if (HasInputChangedSince(version, snapshot))
                {
                    SetStatus("输入已变化，本次结果已丢弃；请重新处理。", UiTheme.Warning, UiTheme.WarningBg);
                }
                else
                {
                    SetStatus("修正失败：" + ex.Message + "。输入文本未修改，旧结果已清空。", UiTheme.Error, UiTheme.ErrorBg);
                }
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                _busy = false;
                UpdateInteractiveState();
            }
        }
    }

    internal void CopyResult()
    {
        if (_busy || _resultText is null) return;
        try
        {
            _copyText(_resultText);
            SetStatus($"已复制修正结果（{_resultText.Length} 个字符）到剪贴板。", UiTheme.Success, UiTheme.SuccessBg);
        }
        catch (Exception ex)
        {
            // 复制失败不清掉有效结果，用户可处理剪贴板占用后重试。
            SetStatus("复制失败：" + ex.Message + "。结果仍保留，可重试。", UiTheme.Error, UiTheme.ErrorBg);
        }
    }

    private bool HasInputChangedSince(int version, string snapshot) =>
        version != _inputVersion || !string.Equals(snapshot, _inputBox.Text, StringComparison.Ordinal);

    private void SetStatus(string text, Color foreground, Color background)
    {
        _statusLabel.Text = text;
        _statusLabel.ForeColor = foreground;
        _statusLabel.BackColor = background;
        _statusPanel.BackColor = background;
        _statusLabel.AccessibleDescription = text;
    }

    private void UpdateInteractiveState()
    {
        bool hasInput = !string.IsNullOrWhiteSpace(_inputBox.Text);
        bool processEnabled = !_busy && hasInput;
        bool copyEnabled = !_busy && _resultText is not null;
        _processButton.Enabled = processEnabled;
        UiTheme.SetPrimaryAvailable(_processButton, processEnabled);
        _copyButton.Enabled = copyEnabled;
        _inputBox.Enabled = !_busy;
        _processButton.Text = _busy ? "正在处理…" : "修正材质字段";
        _progressBar.Visible = _busy;
        StateChanged?.Invoke();
    }
}
