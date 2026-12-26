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

    private static void RunMaterialUiProcess(TextBatchForm form)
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
        using var form = new TextBatchForm(
            text => { calls++; return MaterialTextProcessor.Process(text); },
            _ => copyCalls++);

        TextBox input = FindMaterialControl<TextBox>(form, "txtMaterialInput");
        TextBox output = FindMaterialControl<TextBox>(form, "txtMaterialOutput");
        Button processButton = FindMaterialControl<Button>(form, "btnProcessMaterialText");
        Button copyButton = FindMaterialControl<Button>(form, "btnCopyMaterialResult");
        Button closeButton = FindMaterialControl<Button>(form, "btnCloseTextBatch");
        Label status = FindMaterialControl<Label>(form, "lblMaterialStatus");

        AssertTrue(input.Multiline && !input.ReadOnly && !input.WordWrap && input.ScrollBars == ScrollBars.Both, "input is editable multiline nowrap with both scrollbars");
        AssertTrue(input.AcceptsReturn && input.AcceptsTab && input.MaxLength == 0, "input accepts returns/tabs and has no character limit");
        AssertTrue(output.Multiline && output.ReadOnly && !output.WordWrap && output.ScrollBars == ScrollBars.Both, "output is read-only multiline nowrap with both scrollbars");
        AssertTrue(!processButton.Enabled && !copyButton.Enabled, "empty input disables process and copy");
        AssertTrue(closeButton.Enabled && input.Enabled, "empty form input and close are usable");
        AssertContains("请粘贴", status.Text, "initial status asks for input");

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
        AssertTrue(copyButton.Enabled && processButton.Enabled && input.Enabled && closeButton.Enabled, "success restores available controls");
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
        AssertContains("输入文本未被修改", status.Text, "malformed JSON says input text is unchanged");

        string noHit = "{\"a\":[\"x\",\"y_z\",\"third\"]}";
        input.Text = noHit;
        RunMaterialUiProcess(form);
        AssertEqual(3, calls, "no-hit reached one processor call");
        AssertEqual(noHit, form.ResultText, "no-hit result equals exactly input");
        AssertEqual(noHit, output.Text, "no-hit output equals exactly input");
        AssertContains("无需修改", status.Text, "no-hit status is explicit");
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
        using (var form = new TextBatchForm(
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
            AssertContains("已清空旧结果", status.Text, "failure says previous result cleared");
            AssertContains("输入文本未被修改", status.Text, "failure preserves input guarantee");
        }

        int busyCalls = 0;
        using var entered = new ManualResetEventSlim(false);
        using var gate = new ManualResetEventSlim(false);
        using var busyForm = new TextBatchForm(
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
        Button busyClose = FindMaterialControl<Button>(busyForm, "btnCloseTextBatch");
        Label busyStatus = FindMaterialControl<Label>(busyForm, "lblMaterialStatus");
        busyInput.Text = "{\"a\":[\"基材\",\"甲_乙\",\"\"]}";

        Task first = busyForm.ProcessMaterialAsync();
        try
        {
            WaitForMaterialUiCondition(() => entered.IsSet, "worker entered blocking processor");
            AssertTrue(busyForm.IsBusy, "busy flag true while worker is blocked");
            Task duplicate = busyForm.ProcessMaterialAsync();
            AssertTrue(duplicate.IsCompleted, "reentrant process request returns without waiting");
            AssertEqual(1, Volatile.Read(ref busyCalls), "reentrancy did not call processor again");
            AssertTrue(!busyProcess.Enabled && !busyCopy.Enabled && !busyClose.Enabled && !busyInput.Enabled, "busy state disables input, process, copy, and close button");
            AssertEqual("正在处理…", busyProcess.Text, "busy process label");

            MethodInfo? closing = typeof(TextBatchForm).GetMethod("HandleTextFormClosing", BindingFlags.Instance | BindingFlags.NonPublic);
            AssertTrue(closing is not null, "text form FormClosing handler exists");
            var closeArgs = new FormClosingEventArgs(CloseReason.UserClosing, cancel: false);
            closing!.Invoke(busyForm, new object?[] { busyForm, closeArgs });
            AssertTrue(closeArgs.Cancel, "busy FormClosing request is canceled");
            AssertContains("完成当前操作后才能关闭", busyStatus.Text, "busy close attempt explains why it is blocked");
        }
        finally
        {
            gate.Set();
            WaitForMaterialUiTask(first);
        }

        AssertTrue(!busyForm.IsBusy, "busy clears after worker returns");
        AssertEqual(1, busyCalls, "single processing call across busy/reentry");
        AssertTrue(busyProcess.Enabled && busyCopy.Enabled && busyClose.Enabled && busyInput.Enabled, "all interactive state restored after success");
        AssertContains("已修正 1 组 / 3 个字符串", busyStatus.Text, "success status after releasing busy gate");
        AssertEqual("{\"a\":[\"甲/乙\",\"甲\",\"乙\"]}", busyForm.ResultText, "busy-blocked result applied after release");

        int staleCalls = 0;
        using var staleEntered = new ManualResetEventSlim(false);
        using var staleGate = new ManualResetEventSlim(false);
        using var staleForm = new TextBatchForm(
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
        AssertContains("输入在处理期间发生变化", staleStatus.Text, "stale result status explains it was discarded");
        AssertContains("请重新点击", staleStatus.Text, "stale result asks for explicit reprocessing");


        int staleFailureCalls = 0;
        using var staleFailureEntered = new ManualResetEventSlim(false);
        using var staleFailureGate = new ManualResetEventSlim(false);
        using var staleFailureForm = new TextBatchForm(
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
        AssertContains("输入在处理期间发生变化", staleFailureStatus.Text, "stale failure still explains the input changed");
        AssertTrue(!staleFailureStatus.Text.Contains("正在内存中解析", StringComparison.Ordinal), "stale failure must not leave the processing status behind");
    }

    private static void TestMaterialTextUiExplicitCopyAndFailure()
    {
        EnsureMaterialUiContext();
        int copyCalls = 0;
        bool fail = true;
        string? copied = null;
        using var form = new TextBatchForm(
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

    private static void TestMaterialTextMainEntryPreservesFileLayout()
    {
        using var main = new MainForm();
        LinkLabel link = FindMaterialControl<LinkLabel>(main, "linkTextBatchMode");
        Button rename = FindMaterialControl<Button>(main, "btnRenameDoors");
        Button export = FindMaterialControl<Button>(main, "btnExportFile");
        Button exit = FindMaterialControl<Button>(main, "btnExit");
        Button select = FindMaterialControl<Button>(main, "btnSelectFile");

        AssertContains("粘贴 JSON", link.Text, "text mode entry label");
        AssertContains("修正材质字段", link.Text, "text mode entry explains purpose");
        AssertEqual("打开粘贴 JSON 材质字段修正", link.AccessibleName, "text mode accessible name");
        AssertTrue(link.Enabled, "text mode entry enabled while idle");
        AssertEqual("选择文件…", select.Text, "original file select text preserved");
        AssertEqual("修改门板名称", rename.Text, "original rename action text preserved");
        AssertEqual("导出后处理文件", export.Text, "original export action text preserved");
        AssertEqual("退出", exit.Text, "original exit action text preserved");
        AssertTrue(ReferenceEquals(rename.Parent, export.Parent) && ReferenceEquals(export.Parent, exit.Parent) && ReferenceEquals(rename.Parent, exit.Parent), "original three footer buttons stay in the same footer layout");
        var footerLayout = rename.Parent as TableLayoutPanel ?? throw new Exception("original footer should be a TableLayoutPanel");
        AssertEqual(4, footerLayout.Controls.Count, "footer retains its original four controls");
        AssertEqual(0, footerLayout.GetColumn(rename), "rename remains footer column 0");
        AssertEqual(2, footerLayout.GetColumn(export), "export remains footer column 2");
        AssertEqual(3, footerLayout.GetColumn(exit), "exit remains footer column 3");
        AssertEqual(4, footerLayout.ColumnCount, "footer is still the original four-column layout");
        AssertTrue(!ReferenceEquals(link.Parent, rename.Parent), "text entry is not inserted into original footer");
        var contentLayout = link.Parent as TableLayoutPanel ?? throw new Exception("text entry should be in a TableLayoutPanel");
        AssertEqual(6, contentLayout.GetRow(link), "text entry reuses original blank content row 6");
        AssertTrue(!rename.Enabled && !export.Enabled, "initial no-file state still disables file actions");
        AssertTrue(select.Enabled && exit.Enabled, "initial file select and exit stay enabled");
    }
}
