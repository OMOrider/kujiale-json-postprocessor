using System.Drawing;
using System.Windows.Forms;

namespace KujialeJsonPostProcessor.App;

/// <summary>“拆单JSON后处理”外壳：品牌头、顶部双导航、窗口级退出与两个常驻功能页。</summary>
public sealed class MainForm : Form
{
    internal const string ProductTitle = "拆单JSON后处理";

    private readonly DoorRenameWorkspace _doorWorkspace;
    private readonly MaterialTextWorkspace _materialWorkspace;
    private readonly UiButton _navDoorButton;
    private readonly UiButton _navMaterialButton;
    private readonly Label _navHintLabel;
    private readonly Button _exitButton;

    private enum WorkspaceArea { DoorRename, MaterialText }
    private WorkspaceArea _activeWorkspace = WorkspaceArea.DoorRename;

    public MainForm() : this(new MaterialTextWorkspace())
    {
    }

    internal MainForm(MaterialTextWorkspace materialWorkspace)
    {
        ArgumentNullException.ThrowIfNull(materialWorkspace);
        _doorWorkspace = new DoorRenameWorkspace();
        _materialWorkspace = materialWorkspace;

        Text = ProductTitle;
        Icon = SystemIcons.Application;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = UiTheme.Ui();
        BackColor = UiTheme.Background;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1100, 780);
        MinimumSize = new Size(900, 760);
        KeyPreview = true;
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 中性、轻微渐变品牌头：只保留品牌与一句产品定位，不再用徽标重复说明信息架构。
        var header = new GradientPanel
        {
            Dock = DockStyle.Fill,
            GradientStart = UiTheme.Header,
            GradientEnd = UiTheme.HeaderEnd,
            Margin = Padding.Empty
        };
        var headerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(26, 0, 26, 0),
            Margin = Padding.Empty,
            BackColor = Color.Transparent
        };
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        headerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var brand = new RoundedPanel
        {
            Size = new Size(44, 44),
            BackColor = Color.FromArgb(26, 125, 118),
            BorderColor = Color.FromArgb(117, 199, 192),
            BorderWidth = 1f,
            CornerRadius = 12,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 14, 0)
        };
        brand.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "拆",
            Font = UiTheme.Ui(18f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false
        });
        var heading = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Left
        };
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        heading.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        heading.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        heading.Controls.Add(new Label
        {
            AutoSize = true,
            Text = ProductTitle,
            Font = UiTheme.Ui(20f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            UseMnemonic = false
        }, 0, 0);
        heading.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "门板改名与材质字段修正",
            Font = UiTheme.Ui(9.25f),
            ForeColor = UiTheme.HeaderSubtle,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 1, 0, 0),
            UseMnemonic = false
        }, 0, 1);
        headerLayout.Controls.Add(brand, 0, 0);
        headerLayout.Controls.Add(heading, 1, 0);
        header.Controls.Add(headerLayout);
        root.Controls.Add(header, 0, 0);

        // 顶部双导航：两个同级标签；当前项用浅青底 + 深青字 + 底部指示条。
        var navHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Background,
            Padding = new Padding(24, 8, 24, 6),
            Margin = Padding.Empty
        };
        var navBar = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Surface,
            BorderColor = UiTheme.CardBorder,
            BorderWidth = 1f,
            CornerRadius = 12,
            Padding = new Padding(5),
            Margin = Padding.Empty
        };
        var navLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            BackColor = Color.Transparent
        };
        navLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        navLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        navLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        navLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        navLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _navDoorButton = CreateNavButton("修改门板名称", "btnNavDoorRename", "切换到修改门板名称");
        _navDoorButton.Click += (_, _) => SwitchWorkspace(WorkspaceArea.DoorRename);
        _navMaterialButton = CreateNavButton("修正材质字段", "btnNavMaterialText", "切换到修正材质字段");
        _navMaterialButton.Click += (_, _) => SwitchWorkspace(WorkspaceArea.MaterialText);

        _navHintLabel = new Label
        {
            Name = "lblWorkspaceHint",
            AccessibleName = "处理中提示",
            Dock = DockStyle.Fill,
            AutoSize = false,
            AutoEllipsis = true,
            Visible = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UiTheme.Ui(9.25f, FontStyle.Bold),
            ForeColor = UiTheme.Warning,
            BackColor = Color.Transparent,
            Padding = new Padding(16, 0, 12, 0),
            Margin = Padding.Empty,
            UseMnemonic = false
        };

        _exitButton = UiTheme.QuietButton("退出");
        _exitButton.Name = "btnExit";
        _exitButton.AccessibleName = "退出";
        _exitButton.Width = 76;
        _exitButton.Height = 38;
        _exitButton.Margin = new Padding(0);
        _exitButton.Anchor = AnchorStyles.None;
        _exitButton.Click += (_, _) => Close();

        navLayout.Controls.Add(_navDoorButton, 0, 0);
        navLayout.Controls.Add(_navMaterialButton, 1, 0);
        navLayout.Controls.Add(_navHintLabel, 2, 0);
        navLayout.Controls.Add(_exitButton, 3, 0);
        navBar.Controls.Add(navLayout);
        navHost.Controls.Add(navBar);
        root.Controls.Add(navHost, 0, 1);

        var workspaceHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Background,
            Margin = Padding.Empty
        };
        _doorWorkspace.Dock = DockStyle.Fill;
        _materialWorkspace.Dock = DockStyle.Fill;
        _doorWorkspace.Visible = true;
        _materialWorkspace.Visible = false;
        workspaceHost.Controls.Add(_materialWorkspace);
        workspaceHost.Controls.Add(_doorWorkspace);
        root.Controls.Add(workspaceHost, 0, 2);

        Controls.Add(root);
        Shown += (_, _) => _doorWorkspace.FocusInitial();
        FormClosing += HandleShellFormClosing;
        _doorWorkspace.StateChanged += UpdateShellState;
        _materialWorkspace.StateChanged += UpdateShellState;
        UpdateShellState();
    }

    internal DoorRenameWorkspace DoorWorkspace => _doorWorkspace;
    internal MaterialTextWorkspace MaterialWorkspace => _materialWorkspace;
    internal bool IsBusy => _doorWorkspace.IsBusy || _materialWorkspace.IsBusy;
    internal bool IsDoorWorkspaceActive => _activeWorkspace == WorkspaceArea.DoorRename;

    private static UiButton CreateNavButton(string text, string name, string accessibleName) => new(UiButtonVariant.Nav)
    {
        Text = text,
        Name = name,
        AccessibleName = accessibleName,
        Width = 164,
        Height = 38,
        Margin = new Padding(0, 0, 4, 0),
        Anchor = AnchorStyles.None,
        Font = UiTheme.Ui(9.75f, FontStyle.Bold)
    };

    internal void ShowDoorWorkspace() => SwitchWorkspace(WorkspaceArea.DoorRename);
    internal void ShowMaterialWorkspace() => SwitchWorkspace(WorkspaceArea.MaterialText);

    private void SwitchWorkspace(WorkspaceArea target)
    {
        if (IsBusy || _activeWorkspace == target) return;
        _activeWorkspace = target;
        bool showMaterial = target == WorkspaceArea.MaterialText;
        _doorWorkspace.Visible = !showMaterial;
        _materialWorkspace.Visible = showMaterial;
        (showMaterial ? (Control)_materialWorkspace : _doorWorkspace).BringToFront();
        UpdateShellState();
        if (showMaterial) _materialWorkspace.FocusInitial();
        else _doorWorkspace.FocusInitial();
    }

    private void UpdateShellState()
    {
        bool busy = IsBusy;
        _navDoorButton.Enabled = !busy || _activeWorkspace == WorkspaceArea.DoorRename;
        _navMaterialButton.Enabled = !busy || _activeWorkspace == WorkspaceArea.MaterialText;
        _exitButton.Enabled = !busy;
        StyleNavButton(_navDoorButton, _activeWorkspace == WorkspaceArea.DoorRename);
        StyleNavButton(_navMaterialButton, _activeWorkspace == WorkspaceArea.MaterialText);
        _navHintLabel.Visible = busy;
        _navHintLabel.Text = busy ? "正在处理，请稍候；完成前不能切换或退出。" : string.Empty;
        _navHintLabel.AccessibleDescription = _navHintLabel.Text;
        AcceptButton = busy
            ? null
            : _activeWorkspace == WorkspaceArea.DoorRename ? _doorWorkspace.DefaultButton : _materialWorkspace.DefaultButton;
    }

    private static void StyleNavButton(UiButton button, bool active)
    {
        button.SetSelected(active);
        button.AccessibleDescription = active ? "当前标签页" : "点击切换到该工作区";
    }

    private void HandleShellFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!IsBusy) return;
        e.Cancel = true;
        if (_doorWorkspace.IsBusy) _doorWorkspace.WarnBusyClose();
        else _materialWorkspace.WarnBusyClose();
    }
}
