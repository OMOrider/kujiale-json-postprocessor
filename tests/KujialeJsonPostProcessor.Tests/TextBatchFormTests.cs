using System.Reflection;
using System.Windows.Forms;
using KujialeJsonPostProcessor.App;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.Tests;

internal static partial class Program
{
    private static void EnsureMaterialUiContext()
    {
        if (SynchronizationContext.Current is not WindowsFormsSynchronizationContext)
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    }

    private static void WaitForMaterialUiTask(Task task, int timeoutMs = 15000)
    {
        long deadline = Environment.TickCount64 + timeoutMs;
        while (!task.IsCompleted && Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }
        if (!task.IsCompleted)
            throw new TimeoutException("Timed out waiting for the text material UI task with message pump.");
        task.GetAwaiter().GetResult();
    }

    private static void WaitForMaterialUiCondition(Func<bool> condition, string label, int timeoutMs = 15000)
    {
        long deadline = Environment.TickCount64 + timeoutMs;
        while (!condition() && Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }
        if (!condition()) throw new TimeoutException("Timed out waiting for: " + label);
    }

    private static void RunMaterialUiProcess(MaterialTextWorkspace form)
    {
        WaitForMaterialUiTask(form.ProcessMaterialAsync());
    }

    private static T FindMaterialControl<T>(Control root, string name) where T : Control
    {
        Control[] matches = root.Controls.Find(name, searchAllChildren: true);
        AssertEqual(1, matches.Length, "exactly one material UI control named " + name);
        return matches[0] as T ?? throw new Exception("Material UI control has unexpected type: " + name);
    }

    private static void TestMaterialTextUiSuccessInvalidateNoHit()
    {
        EnsureMaterialUiContext();
        int calls = 0;
        int copyCalls = 0;
        using var form = new MaterialTextWorkspace(
            text => { calls++; return MaterialTextProcessor.Process(text); },
            _ => copyCalls++);

        TextBox input = FindMaterialControl<TextBox>(form, "txtMaterialInput");
        TextBox output = FindMaterialControl<TextBox>(form, "txtMaterialOutput");
        Button processButton = FindMaterialControl<Button>(form, "btnProcessMaterialText");
        Button copyButton = FindMaterialControl<Button>(form, "btnCopyMaterialResult");
        Label status = FindMaterialControl<Label>(form, "lblMaterialStatus");

        AssertTrue(input.Multiline && !input.ReadOnly && !input.WordWrap && input.ScrollBars == ScrollBars.Both, "input is editable multiline nowrap with both scrollbars");
        AssertTrue(input.AcceptsReturn && input.AcceptsTab && input.MaxLength == 0, "input accepts returns/tabs and has no character limit");
        AssertTrue(output.Multiline && output.ReadOnly && !output.WordWrap && output.ScrollBars == ScrollBars.Both, "output is read-only multiline nowrap with both scrollbars");
        AssertTrue(!processButton.Enabled && !copyButton.Enabled, "empty input disables process and copy");
        AssertTrue(input.Enabled, "empty workspace input remains usable");
        AssertContains("粘贴处理前的 JSON", status.Text, "initial status asks for JSON input");

        string before = MaterialSevenJson();
        string expected = before.Replace(SevenMaterialOldTriplet, SevenMaterialNewTriplet, StringComparison.Ordinal);
        input.Text = before;
        AssertTrue(processButton.Enabled, "non-empty input enables process");
        RunMaterialUiProcess(form);

        AssertEqual(1, calls, "one processor call");
        AssertEqual(0, copyCalls, "processing never copies implicitly");
        AssertTrue(!form.IsBusy && form.ResultText is not null, "result exists and busy cleared");
        AssertEqual(expected, form.ResultText, "form result text");
        AssertEqual(expected, output.Text, "read-only output text");
        AssertTrue(copyButton.Enabled && processButton.Enabled && input.Enabled, "success restores available controls");
        AssertContains("已修正 7 组 / 21 个字符串", status.Text, "success reports group and string count");
        AssertContains("尚未复制", status.Text, "success says not copied yet");

        input.Text = before + " ";
        AssertTrue(form.ResultText is null, "editing input clears retained result");
        AssertEqual("", output.Text, "editing input clears old output");
        AssertTrue(!copyButton.Enabled, "editing input disables copy");
        AssertContains("输入已修改", status.Text, "editing input asks for reprocessing");
        AssertEqual(1, calls, "editing alone does not call processor");

        input.Text = "{not json";
        AssertTrue(processButton.Enabled, "malformed non-empty input can be submitted for a visible error");
        RunMaterialUiProcess(form);
        AssertEqual(2, calls, "malformed JSON reached one processor call");
        AssertTrue(form.ResultText is null && output.Text.Length == 0 && !copyButton.Enabled, "malformed JSON clears result/output/copy");
        AssertContains("修正失败", status.Text, "malformed JSON shows a failure");
        AssertContains("解析 JSON 文本", status.Text, "malformed JSON reports its parse stage");
        AssertContains("输入文本未修改", status.Text, "malformed JSON says input text is unchanged");

        string noHit = "{\"a\":[\"x\",\"y_z\",\"third\"]}";
        input.Text = noHit;
        RunMaterialUiProcess(form);
        AssertEqual(3, calls, "no-hit reached one processor call");
        AssertEqual(noHit, form.ResultText, "no-hit result equals exactly input");
        AssertEqual(noHit, output.Text, "no-hit output equals exactly input");
        AssertContains("未发现需要修正的材质字段", status.Text, "no-hit status is explicit");
        AssertTrue(copyButton.Enabled, "no-hit still exposes explicit copy of unchanged output");
        AssertEqual(0, copyCalls, "no-hit also never copies implicitly");

        input.Text = "   ";
        AssertTrue(!processButton.Enabled, "whitespace-only input is not processable");
        AssertTrue(copyButton.Enabled == false, "whitespace-only input has no copyable result");
    }

    private static void TestMaterialTextUiFailureReentryAndClose()
    {
        EnsureMaterialUiContext();

        int calls = 0;
        using (var form = new MaterialTextWorkspace(
            text =>
            {
                calls++;
                if (calls == 1) return MaterialTextProcessor.Process(text);
                throw new ProcessingException("复核输出文本", "模拟失败");
            },
            _ => throw new InvalidOperationException("Failed result must not be copied.")))
        {
            TextBox input = FindMaterialControl<TextBox>(form, "txtMaterialInput");
            TextBox output = FindMaterialControl<TextBox>(form, "txtMaterialOutput");
            Button copyButton = FindMaterialControl<Button>(form, "btnCopyMaterialResult");
            Label status = FindMaterialControl<Label>(form, "lblMaterialStatus");

            input.Text = "{\"a\":[\"基材\",\"甲_乙\",\"\"]}";
            RunMaterialUiProcess(form);
            AssertTrue(form.ResultText is not null && output.Text.Length > 0, "first call creates a result to invalidate");

            input.Text = "{\"b\":[\"基材\",\"丙_丁\",\"\"]}";
            RunMaterialUiProcess(form);
            AssertEqual(2, calls, "second explicit process reached the throwing processor");
            AssertTrue(form.ResultText is null && output.Text.Length == 0, "failure clears old result and output");
            AssertTrue(!copyButton.Enabled, "failure disables copy");
            AssertContains("修正失败（复核输出文本）：模拟失败", status.Text, "failure shows stage and detail");
            AssertContains("旧结果已清空", status.Text, "failure says previous result cleared");
            AssertContains("输入文本未修改", status.Text, "failure preserves input guarantee");
        }

        int busyCalls = 0;
        using var entered = new ManualResetEventSlim(false);
        using var gate = new ManualResetEventSlim(false);
        using var busyForm = new MaterialTextWorkspace(
            text =>
            {
                Interlocked.Increment(ref busyCalls);
                entered.Set();
                if (!gate.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("test gate timed out");
                return MaterialTextProcessor.Process(text);
            },
            _ => { });
        TextBox busyInput = FindMaterialControl<TextBox>(busyForm, "txtMaterialInput");
        Button busyProcess = FindMaterialControl<Button>(busyForm, "btnProcessMaterialText");
        Button busyCopy = FindMaterialControl<Button>(busyForm, "btnCopyMaterialResult");
        Label busyStatus = FindMaterialControl<Label>(busyForm, "lblMaterialStatus");
        busyInput.Text = "{\"a\":[\"基材\",\"甲_乙\",\"\"]}";
        using var busyMain = new MainForm(busyForm);
        busyMain.ShowMaterialWorkspace();
        busyMain.Show();
        Application.DoEvents();
        Button busyNavDoor = FindMaterialControl<Button>(busyMain, "btnNavDoorRename");
        Button busyNavMaterial = FindMaterialControl<Button>(busyMain, "btnNavMaterialText");
        Button busyExit = FindMaterialControl<Button>(busyMain, "btnExit");
        AssertTrue(busyMain.IsBusy == false && busyNavDoor.Enabled && busyExit.Enabled, "idle material workspace host allows leaving or exit");
        Label busyHint = FindMaterialControl<Label>(busyMain, "lblWorkspaceHint");
        AssertTrue(!busyHint.Visible && busyHint.Text.Length == 0, "idle shell hint stays hidden on the material workspace");

        Task first = busyForm.ProcessMaterialAsync();
        try
        {
            WaitForMaterialUiCondition(() => entered.IsSet, "worker entered blocking processor");
            AssertTrue(busyForm.IsBusy, "busy flag true while worker is blocked");
            Task duplicate = busyForm.ProcessMaterialAsync();
            AssertTrue(duplicate.IsCompleted, "reentrant process request returns without waiting");
            AssertEqual(1, Volatile.Read(ref busyCalls), "reentrancy did not call processor again");
            AssertTrue(!busyProcess.Enabled && !busyCopy.Enabled && !busyInput.Enabled, "busy state disables input, process, and copy button");
            AssertEqual("正在处理…", busyProcess.Text, "busy process label");
            AssertTrue(busyMain.IsBusy, "host shell sees the material workspace busy flag");
            AssertTrue(!busyNavDoor.Enabled && !busyExit.Enabled, "busy material workspace disables the other nav entry and global exit");
            AssertTrue(busyNavMaterial.Enabled, "active material nav remains visibly selected while busy");
            busyMain.ShowDoorWorkspace();
            AssertTrue(!busyMain.IsDoorWorkspaceActive, "busy material workspace blocks programmatic switch to door workspace");
            MethodInfo? closing = typeof(MainForm).GetMethod("HandleShellFormClosing", BindingFlags.Instance | BindingFlags.NonPublic);
            AssertTrue(closing is not null, "MainForm shell FormClosing handler exists");
            var closeArgs = new FormClosingEventArgs(CloseReason.UserClosing, cancel: false);
            closing!.Invoke(busyMain, new object?[] { busyMain, closeArgs });
            AssertTrue(closeArgs.Cancel, "busy FormClosing request is canceled");
            AssertContains("完成后才能退出", busyStatus.Text, "busy close attempt explains why it is blocked");
            AssertTrue(busyHint.Visible && busyHint.Text == "正在处理，请稍候；完成前不能切换或退出。", "busy shell shows only the actionable wait message");
        }
        finally
        {
            gate.Set();
            WaitForMaterialUiTask(first);
        }

        AssertTrue(!busyForm.IsBusy, "busy clears after worker returns");
        AssertEqual(1, busyCalls, "single processing call across busy/reentry");
        AssertTrue(busyProcess.Enabled && busyCopy.Enabled && busyInput.Enabled, "all interactive state restored after success");
        AssertTrue(!busyMain.IsBusy && busyNavDoor.Enabled && busyExit.Enabled, "success restores shell navigation and global exit");
        AssertTrue(!busyHint.Visible && busyHint.Text.Length == 0, "busy hint disappears again when work ends");
        AssertContains("已修正 1 组 / 3 个字符串", busyStatus.Text, "success status after releasing busy gate");
        AssertEqual("{\"a\":[\"甲/乙\",\"甲\",\"乙\"]}", busyForm.ResultText, "busy-blocked result applied after release");

        int staleCalls = 0;
        using var staleEntered = new ManualResetEventSlim(false);
        using var staleGate = new ManualResetEventSlim(false);
        using var staleForm = new MaterialTextWorkspace(
            text =>
            {
                Interlocked.Increment(ref staleCalls);
                staleEntered.Set();
                if (!staleGate.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("stale test gate timed out");
                return MaterialTextProcessor.Process(text);
            },
            _ => { });
        TextBox staleInput = FindMaterialControl<TextBox>(staleForm, "txtMaterialInput");
        TextBox staleOutput = FindMaterialControl<TextBox>(staleForm, "txtMaterialOutput");
        Button staleCopy = FindMaterialControl<Button>(staleForm, "btnCopyMaterialResult");
        Label staleStatus = FindMaterialControl<Label>(staleForm, "lblMaterialStatus");
        staleInput.Text = "{\"a\":[\"基材\",\"甲_乙\",\"\"]}";
        Task staleTask = staleForm.ProcessMaterialAsync();
        try
        {
            WaitForMaterialUiCondition(() => staleEntered.IsSet, "worker entered stale-input blocking processor");
            // Simulate a programmatic edit while the real UI input is disabled.
            staleInput.Text = "{\"b\":[\"基材\",\"丙_丁\",\"\"]}";
        }
        finally
        {
            staleGate.Set();
            WaitForMaterialUiTask(staleTask);
        }
        AssertEqual(1, staleCalls, "stale scenario made one processing call");
        AssertTrue(!staleForm.IsBusy, "stale-input processing returned to idle");
        AssertTrue(staleForm.ResultText is null && staleOutput.Text.Length == 0, "programmatic edit during processing discards stale result");
        AssertTrue(!staleCopy.Enabled, "stale result cannot be copied");
        AssertContains("输入已变化", staleStatus.Text, "stale result status explains it was discarded");
        AssertContains("请重新处理", staleStatus.Text, "stale result asks for explicit reprocessing");


        int staleFailureCalls = 0;
        using var staleFailureEntered = new ManualResetEventSlim(false);
        using var staleFailureGate = new ManualResetEventSlim(false);
        using var staleFailureForm = new MaterialTextWorkspace(
            text =>
            {
                Interlocked.Increment(ref staleFailureCalls);
                staleFailureEntered.Set();
                if (!staleFailureGate.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("stale failure test gate timed out");
                throw new ProcessingException("模拟阶段", "过期后失败");
            },
            _ => { });
        TextBox staleFailureInput = FindMaterialControl<TextBox>(staleFailureForm, "txtMaterialInput");
        TextBox staleFailureOutput = FindMaterialControl<TextBox>(staleFailureForm, "txtMaterialOutput");
        Button staleFailureCopy = FindMaterialControl<Button>(staleFailureForm, "btnCopyMaterialResult");
        Label staleFailureStatus = FindMaterialControl<Label>(staleFailureForm, "lblMaterialStatus");
        staleFailureInput.Text = "{\"a\":[\"基材\",\"甲_乙\",\"\"]}";
        Task staleFailureTask = staleFailureForm.ProcessMaterialAsync();
        try
        {
            WaitForMaterialUiCondition(() => staleFailureEntered.IsSet, "worker entered stale-failure blocking processor");
            staleFailureInput.Text = "{\"b\":[\"基材\",\"丙_丁\",\"\"]}";
        }
        finally
        {
            staleFailureGate.Set();
            WaitForMaterialUiTask(staleFailureTask);
        }
        AssertEqual(1, staleFailureCalls, "stale failure scenario made one processing call");
        AssertTrue(!staleFailureForm.IsBusy, "stale failed processing returned to idle");
        AssertTrue(staleFailureForm.ResultText is null && staleFailureOutput.Text.Length == 0, "stale failure has no result or output");
        AssertTrue(!staleFailureCopy.Enabled, "stale failure cannot be copied");
        AssertContains("输入已变化", staleFailureStatus.Text, "stale failure still explains the input changed");
        AssertTrue(!staleFailureStatus.Text.Contains("正在解析并修正材质字段", StringComparison.Ordinal), "stale failure must not leave the processing status behind");
    }

    private static void TestMaterialTextUiExplicitCopyAndFailure()
    {
        EnsureMaterialUiContext();
        int copyCalls = 0;
        bool fail = true;
        string? copied = null;
        using var form = new MaterialTextWorkspace(
            MaterialTextProcessor.Process,
            text =>
            {
                copyCalls++;
                if (fail) throw new InvalidOperationException("剪贴板忙");
                copied = text;
            });
        TextBox input = FindMaterialControl<TextBox>(form, "txtMaterialInput");
        TextBox output = FindMaterialControl<TextBox>(form, "txtMaterialOutput");
        Button copyButton = FindMaterialControl<Button>(form, "btnCopyMaterialResult");
        Label status = FindMaterialControl<Label>(form, "lblMaterialStatus");
        input.Text = MaterialSevenJson();
        RunMaterialUiProcess(form);
        string? successfulOutput = form.ResultText;
        AssertTrue(successfulOutput is not null && successfulOutput.Length > 0, "result ready for explicit copy");
        AssertEqual(0, copyCalls, "processing itself never writes clipboard");

        form.CopyResult();
        AssertEqual(1, copyCalls, "explicit copy called delegate exactly once");
        AssertTrue(copied is null, "failed clipboard call did not record content");
        AssertEqual(successfulOutput, form.ResultText, "copy failure retains result text");
        AssertEqual(successfulOutput, output.Text, "copy failure retains output box");
        AssertTrue(copyButton.Enabled, "copy failure keeps button available for retry");
        AssertContains("复制失败", status.Text, "copy failure visible");
        AssertContains("仍保留", status.Text, "copy failure says result retained");
        AssertContains("剪贴板忙", status.Text, "copy failure shows underlying reason");

        fail = false;
        form.CopyResult();
        AssertEqual(2, copyCalls, "retry after clipboard failure called delegate again");
        AssertEqual(successfulOutput, copied, "clipboard receives exact result text including all formatting");
        AssertEqual(successfulOutput, form.ResultText, "successful copy does not mutate result");
        AssertEqual(successfulOutput, output.Text, "successful copy does not mutate output box");
        AssertTrue(copyButton.Enabled, "successful copy can be repeated without losing state");
        AssertContains("已复制", status.Text, "copy success visible");
    }

    private static void TestMainFormTopNavigationAndInitialState()
    {
        using var main = new MainForm();
        Size designedMinimum = main.MinimumSize;
        main.Show();
        Application.DoEvents();
        AssertEqual("拆单JSON后处理", main.Text, "new product window title");
        AssertEqual(new Size(900, 760), designedMinimum, "designed minimum window leaves room for the top nav plus both door path fields");
        // Windows caps MinimumSize to the desktop working area (the 1024x768 GitHub runner reports 900x718 after Show).
        // Check the intent at the actual minimum rather than assuming the desktop can honor 900x760 pixels.
        main.Size = main.MinimumSize;
        Application.DoEvents();
        TextBox minimumInput = FindMaterialControl<TextBox>(main, "txtInputPath");
        TextBox minimumOutput = FindMaterialControl<TextBox>(main, "txtOutputPath");
        Rectangle visibleClient = main.ClientRectangle;
        Rectangle inputBounds = main.RectangleToClient(minimumInput.RectangleToScreen(minimumInput.ClientRectangle));
        Rectangle outputBounds = main.RectangleToClient(minimumOutput.RectangleToScreen(minimumOutput.ClientRectangle));
        AssertTrue(inputBounds.Width > 0 && inputBounds.Height > 0 && visibleClient.Contains(inputBounds), $"minimum window keeps the door input path visible (bounds {inputBounds}, client {visibleClient})");
        AssertTrue(outputBounds.Width > 0 && outputBounds.Height > 0 && visibleClient.Contains(outputBounds), $"minimum window keeps the door output path visible (bounds {outputBounds}, client {visibleClient})");
        AssertTrue(DescendantLabels(main).Any(l => l.Text == "拆单JSON后处理"), "new product title is visible in the header");
        AssertTrue(DescendantLabels(main).Any(l => l.Text == "拆"), "new brand monogram replaces old K mark");
        AssertTrue(!DescendantLabels(main).Any(l => l.Text.Contains("酷家乐JSON后处理", StringComparison.Ordinal)), "old product name is gone from UI labels");
        AssertTrue(!DescendantLabels(main).Any(l => l.Text.Contains("两个独立工作区", StringComparison.Ordinal) || l.Text.Contains("切换时各自现场保留", StringComparison.Ordinal)), "implementation-facing workspace hint copy is removed from the UI");
        AssertTrue(DescendantLabels(main).Any(l => l.Text == "门板改名与材质字段修正"), "brand subtitle states the two tasks without implementation jargon");
        Label idleHint = FindMaterialControl<Label>(main, "lblWorkspaceHint");
        AssertTrue(!idleHint.Visible && idleHint.Text.Length == 0, "idle nav hint is hidden instead of teaching internal workspace mechanics");

        Button navDoor = FindMaterialControl<Button>(main, "btnNavDoorRename");
        Button navMaterial = FindMaterialControl<Button>(main, "btnNavMaterialText");
        Button exit = FindMaterialControl<Button>(main, "btnExit");
        Button rename = FindMaterialControl<Button>(main, "btnRenameDoors");
        Button export = FindMaterialControl<Button>(main, "btnExportFile");
        Button select = FindMaterialControl<Button>(main, "btnSelectFile");
        AssertEqual("修改门板名称", navDoor.Text, "top nav door text");
        AssertEqual("修正材质字段", navMaterial.Text, "top nav material text");
        AssertEqual("退出", exit.Text, "global exit text");
        AssertEqual("选择文件…", select.Text, "door select text preserved");
        AssertEqual("修改门板名称", rename.Text, "door rename action preserved");
        AssertEqual("导出后处理文件", export.Text, "door export action preserved");

        var navLayout = navDoor.Parent as TableLayoutPanel ?? throw new Exception("top nav should be a TableLayoutPanel");
        AssertTrue(ReferenceEquals(navDoor.Parent, navMaterial.Parent) && ReferenceEquals(navDoor.Parent, exit.Parent), "two nav tabs and global exit share one top navigation bar");
        AssertEqual(0, navLayout.GetColumn(navDoor), "door tab at top nav column 0");
        AssertEqual(1, navLayout.GetColumn(navMaterial), "material tab at top nav column 1");
        AssertEqual(3, navLayout.GetColumn(exit), "global exit stays in top navigation, separate from page actions");
        AssertEqual(navDoor.Height, navMaterial.Height, "two workspace tabs have equal height");
        AssertEqual(navDoor.Width, navMaterial.Width, "two workspace tabs have equal width");

        var footerLayout = rename.Parent as TableLayoutPanel ?? throw new Exception("door page footer should be a TableLayoutPanel");
        AssertTrue(ReferenceEquals(rename.Parent, export.Parent), "door rename and export remain in the door workspace footer");
        AssertEqual(3, footerLayout.ColumnCount, "door workspace footer has three columns");
        AssertEqual(0, footerLayout.GetColumn(rename), "door rename remains column 0");
        AssertEqual(2, footerLayout.GetColumn(export), "door export remains column 2");
        AssertTrue(!ReferenceEquals(exit.Parent, footerLayout), "global exit is not in the door workspace footer");
        AssertTrue(!ReferenceEquals(navDoor.Parent, rename.Parent), "top navigation is separate from page action footer");
        AssertEqual(0, main.Controls.Find("linkTextBatchMode", true).Length, "old secondary material link is gone");
        AssertEqual(0, main.Controls.Find("btnCloseTextBatch", true).Length, "old material modal close button is gone");

        AssertTrue(!main.AllowDrop && !main.MaterialWorkspace.AllowDrop && main.DoorWorkspace.AllowDrop, "drag-drop belongs only to the door workspace");
        AssertTrue(main.IsDoorWorkspaceActive, "default workspace is door rename");
        AssertTrue(main.DoorWorkspace.Visible && !main.MaterialWorkspace.Visible, "initial workspace visibility shows only door page");
        AssertTrue(main.AcceptButton is null, "initial no-file door page has no default action");
        AssertTrue(navDoor.Enabled && navMaterial.Enabled && exit.Enabled, "top nav and exit usable while idle");
        AssertTrue(rename is UiButton { Variant: UiButtonVariant.Primary } && export is UiButton { Variant: UiButtonVariant.Secondary }, "empty door state styles rename as primary and export as secondary until a prepared result exists");

        navMaterial.PerformClick();
        Application.DoEvents();
        AssertTrue(!main.IsDoorWorkspaceActive, "clicking top material tab switches active workspace");
        AssertTrue(main.MaterialWorkspace.Visible && !main.DoorWorkspace.Visible, "material workspace visibility follows nav click");
        Button process = FindMaterialControl<Button>(main.MaterialWorkspace, "btnProcessMaterialText");
        TextBox materialInput = FindMaterialControl<TextBox>(main.MaterialWorkspace, "txtMaterialInput");
        AssertTrue(main.AcceptButton is null, "empty material page has no disabled default action");
        materialInput.Text = "   ";
        Application.DoEvents();
        AssertTrue(main.AcceptButton is null, "whitespace-only material input has no default action");
        materialInput.Text = "{\"a\":[\"基材\",\"甲_乙\",\"\"]}";
        Application.DoEvents();
        AssertTrue(ReferenceEquals(main.AcceptButton, process), "Enter activates the material primary action when input is valid");
        AssertEqual("当前标签页", navMaterial.AccessibleDescription, "active material tab exposes selected state");

        navDoor.PerformClick();
        Application.DoEvents();
        AssertTrue(main.IsDoorWorkspaceActive, "clicking door tab returns to default workspace");
        AssertTrue(main.DoorWorkspace.Visible && !main.MaterialWorkspace.Visible, "door workspace visibility follows nav click");
        AssertTrue(main.AcceptButton is null, "returning to no-file door page clears material default button");
        AssertEqual("当前标签页", navDoor.AccessibleDescription, "active door tab exposes selected state");
        AssertTrue(select.Focused, "returning to an empty door page focuses file selection");
    }

    private static void TestMainFormWorkspaceIsolationPreservesState()
    {
        string dir = NewCase("v2_workspace_state_isolation");
        byte[] inputBytes = RootBytes(Parent("p", Arr(Child("c", "旧名称", parameters: Arr(KmfEntry("1"))))));
        string inputPath = WriteBytes(dir, "input.json", inputBytes);

        using var main = new MainForm();
        main.Show();
        Application.DoEvents();
        DoorRenameWorkspace door = main.DoorWorkspace;
        MaterialTextWorkspace material = main.MaterialWorkspace;

        var select = typeof(DoorRenameWorkspace).GetMethod("SelectFile", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var preparedField = typeof(DoorRenameWorkspace).GetField("_prepared", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var inputField = typeof(DoorRenameWorkspace).GetField("_inputPath", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var outputField = typeof(DoorRenameWorkspace).GetField("_outputPath", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var lastExportField = typeof(DoorRenameWorkspace).GetField("_lastExportPath", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var update = typeof(DoorRenameWorkspace).GetMethod("UpdateInteractiveState", BindingFlags.Instance | BindingFlags.NonPublic)!;
        TextBox inputBox = FindMaterialControl<TextBox>(door, "txtInputPath");
        TextBox outputBox = FindMaterialControl<TextBox>(door, "txtOutputPath");
        Button renameButton = FindMaterialControl<Button>(door, "btnRenameDoors");
        Button exportButton = FindMaterialControl<Button>(door, "btnExportFile");
        select.Invoke(door, new object[] { inputPath });
        var prepared = JsonPostProcessor.PrepareModification(inputPath);
        preparedField.SetValue(door, prepared);
        lastExportField.SetValue(door, "previous-export.json");
        update.Invoke(door, null);
        string outputBefore = (string?)outputField.GetValue(door) ?? throw new Exception("door output path missing");
        AssertEqual(inputPath, inputBox.Text, "door input box reflects selected path before switching");
        AssertEqual(outputBefore, outputBox.Text, "door output box reflects default output before switching");
        AssertTrue(renameButton.Enabled && exportButton.Enabled, "prepared door has both rename and export enabled before switching");
        AssertTrue(ReferenceEquals(main.AcceptButton, exportButton), "prepared door exposes export as shell default before switching");
        AssertTrue(exportButton is UiButton { Variant: UiButtonVariant.Primary } && renameButton is UiButton { Variant: UiButtonVariant.Secondary }, "prepared state has one primary action: export, not two competing primaries");

        TextBox materialInput = FindMaterialControl<TextBox>(material, "txtMaterialInput");
        materialInput.Text = "{\"a\":[\"基材\",\"甲_乙\",\"\"]}";
        WaitForMaterialUiTask(material.ProcessMaterialAsync());
        string materialBefore = materialInput.Text;
        string? materialResult = material.ResultText;
        TextBox materialOutput = FindMaterialControl<TextBox>(material, "txtMaterialOutput");
        Button materialProcess = FindMaterialControl<Button>(material, "btnProcessMaterialText");
        Button materialCopy = FindMaterialControl<Button>(material, "btnCopyMaterialResult");
        string materialOutputBefore = materialOutput.Text;
        AssertTrue(materialResult is not null && materialResult.Length > 0, "material result exists before switching workspaces");
        AssertEqual(materialResult, materialOutputBefore, "material output box already has the result before switching");
        AssertTrue(materialProcess.Enabled && materialCopy.Enabled, "material process and copy enabled before switching");

        main.ShowMaterialWorkspace();
        AssertTrue(!main.IsDoorWorkspaceActive, "material workspace active during isolation check");
        AssertTrue(ReferenceEquals(prepared, preparedField.GetValue(door)), "switching to material preserves door prepared result");
        AssertEqual(inputPath, (string?)inputField.GetValue(door), "switching to material preserves door input path");
        AssertEqual(outputBefore, (string?)outputField.GetValue(door), "switching to material preserves door output path field");
        AssertEqual("previous-export.json", (string?)lastExportField.GetValue(door), "switching to material preserves door last-export path");
        AssertEqual(inputPath, inputBox.Text, "switching to material preserves door input box text");
        AssertEqual(outputBefore, outputBox.Text, "switching to material preserves door output box text");
        AssertTrue(renameButton.Enabled && exportButton.Enabled, "switching to material keeps prepared door actions enabled");
        AssertEqual(materialResult, material.ResultText, "material result survives first switch");
        AssertEqual(materialBefore, materialInput.Text, "material input survives first switch");
        AssertEqual(materialOutputBefore, materialOutput.Text, "material output box survives first switch");
        AssertTrue(materialProcess.Enabled && materialCopy.Enabled, "material action states survive first switch");
        AssertTrue(ReferenceEquals(main.AcceptButton, materialProcess), "material page takes its default button after switch");

        main.ShowDoorWorkspace();
        AssertTrue(main.IsDoorWorkspaceActive, "door workspace active after switching back");
        AssertTrue(ReferenceEquals(prepared, preparedField.GetValue(door)), "switching back preserves door prepared result");
        AssertEqual(inputPath, (string?)inputField.GetValue(door), "switching back preserves door input path");
        AssertEqual(outputBefore, (string?)outputField.GetValue(door), "switching back preserves door output path field");
        AssertEqual("previous-export.json", (string?)lastExportField.GetValue(door), "switching back preserves door last-export path");
        AssertEqual(inputPath, inputBox.Text, "switching back preserves door input box text");
        AssertEqual(outputBefore, outputBox.Text, "switching back preserves door output box text");
        AssertTrue(renameButton.Enabled && exportButton.Enabled, "switching back restores prepared door action states");
        AssertTrue(ReferenceEquals(main.AcceptButton, exportButton), "switching back restores export as the shell default button");
        AssertTrue(exportButton.Focused, "switching back focuses the prepared door primary action instead of reselecting file");
        AssertEqual(materialResult, material.ResultText, "switching back preserves material result");
        AssertEqual(materialBefore, materialInput.Text, "switching back preserves material input");
        AssertEqual(materialOutputBefore, materialOutput.Text, "switching back preserves material output box");
        AssertTrue(materialProcess.Enabled && materialCopy.Enabled, "switching back keeps material action states enabled");

        main.ShowMaterialWorkspace();
        AssertEqual(materialResult, material.ResultText, "second material visit still has material result");
        AssertEqual(materialOutputBefore, materialOutput.Text, "second material visit still has material output");
        main.ShowDoorWorkspace();
        AssertTrue(ReferenceEquals(prepared, preparedField.GetValue(door)), "second door visit still has prepared result");
        AssertTrue(ReferenceEquals(main.AcceptButton, exportButton), "second door visit still uses export default");
    }

    private static void TestMainFormDoorBusyBlocksNavigationAndClose()
    {
        using var main = new MainForm();
        main.Show();
        Application.DoEvents();
        DoorRenameWorkspace door = main.DoorWorkspace;
        FieldInfo? busyField = typeof(DoorRenameWorkspace).GetField("_busy", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo? update = typeof(DoorRenameWorkspace).GetMethod("UpdateInteractiveState", BindingFlags.Instance | BindingFlags.NonPublic);
        AssertTrue(busyField is not null && update is not null, "door workspace busy test seam is available via non-public fields");
        Button navDoor = FindMaterialControl<Button>(main, "btnNavDoorRename");
        Button navMaterial = FindMaterialControl<Button>(main, "btnNavMaterialText");
        Button exit = FindMaterialControl<Button>(main, "btnExit");
        Label doorStatus = FindMaterialControl<Label>(door, "lblStatus");
        busyField!.SetValue(door, true);
        try
        {
            update!.Invoke(door, null);
            AssertTrue(main.IsBusy, "host shell sees the door workspace busy flag");
            AssertTrue(navDoor.Enabled, "active door tab remains visibly selected while its worker is busy");
            AssertTrue(!navMaterial.Enabled && !exit.Enabled, "busy door disables the material tab and global exit");
            AssertTrue(main.AcceptButton is null, "busy door clears the default button");
            main.ShowMaterialWorkspace();
            AssertTrue(main.IsDoorWorkspaceActive, "busy door blocks programmatic switch to material workspace");
            main.Close();
            Application.DoEvents();
            AssertTrue(main.Visible, "busy door FormClosing request is canceled");
            AssertContains("完成后才能退出", doorStatus.Text, "busy door close attempt explains why it is blocked");
        }
        finally
        {
            busyField.SetValue(door, false);
            update!.Invoke(door, null);
        }
        AssertTrue(!main.IsBusy && navMaterial.Enabled && exit.Enabled, "door busy end restores the material tab and global exit");

        // Real ModifyNamesAsync path through an injectable screen gate: no modal report is opened, and the screen returns cancel.
        string asyncDir = NewCase("v2_door_real_async_gate");
        byte[] asyncBytes = RootBytes(Parent("p", Arr(Child("c", "旧名称", parameters: Arr(KmfEntry("1"))))));
        string asyncInput = WriteBytes(asyncDir, "input.json", asyncBytes);
        ScreeningResult screening = JsonPostProcessor.ScreenFile(asyncInput);
        using var screenEntered = new ManualResetEventSlim(false);
        using var screenGate = new ManualResetEventSlim(false);
        int confirmCalls = 0;
        door.ScreenFileOverride = _ =>
        {
            screenEntered.Set();
            if (!screenGate.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("door screen gate timed out");
            return screening;
        };
        door.ConfirmScreeningOverride = _ =>
        {
            Interlocked.Increment(ref confirmCalls);
            return false;
        };
        var select = typeof(DoorRenameWorkspace).GetMethod("SelectFile", BindingFlags.Instance | BindingFlags.NonPublic)!;
        select.Invoke(door, new object[] { asyncInput });
        MethodInfo? modify = typeof(DoorRenameWorkspace).GetMethod("ModifyNamesAsync", BindingFlags.Instance | BindingFlags.NonPublic);
        AssertTrue(modify is not null, "DoorRenameWorkspace real async method is available for gate test");
        Task runningModify = (Task)modify!.Invoke(door, null)!;
        try
        {
            WaitForMaterialUiCondition(() => screenEntered.IsSet, "real door ModifyNamesAsync enters gated screen worker");
            AssertTrue(door.IsBusy && main.IsBusy, "real async door path raises both workspace and shell busy flags");
            AssertTrue(!navMaterial.Enabled && !exit.Enabled, "real async door path disables switch and exit");
            AssertTrue(main.AcceptButton is null, "real async door path clears default button");
            main.ShowMaterialWorkspace();
            AssertTrue(main.IsDoorWorkspaceActive, "real async door path blocks programmatic switch");
            main.Close();
            Application.DoEvents();
            AssertTrue(main.Visible, "real async door path cancels Close request");
            AssertContains("完成后才能退出", doorStatus.Text, "real async door path explains why close is blocked");
        }
        finally
        {
            screenGate.Set();
            WaitForMaterialUiTask(runningModify);
        }
        AssertTrue(!door.IsBusy && !main.IsBusy, "real async door path clears busy flags after cancellation");
        AssertTrue(navMaterial.Enabled && exit.Enabled, "real async door path restores switch and exit after completion");
        AssertEqual(1, confirmCalls, "gated screen result reaches the confirmation path exactly once");
        AssertContains("已取消修改", doorStatus.Text, "gated cancellation settles status and leaves no modal report open");
    }
}
