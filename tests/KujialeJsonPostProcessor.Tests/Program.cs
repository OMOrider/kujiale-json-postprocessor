using System.ComponentModel;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;
using KujialeJsonPostProcessor.App;

namespace KujialeJsonPostProcessor.Tests;

internal static partial class Program
{
    private static int _passed;
    private static int _failed;
    private static int _skipped;
    private static string _samplePath = "";
    private static byte[] _sampleBytes = Array.Empty<byte>();
    private static string _tempRoot = "";
    private static string _oldReferencePath = "";
    private static int _caseNumber;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--material-sample")
            return RunMaterialSampleVerification(args);

        bool hasPrivateSample = args.Length >= 1;
        if (hasPrivateSample)
        {
            _samplePath = Path.GetFullPath(args[0]);
            _sampleBytes = File.ReadAllBytes(_samplePath);
        }
        if (args.Length >= 2)
        {
            _oldReferencePath = Path.GetFullPath(args[1]);
            if (!File.Exists(_oldReferencePath)) throw new FileNotFoundException("Archived old-layout reference not found.", _oldReferencePath);
        }
        bool hasArchivedReference = args.Length >= 2;

        _tempRoot = Path.Combine(Path.GetTempPath(), "KujialeJsonPostProcessor_Tests_" + Guid.NewGuid().ToString("N") + " 空格#中文");
        Directory.CreateDirectory(_tempRoot);
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("=== KujialeJsonPostProcessor.Core automated tests ===");
        Console.WriteLine("[usage] 无参数：仅运行不含私有数据的通用测试；传入两个参数：同时运行私有金标准回归；--material-sample <处理前> <处理后>：仅回放材质文本样本。");
        Console.WriteLine("sample=" + (hasPrivateSample ? _samplePath : "(未提供；金标准用例跳过)"));
        Console.WriteLine("temp=" + _tempRoot);

        try
        {
            Test("KMFX normalization and mapping", TestNormalizationAndMapping);
            if (hasPrivateSample)
            {
                Test("Golden new sample: end-to-end, report data, byte-fidelity", () => TestGoldenNewSample());
                Test("Golden new sample: overwrite existing target and determinism", TestGoldenOverwriteAndDeterminism);
                Test("Golden new sample: all names conform + double prefix prefixing", TestGoldenIdempotenceAndDoublePrefix);
            }
            else
            {
                Skip("Golden new sample: end-to-end, report data, byte-fidelity", "需私有样本");
                Skip("Golden new sample: overwrite existing target and determinism", "需私有样本");
                Skip("Golden new sample: all names conform + double prefix prefixing", "需私有样本");
            }
            if (hasArchivedReference)
                Test("Old-layout reference compatibility: ignoreParameters still accepted", TestOldLayoutReference);
            else
                Skip("Old-layout reference compatibility: ignoreParameters still accepted", "需私有旧版参考");
            Test("Dual location: active parameters.name and old ignoreParameters both hit", TestDualLocation);
            Test("Child negative cases: bare openDirection/simpleName/const do not hit", TestChildNegativeCases);
            Test("v1.5 fallback: active openDirection+开门方向 hits only without KMFX", TestOpenDirectionFallback);
            Test("ignored flag (true/false/missing/wrong type) does not affect business", TestIgnoredFlag);
            Test("Parent search recursive at arbitrary depth", TestNestedParent);
            Test("Parent requires prodCatId==498 and parameters.simpleName==KMFX", TestParentFilters);
            Test("Only direct children, grandchildren ignored", TestNoGrandchildren);
            Test("Middle excluded after hit; invalid excluded values do not fail", TestExcludedInvalidNotFail);
            Test("Invalid KMFX values fail closed and keep sentinel/temp clean", TestInvalidKmfValues);
            Test("Duplicate KMFX conflicts fail closed; equal duplicates accepted", TestDuplicates);
            Test("Structural/encoding/JSON failures fail closed without output", TestStructuralAndParseFailures);
            Test("Missing input and locked target are caught; old target preserved", TestFileFailures);
            Test("Zero matches: identical bytes, overwrite flag, double prefix on prefixed filename", TestZeroMatchesAndPrefix);
            Test("Already conforming targets: no text change, status and counts", TestAlreadyConforming);
            Test("Raw byte fidelity: BOM, whitespace, escapes, numeric literals, non-ASCII", TestRawBytesFidelity);
            Test("Report text formatter includes all run/summary/target info", TestReportFormatter);
            Test("Screening step is read-only and previews the same targets", TestScreeningReadOnly);
            Test("Screening token rejects changed input and allows fresh rescreening", TestScreeningChangedGuard);
            Test("PrepareModification keeps result in memory and ExportPrepared can be repeated", TestPrepareInMemoryAndRepeatedExport);
            Test("Stale confirmation and export failures fail closed; prepared result can retry", TestPrepareGuardAndExportFailures);
            Test("Exact numbers reject decimal rounding and underflow", TestExactNumericBoundaries);
            Test("Export rejects input aliases and preserves original bytes", TestInputAliasProtection);
            Test("Export overwrite authorization blocks unapproved existing targets", TestOverwriteAuthorization);
            Test("Cleanup failures are reported and export clock runs before commit", TestCleanupReportingAndClock);
            Test("UI invalid selection preserves prepared state and error text is truthful", TestUiSelectionAndErrorText);
            Test("Material text: 7 groups/21 strings with exact untouched formatting", TestMaterialTextSevenGroupsAndFormatFidelity);
            Test("Material text: candidate boundaries, object names and nested arrays", TestMaterialTextCandidatesAndNested);
            Test("Material text: no-hit and idempotent output are unchanged", TestMaterialTextNoHitAndIdempotent);
            Test("Material text: quote, backslash, newline and other escapes stay valid", TestMaterialTextEscaping);
            Test("Material text: strict JSON/UTF-16 failures produce no result", TestMaterialTextStrictFailures);
            Test("Material text UI: success, input invalidation, invalid JSON and no-hit", TestMaterialTextUiSuccessInvalidateNoHit);
            Test("Material text UI: failure clears result; busy rejects reentry/close", TestMaterialTextUiFailureReentryAndClose);
            Test("Material text UI: explicit copy only and retry after copy failure", TestMaterialTextUiExplicitCopyAndFailure);
            Test("Main shell: top navigation, new brand and independent workspaces", TestMainFormTopNavigationAndInitialState);
            Test("Main shell: switching preserves both workspace states", TestMainFormWorkspaceIsolationPreservesState);
            Test("Main shell: busy door workspace blocks navigation and close", TestMainFormDoorBusyBlocksNavigationAndClose);
        }
        finally
        {
            try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
        }

        Console.WriteLine();
        Console.WriteLine("RESULT: passed=" + _passed + " failed=" + _failed + " skipped=" + _skipped);
        if (_failed > 0)
        {
            foreach (var f in _failures) Console.Error.WriteLine(f);
            return 1;
        }
        if (!hasPrivateSample && (_passed != 37 || _skipped != 4))
        {
            Console.Error.WriteLine("ERROR: public regression must execute exactly 37 passed and 4 skipped tests.");
            return 1;
        }
        if (hasPrivateSample && _passed + _skipped != 41)
        {
            Console.Error.WriteLine("ERROR: private regression must execute exactly 41 tests.");
            return 1;
        }
        return 0;
    }

    private static void Skip(string name, string reason)
    {
        _skipped++;
        Console.WriteLine("[SKIP] " + name + " :: " + reason);
    }

    private static readonly List<string> _failures = new();

    private static void Test(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine("[PASS] " + name);
        }
        catch (Exception ex)
        {
            _failed++;
            string message = "[FAIL] " + name + " :: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace;
            _failures.Add(message);
            Console.Error.WriteLine(message);
        }
    }

    private static void AssertTrue(bool condition, string label)
    {
        if (!condition) throw new Exception("AssertTrue failed: " + label);
    }

    private static void AssertEqual<T>(T expected, T actual, string label)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception(label + ": expected=[" + expected + "] actual=[" + actual + "]");
    }

    private static void AssertContains(string needle, string? haystack, string label)
    {
        if (haystack is null || !haystack.Contains(needle, StringComparison.Ordinal))
            throw new Exception(label + ": missing [" + needle + "] in [" + haystack + "]");
    }

    private static void AssertByteEqual(byte[] expected, byte[] actual, string label)
    {
        if (expected.Length != actual.Length)
            throw new Exception(label + ": length expected=" + expected.Length + " actual=" + actual.Length);
        for (int i = 0; i < expected.Length; i++)
            if (expected[i] != actual[i]) throw new Exception(label + ": differs at byte " + i + " expected=" + expected[i] + " actual=" + actual[i]);
    }

    private static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static string NewCase(string label)
    {
        string dir = Path.Combine(_tempRoot, (_caseNumber++).ToString("D2") + "_" + label);
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string WriteBytes(string dir, string fileName, byte[] bytes)
    {
        string path = Path.Combine(dir, fileName);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static JsonArray Arr(params JsonNode?[] items)
    {
        var a = new JsonArray();
        foreach (var item in items) a.Add(item);
        return a;
    }

    private static JsonObject KmfEntry(string value)
    {
        return new JsonObject { ["name"] = "KMFX", ["value"] = value };
    }

    private static JsonObject ParentParam()
    {
        return new JsonObject { ["name"] = "openDirection", ["simpleName"] = "KMFX", ["value"] = "1" };
    }

    private static JsonObject Child(string id, string name, JsonArray? parameters = null, JsonArray? ignoreParameters = null, JsonArray? subModels = null)
    {
        var o = new JsonObject { ["id"] = id, ["modelName"] = name };
        if (parameters is not null) o["parameters"] = parameters;
        if (ignoreParameters is not null) o["ignoreParameters"] = ignoreParameters;
        if (subModels is not null) o["subModels"] = subModels;
        return o;
    }

    private static JsonObject Parent(string id, JsonArray children, string name = "合格父模型", int? prodCatId = 498, JsonArray? parameters = null)
    {
        var o = new JsonObject { ["id"] = id, ["modelName"] = name };
        if (prodCatId.HasValue) o["prodCatId"] = prodCatId.Value;
        o["parameters"] = parameters ?? Arr(ParentParam());
        o["subModels"] = children;
        return o;
    }

    private static byte[] RootBytes(params JsonObject[] roots)
    {
        var root = new JsonObject { ["paramModel"] = Arr(roots) };
        return JsonBytes(root);
    }

    private static byte[] JsonBytes(JsonNode root)
    {
        var options = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        return Encoding.UTF8.GetBytes(root.ToJsonString(options));
    }

    private static ProcessingResult ProcessBytes(string dir, string fileName, byte[] bytes, Func<DateTime>? clock = null)
    {
        string input = WriteBytes(dir, fileName, bytes);
        return JsonPostProcessor.ProcessFile(input, clock);
    }

    private static void AssertSummary(ProcessingResult r, int scanned, int parents, int direct, int matched, int excluded, int targets, int modified, int conforming)
    {
        AssertEqual(scanned, r.Summary.ScannedModels, "scanned");
        AssertEqual(parents, r.Summary.QualifiedParents, "qualified parents");
        AssertEqual(direct, r.Summary.DirectChildren, "direct children");
        AssertEqual(matched, r.Summary.MatchedCandidates, "matched candidates");
        AssertEqual(excluded, r.Summary.ExcludedMiddle, "excluded");
        AssertEqual(targets, r.Summary.FinalTargets, "targets");
        AssertEqual(modified, r.Summary.Modified, "modified");
        AssertEqual(conforming, r.Summary.AlreadyConforming, "conforming");
        AssertEqual(targets, r.Targets.Count, "targets detail count");
        AssertEqual(excluded, r.Excluded.Count, "excluded detail count");
        AssertEqual(modified + conforming, targets, "modified+conforming");
    }

    private static ProcessingException ExpectProcessingException(Action action, string expectedStage, string? messageContains = null)
    {
        try
        {
            action();
            throw new Exception("Expected ProcessingException [" + expectedStage + "] but action succeeded");
        }
        catch (ProcessingException ex)
        {
            AssertEqual(expectedStage, ex.Stage, "failure stage");
            if (messageContains is not null) AssertContains(messageContains, ex.Message, "failure message");
            return ex;
        }
    }

    /// <summary>失败测试：旧目标有哨兵，输入有内容；失败后两者逐字节不变，且没有临时残留。</summary>
    private static ProcessingException AssertFailClosed(string dir, byte[] inputBytes, string expectedStage, string? messageContains = null)
    {
        string inputPath = Path.Combine(dir, "input.json");
        string outputPath = Path.Combine(dir, "后处理-input.json");
        File.WriteAllBytes(inputPath, inputBytes);
        byte[] sentinel = Encoding.UTF8.GetBytes("旧目标哨兵-SENTINEL-" + Guid.NewGuid().ToString("N"));
        File.WriteAllBytes(outputPath, sentinel);
        byte[] inputBefore = File.ReadAllBytes(inputPath);
        var ex = ExpectProcessingException(() => JsonPostProcessor.ProcessFile(inputPath), expectedStage, messageContains);
        AssertByteEqual(sentinel, File.ReadAllBytes(outputPath), "sentinel old target preserved");
        AssertByteEqual(inputBefore, File.ReadAllBytes(inputPath), "input preserved after failure");
        var names = Directory.GetFiles(dir).Select(f => Path.GetFileName(f)!).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        AssertByteEqual(Encoding.UTF8.GetBytes("input.json|后处理-input.json"), Encoding.UTF8.GetBytes(string.Join("|", names)), "no temp residue");
        return ex;
    }

    private static ProcessingException AssertFailNoOutput(string dir, byte[] inputBytes, string expectedStage, string? messageContains = null)
    {
        string inputPath = WriteBytes(dir, "input.json", inputBytes);
        byte[] inputBefore = File.ReadAllBytes(inputPath);
        var ex = ExpectProcessingException(() => JsonPostProcessor.ProcessFile(inputPath), expectedStage, messageContains);
        AssertTrue(!File.Exists(Path.Combine(dir, "后处理-input.json")), "no new output on failure");
        AssertByteEqual(inputBefore, File.ReadAllBytes(inputPath), "input preserved");
        AssertEqual(1, Directory.GetFiles(dir).Length, "only input remains, no temp");
        return ex;
    }

    private static byte[] ExpectedByPlan(byte[] original, JsonPostProcessor.PlannedResult plan)
    {
        var patches = plan.Targets.Where(t => t.Detail.Changed).OrderBy(t => t.ModelNameNode.Start).ToList();
        using var ms = new MemoryStream();
        int cursor = 0;
        foreach (var p in patches)
        {
            ms.Write(original, cursor, p.ModelNameNode.Start - cursor);
            byte[] repl = Encoding.UTF8.GetBytes("\"" + p.NewModelName + "\"");
            ms.Write(repl, 0, repl.Length);
            cursor = p.ModelNameNode.End;
        }
        ms.Write(original, cursor, original.Length - cursor);
        return ms.ToArray();
    }

    private static readonly string[] GoldenIds =
    {
        "7085FDC5-690E-44D3-A1FB-117F7A18125F",
        "517B05AA-EED4-4B07-9B87-CB7F4079B2B9",
        "625684DB-1167-4293-B525-63B2C4359282",
        "1EA48160-EEDF-4122-8820-6FD7969106C3",
        "E66307AE-76A9-4CEC-9DC2-27A728F0A12F",
        "768F04C7-9B3F-4C3D-9DAB-F69B948C9824"
    };
    private static readonly string[] GoldenOldNames = { "平板门", "J型拉手门板-另加工", "平板门", "J型拉手门板-另加工", "平板门", "J型拉手门板-另加工" };
    private static readonly string[] GoldenNewNames = { "平板门", "右开门板", "左开门板", "右开门板", "上开门板", "下开门板" };
    private static readonly int[] GoldenInts = { 4, 1, 0, 1, 2, 3 };
    private static readonly string[] GoldenRaw = { "4.0", "1.0", "0.0", "1.0", "2.0", "3.0" };
    private static readonly string[] GoldenParents = { "免漆平板门", "J型拉手门板", "免漆平板门", "J型拉手门板", "免漆平板门", "J型拉手门板" };
    private static readonly bool[] GoldenChanged = { false, true, true, true, true, true };

    private static void TestNormalizationAndMapping()
    {
        foreach (var (text, expected) in new (string, int)[] { ("0", 0), ("4", 4), ("4.0", 4), ("1.0", 1), (" 2 ", 2), ("+3", 3), ("4.000", 4), ("2e0", 2), ("-0.0", 0) })
        {
            AssertTrue(JsonPostProcessor.TryNormalizeKmfValue(text, out int actual), "should be valid: [" + text + "]");
            AssertEqual(expected, actual, "normalized " + text);
        }
        foreach (string text in new[] { "", " ", "5", "-1", "4.5", "abc", "NaN", "Infinity", "-Infinity", "1,0", "0x1", "1e100", "4.0.0" })
            AssertTrue(!JsonPostProcessor.TryNormalizeKmfValue(text, out _), "should be invalid: [" + text + "]");
        AssertTrue(!JsonPostProcessor.TryNormalizeKmfValue(null, out _), "null invalid");
        string[] names = { "左开门板", "右开门板", "上开门板", "下开门板", "平板门" };
        for (int i = 0; i < names.Length; i++) AssertEqual(names[i], JsonPostProcessor.MapModelName(i), "mapping " + i);
    }

    private static void TestGoldenNewSample()
    {
        string dir = NewCase("golden_new_空格 #中文");
        string fileName = Path.GetFileName(_samplePath);
        string input = WriteBytes(dir, fileName, _sampleBytes);
        DateTime mtimeBefore = File.GetLastWriteTimeUtc(input);
        DateTime fixedNow = new(2026, 12, 16, 13, 30, 45, DateTimeKind.Local);
        ProcessingResult r = JsonPostProcessor.ProcessFile(input, () => fixedNow);
        AssertSummary(r, 366, 10, 16, 12, 6, 6, 5, 1);
        AssertEqual(false, r.OverwroteExisting, "first overwrite flag");
        AssertEqual(Path.Combine(dir, "后处理-" + fileName), r.OutputPath, "output formula");
        AssertEqual(fixedNow, r.CompletedAt, "completed time from clock");
        AssertEqual("2026-12-16 13:30:45", r.CompletedAtText, "completed display text");
        AssertEqual(Sha256(_sampleBytes), r.InputSha256, "input hash report");
        AssertByteEqual(_sampleBytes, File.ReadAllBytes(input), "input bytes unchanged");
        AssertEqual(mtimeBefore, File.GetLastWriteTimeUtc(input), "input last-write time unchanged");
        byte[] outBytes = File.ReadAllBytes(r.OutputPath);
        AssertEqual(r.OutputSha256, Sha256(outBytes), "output hash report");
        AssertTrue(!string.Equals(r.InputSha256, r.OutputSha256, StringComparison.Ordinal), "new sample should change bytes");
        AssertEqual(6, r.Targets.Count, "golden targets");
        AssertEqual(6, r.Excluded.Count, "golden excluded");
        for (int i = 0; i < 6; i++)
        {
            var t = r.Targets[i];
            AssertEqual(i + 1, t.Sequence, "seq");
            AssertEqual(GoldenIds[i], t.ChildId, "child id");
            AssertEqual(GoldenOldNames[i], t.ChildName, "child old name");
            AssertEqual(GoldenOldNames[i], t.OriginalModelName, "original name");
            AssertEqual(GoldenNewNames[i], t.NewModelName, "new name");
            AssertEqual(GoldenParents[i], t.ParentName, "parent name");
            AssertEqual(GoldenInts[i], t.KmfIntegerValue, "int value");
            AssertEqual(GoldenRaw[i], t.KmfRawValue, "raw value");
            AssertEqual("parameters[9].name", t.KmfSource, "KMFX v1.1 active source");
            AssertEqual(GoldenChanged[i], t.Changed, "changed flag");
            AssertEqual(GoldenChanged[i] ? "已修改" : "名称已符合", t.Status, "status");
        }
        AssertTrue(r.Excluded.All(e => e.ChildName.Contains("中间件", StringComparison.Ordinal)), "all excluded contain 中间件");
        AssertEqual(6, r.Excluded.Select(e => e.Sequence).Distinct().Count(), "excluded unique");
        var plan = JsonPostProcessor.BuildPlan(_sampleBytes);
        AssertEqual(6, plan.Targets.Count, "plan target count");
        AssertEqual(5, plan.Targets.Count(t => t.Detail.Changed), "plan changed count");
        int changed = 0;
        foreach (var p in plan.Targets.Where(t => t.Detail.Changed))
        {
            changed++;
            AssertByteEqual(Encoding.UTF8.GetBytes("\"" + p.Detail.OriginalModelName + "\""), _sampleBytes.AsSpan(p.ModelNameNode.Start, p.ModelNameNode.End - p.ModelNameNode.Start).ToArray(), "old value raw span");
        }
        AssertEqual(5, changed, "changed spans");
        AssertByteEqual(ExpectedByPlan(_sampleBytes, plan), outBytes, "byte-exact expected patch");
        int original1190 = CountOccurrences(_sampleBytes, Encoding.UTF8.GetBytes("1190.0"));
        int output1190 = CountOccurrences(outBytes, Encoding.UTF8.GetBytes("1190.0"));
        AssertEqual(original1190, output1190, "1190.0 literal occurrences preserved");
        using JsonDocument parsedOut = JsonDocument.Parse(outBytes);
        AssertEqual(JsonValueKind.Object, parsedOut.RootElement.ValueKind, "output valid JSON object");
        string report = ReportTextFormatter.ToText(r);
        foreach (string expected in new[] { "处理报告 — 成功", r.InputPath, r.OutputPath, r.CompletedAtText, "覆盖已有目标：否", "处理成功", "主树扫描模型数：366", "合格父模型数：10", "合格父模型的直接子模型数：16", "命中 KMFX 的直接子模型数：12", "因 modelName 含“中间件”被排除数：6", "最终目标模型数：6", "实际修改 modelName 数：5", "名称已符合、无需修改数：1", "【排除项】" })
            AssertContains(expected, report, "report text");
        foreach (var t in r.Targets)
        {
            AssertContains(t.ChildId, report, "report child id");
            AssertContains(t.ParentId, report, "report parent id");
            AssertContains(t.NewModelName, report, "report new name");
        }
        // 不遗漏任何文件或留下临时文件。
        var names = Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        AssertEqual(2, names.Length, "golden dir file count");
        AssertTrue(names[0] == fileName && names[1] == "后处理-" + fileName, "golden dir expected two files");
    }

    private static int CountOccurrences(byte[] haystack, byte[] needle)
    {
        int count = 0;
        for (int i = 0; i <= haystack.Length - needle.Length; i++)
        {
            bool ok = true;
            for (int j = 0; j < needle.Length; j++) if (haystack[i + j] != needle[j]) { ok = false; break; }
            if (ok) count++;
        }
        return count;
    }

    private static byte[] RunGoldenInTemp(string label, out string input, out string output)
    {
        string dir = NewCase(label);
        string fileName = Path.GetFileName(_samplePath);
        input = WriteBytes(dir, fileName, _sampleBytes);
        output = Path.Combine(dir, "后处理-" + fileName);
        return JsonPostProcessor.ProcessFile(input, () => new DateTime(2026, 12, 16, 13, 30, 45, DateTimeKind.Local)).OutputSha256.Length == 64
            ? File.ReadAllBytes(output) : throw new Exception("unreachable");
    }

    private static void TestGoldenOverwriteAndDeterminism()
    {
        string dir = NewCase("golden_overwrite");
        string fileName = Path.GetFileName(_samplePath);
        string input = WriteBytes(dir, fileName, _sampleBytes);
        string output = Path.Combine(dir, "后处理-" + fileName);
        byte[] sentinel = Encoding.UTF8.GetBytes("这个旧目标必须被成功结果覆盖");
        File.WriteAllBytes(output, sentinel);
        var r1 = JsonPostProcessor.ProcessFile(input, () => new DateTime(2026, 12, 16, 13, 31, 0, DateTimeKind.Local));
        AssertSummary(r1, 366, 10, 16, 12, 6, 6, 5, 1);
        AssertEqual(true, r1.OverwroteExisting, "overwrote existing");
        byte[] out1 = File.ReadAllBytes(output);
        AssertEqual(r1.OutputSha256, Sha256(out1), "overwrite output hash");
        AssertTrue(out1.Length != sentinel.Length, "sentinel replaced by real result");

        File.WriteAllBytes(output, sentinel);
        var r2 = JsonPostProcessor.ProcessFile(input, () => new DateTime(2026, 12, 16, 13, 32, 0, DateTimeKind.Local));
        byte[] out2 = File.ReadAllBytes(output);
        AssertEqual(true, r2.OverwroteExisting, "overwrote existing second");
        AssertByteEqual(out1, out2, "deterministic overwrite bytes");
        AssertEqual(r1.OutputSha256, r2.OutputSha256, "deterministic hash");
        AssertEqual(r1.InputSha256, r2.InputSha256, "original input unchanged");
        AssertEqual(2, Directory.GetFiles(dir).Length, "no temp residue after overwrite");
    }

    private static void TestGoldenIdempotenceAndDoublePrefix()
    {
        string dir = NewCase("golden_idempotence");
        string fileName = Path.GetFileName(_samplePath);
        string input = WriteBytes(dir, fileName, _sampleBytes);
        var first = JsonPostProcessor.ProcessFile(input, () => new DateTime(2026, 12, 16, 13, 33, 0, DateTimeKind.Local));
        string firstOutPath = first.OutputPath;
        byte[] firstBytes = File.ReadAllBytes(firstOutPath);
        string doubledName = "后处理-" + Path.GetFileName(firstOutPath);
        var second = JsonPostProcessor.ProcessFile(firstOutPath, () => new DateTime(2026, 12, 16, 13, 34, 0, DateTimeKind.Local));
        AssertSummary(second, 366, 10, 16, 12, 6, 6, 0, 6);
        AssertEqual(true, Path.GetFileName(second.InputPath).StartsWith("后处理-", StringComparison.Ordinal), "input already prefixed");
        AssertEqual(Path.Combine(dir, doubledName), second.OutputPath, "double prefix formula");
        AssertEqual(false, second.OverwroteExisting, "second output new");
        byte[] secondBytes = File.ReadAllBytes(second.OutputPath);
        AssertByteEqual(firstBytes, secondBytes, "all conform input yields identical bytes");
        AssertEqual(second.InputSha256, second.OutputSha256, "idempotent hashes");
        AssertEqual(3, Directory.GetFiles(dir).Length, "three files: original, first output, double-prefixed output");
        var third = JsonPostProcessor.ProcessFile(firstOutPath, () => new DateTime(2026, 12, 16, 13, 35, 0, DateTimeKind.Local));
        AssertEqual(true, third.OverwroteExisting, "third run overwrites doubled target");
        AssertByteEqual(firstBytes, File.ReadAllBytes(third.OutputPath), "overwrite idempotent bytes");
    }

    private static void TestOldLayoutReference()
    {
        if (!File.Exists(_oldReferencePath)) throw new Exception("old reference file not found: " + _oldReferencePath);
        byte[] oldBytes = File.ReadAllBytes(_oldReferencePath);
        AssertEqual(5687946, oldBytes.Length, "old reference known size");
        string dir = NewCase("old_layout_reference");
        string input = WriteBytes(dir, "old-layout.json", oldBytes);
        var result = JsonPostProcessor.ProcessFile(input, () => new DateTime(2026, 12, 16, 13, 36, 0, DateTimeKind.Local));
        AssertSummary(result, 366, 10, 16, 12, 6, 6, 0, 6);
        AssertTrue(result.Targets.All(t => t.KmfSource.StartsWith("ignoreParameters[", StringComparison.Ordinal)), "old location is ignoreParameters");
        AssertTrue(result.Targets.All(t => t.KmfIntegerValue == GoldenInts[t.Sequence - 1]), "old values same");
        AssertTrue(result.Targets.All(t => t.NewModelName == GoldenNewNames[t.Sequence - 1]), "old mapping same");
        AssertEqual(Sha256(oldBytes), result.OutputSha256, "old all-conforming output same");
        AssertByteEqual(oldBytes, File.ReadAllBytes(result.OutputPath), "old bytes unchanged");
    }

    private static void TestDualLocation()
    {
        string dir = NewCase("dual_location");
        var active = Child("c-active", "旧名称甲", parameters: Arr(new JsonObject { ["name"] = "openDirection", ["value"] = "4.0" }, KmfEntry("1.0")));
        var old = Child("c-old", "旧名称乙", ignoreParameters: Arr(KmfEntry("0.0")));
        byte[] input = RootBytes(Parent("p", Arr(active, old)));
        var r = ProcessBytes(dir, "input.json", input, () => new DateTime(2026, 12, 16, 14, 0, 0, DateTimeKind.Local));
        AssertSummary(r, 3, 1, 2, 2, 0, 2, 2, 0);
        AssertEqual("parameters[1].name", r.Targets[0].KmfSource, "new active source");
        AssertEqual("ignoreParameters[0].name", r.Targets[1].KmfSource, "old ignore source");
        AssertEqual("右开门板", r.Targets[0].NewModelName, "active value1->right");
        AssertEqual("左开门板", r.Targets[1].NewModelName, "old ignore value0->left");
        AssertEqual("旧名称甲", r.Targets[0].OriginalModelName, "orig active");
        AssertEqual("旧名称乙", r.Targets[1].OriginalModelName, "orig old");
    }

    private static void TestChildNegativeCases()
    {
        string dir = NewCase("child_negative");
        var c1 = Child("c1", "x1", parameters: Arr(new JsonObject { ["name"] = "openDirection", ["value"] = "1" }));
        var c2 = Child("c2", "x2", parameters: Arr(new JsonObject { ["name"] = "openDirection", ["simpleName"] = "KMFX", ["value"] = "1" }));
        var c3 = Child("c3", "x3", ignoreParameters: Arr(new JsonObject { ["name"] = "KMFQ", ["simpleName"] = "KMFX", ["value"] = "1" }));
        var c4 = Child("c4", "x4", parameters: Arr());
        var c5 = Child("c5", "x5");
        c5["constParameters"] = Arr(KmfEntry("1"));
        byte[] input = RootBytes(Parent("p", Arr(c1, c2, c3, c4, c5)));
        var r = ProcessBytes(dir, "input.json", input);
        AssertSummary(r, 6, 1, 5, 0, 0, 0, 0, 0);
        AssertTrue(r.Targets.Count == 0, "no targets");
        AssertByteEqual(input, File.ReadAllBytes(r.OutputPath), "no-match output identical");
    }

    private static JsonObject OpenDirectionAlias(string value)
    {
        return new JsonObject
        {
            ["name"] = "openDirection",
            ["displayName"] = "开门方向",
            ["simpleName"] = null,
            ["value"] = value
        };
    }

    private static void TestOpenDirectionFallback()
    {
        string dir = NewCase("open_direction_fallback");
        var left = Child("c1", "旧名称左", parameters: Arr(OpenDirectionAlias("0")));
        var right = Child("c2", "旧名称右", parameters: Arr(OpenDirectionAlias("1.0")));
        var wrongDisplay = Child("c3", "不可命中显示名", parameters: Arr(new JsonObject { ["name"] = "openDirection", ["displayName"] = "其他名称", ["value"] = "2" }));
        // 同时存在 KMFX 时，仍以 KMFX 为主来源；不能把 openDirection 混入造成冲突。
        var primaryWins = Child("c4", "需要下开", parameters: Arr(OpenDirectionAlias("0"), KmfEntry("3")));
        var middle = Child("c5", "中间件(门板五金组合)", parameters: Arr(OpenDirectionAlias("4")));
        // ignoreParameters 中的同名字段不属于回退入口，只有 active parameters[] 才可回退。
        var ignoredAlias = Child("c6", "不可命中忽略区", ignoreParameters: Arr(OpenDirectionAlias("2")));
        byte[] input = RootBytes(Parent("p", Arr(left, right, wrongDisplay, primaryWins, middle, ignoredAlias)));
        var r = ProcessBytes(dir, "input.json", input);
        AssertSummary(r, 7, 1, 6, 4, 1, 3, 3, 0);
        AssertEqual(3, r.Targets.Count, "fallback targets");
        AssertEqual("c1", r.Targets[0].ChildId, "fallback left id");
        AssertEqual("左开门板", r.Targets[0].NewModelName, "fallback left mapping");
        AssertEqual("parameters[0].openDirection", r.Targets[0].KmfSource, "fallback left source");
        AssertEqual("0", r.Targets[0].KmfRawValue, "fallback left raw");
        AssertEqual("c2", r.Targets[1].ChildId, "fallback right id");
        AssertEqual("右开门板", r.Targets[1].NewModelName, "fallback right mapping");
        AssertEqual(1, r.Targets[1].KmfIntegerValue, "fallback normalized 1.0");
        AssertEqual("parameters[0].openDirection", r.Targets[1].KmfSource, "fallback right source");
        AssertEqual("c4", r.Targets[2].ChildId, "primary KMFX still target id");
        AssertEqual("下开门板", r.Targets[2].NewModelName, "primary KMFX wins over openDirection");
        AssertEqual("parameters[1].name", r.Targets[2].KmfSource, "primary KMFX source unchanged");
        AssertEqual("c5", r.Excluded[0].ChildId, "middle excluded after fallback hit");
        byte[] outBytes = File.ReadAllBytes(r.OutputPath);
        string outText = Encoding.UTF8.GetString(outBytes);
        AssertContains("左开门板", outText, "fallback output left");
        AssertContains("右开门板", outText, "fallback output right");
        AssertContains("下开门板", outText, "fallback output primary");
        AssertTrue(!outText.Contains("旧名称左", StringComparison.Ordinal), "fallback old left replaced");
        AssertTrue(outText.Contains("不可命中显示名", StringComparison.Ordinal), "wrong displayName untouched");
        AssertTrue(outText.Contains("不可命中忽略区", StringComparison.Ordinal), "ignoreParameters alias untouched");

        string badDir = NewCase("open_direction_fallback_invalid");
        var bad = Child("c-bad", "旧名称", parameters: Arr(OpenDirectionAlias("5")));
        AssertFailClosed(badDir, RootBytes(Parent("p", Arr(bad))), "校验目标 KMFX", "无效");
    }

    private static void TestIgnoredFlag()
    {
        string dir = NewCase("ignored_flag");
        var activeTrue = KmfEntry("0"); activeTrue["ignored"] = true;
        var ignoreFalse = KmfEntry("1"); ignoreFalse["ignored"] = false;
        var ignoreMissing = KmfEntry("2.0");
        var badTypeFlag = KmfEntry("3"); badTypeFlag["ignored"] = "not-a-bool"; // 业务完全不读取
        var c1 = Child("c1", "旧甲", parameters: Arr(activeTrue));
        var c2 = Child("c2", "旧乙", ignoreParameters: Arr(ignoreFalse));
        var c3 = Child("c3", "旧丙", ignoreParameters: Arr(ignoreMissing));
        var c4 = Child("c4", "旧丁", parameters: Arr(badTypeFlag));
        byte[] input = RootBytes(Parent("p", Arr(c1, c2, c3, c4)));
        var r = ProcessBytes(dir, "input.json", input);
        AssertSummary(r, 5, 1, 4, 4, 0, 4, 4, 0);
        AssertEqual("左开门板", r.Targets[0].NewModelName, "ignored true active");
        AssertEqual("右开门板", r.Targets[1].NewModelName, "ignored false ignore");
        AssertEqual("上开门板", r.Targets[2].NewModelName, "ignored missing");
        AssertEqual("下开门板", r.Targets[3].NewModelName, "ignored weird value ignored");
    }

    private static void TestNestedParent()
    {
        string dir = NewCase("nested_parent");
        var child = Child("c", "旧名称", parameters: Arr(KmfEntry("1")));
        var parent = Parent("p", Arr(child));
        var wrapper = new JsonObject { ["id"] = "wrapper", ["modelName"] = "非合格外壳", ["subModels"] = Arr(parent) };
        byte[] input = RootBytes(wrapper);
        var r = ProcessBytes(dir, "input.json", input);
        AssertSummary(r, 3, 1, 1, 1, 0, 1, 1, 0);
        AssertEqual("c", r.Targets[0].ChildId, "nested target child");
        AssertEqual("paramModel[0].subModels[0]", r.Targets[0].ParentPath, "nested parent path");
        AssertEqual("paramModel[0].subModels[0].subModels[0]", r.Targets[0].ChildPath, "nested child path");
    }

    private static void TestParentFilters()
    {
        string dir = NewCase("parent_filters");
        JsonObject MakeRoot(string id, int? cat, JsonArray p)
        {
            var child = Child("c-" + id, "旧名");
            return Parent(id, Arr(child), name: "根" + id, prodCatId: cat, parameters: p);
        }
        var r1 = MakeRoot("r1", 499, Arr(ParentParam()));
        var r2 = MakeRoot("r2", null, Arr(ParentParam()));
        var r3 = MakeRoot("r3", 498, Arr(new JsonObject { ["name"] = "KMFX", ["value"] = "1" }));
        var r4 = MakeRoot("r4", 498, Arr(new JsonObject { ["name"] = "openDirection", ["simpleName"] = "KMFQX", ["value"] = "1" }));
        var parentParamIgnored = ParentParam(); parentParamIgnored["ignored"] = true;
        var r5 = MakeRoot("r5", 498, Arr(parentParamIgnored));
        var r5Child = (JsonObject)r5["subModels"]![0]!;
        r5Child["ignoreParameters"] = Arr(KmfEntry("4.0"));
        byte[] input = RootBytes(r1, r2, r3, r4, r5);
        var r = ProcessBytes(dir, "input.json", input);
        AssertSummary(r, 10, 1, 1, 1, 0, 1, 1, 0);
        AssertEqual("c-r5", r.Targets[0].ChildId, "only r5 child target");
        AssertEqual("r5", r.Targets[0].ParentId, "only r5 parent");
        AssertEqual("平板门", r.Targets[0].NewModelName, "value4");
    }

    private static void TestNoGrandchildren()
    {
        string dir = NewCase("no_grandchildren");
        var grandchild = Child("gc", "孙", parameters: Arr(KmfEntry("1")));
        var direct = Child("direct", "直接子不命中", parameters: Arr(new JsonObject { ["name"] = "openDirection", ["value"] = "1" }), subModels: Arr(grandchild));
        byte[] input = RootBytes(Parent("p", Arr(direct)));
        var r = ProcessBytes(dir, "input.json", input);
        AssertSummary(r, 3, 1, 1, 0, 0, 0, 0, 0);
        AssertByteEqual(input, File.ReadAllBytes(r.OutputPath), "grandchild not touched");
    }

    private static void TestExcludedInvalidNotFail()
    {
        string dir = NewCase("excluded_invalid");
        var e1 = Child("e1", "中间件(门板五金组合)", ignoreParameters: Arr(KmfEntry("not-a-number")));
        var e2 = Child("e2", "中间件", parameters: Arr(KmfEntry("99")));
        var e3 = Child("e3", "中间件-另加工", parameters: Arr(KmfEntry("0")));
        var good = Child("good", "平板门", parameters: Arr(KmfEntry("4.0")));
        byte[] input = RootBytes(Parent("p", Arr(e1, e2, e3, good)));
        var r = ProcessBytes(dir, "input.json", input);
        AssertSummary(r, 5, 1, 4, 4, 3, 1, 0, 1);
        AssertEqual("good", r.Targets[0].ChildId, "only good target");
        AssertEqual("名称已符合", r.Targets[0].Status, "good already conforms");
        AssertTrue(r.Excluded.All(e => e.ChildName.Contains("中间件", StringComparison.Ordinal)), "excluded are middle");
        AssertByteEqual(input, File.ReadAllBytes(r.OutputPath), "excluded invalid values don't affect bytes");
    }

    private static void TestInvalidKmfValues()
    {
        string[] invalid = { "5", "-1", "4.5", "abc", "", "   ", "NaN", "Infinity", "-Infinity", "1e100", "1,0" };
        int idx = 0;
        foreach (string value in invalid)
        {
            idx++;
            string dir = NewCase("invalid_" + idx);
            var c = Child("bad", "旧名称", parameters: Arr(KmfEntry(value)));
            byte[] input = RootBytes(Parent("p", Arr(c)));
            var ex = AssertFailClosed(dir, input, "校验目标 KMFX");
            AssertTrue(ex.ObjectPath != null && ex.ObjectPath.Contains("subModels[0]", StringComparison.Ordinal), "invalid object path");
            AssertEqual("bad", ex.ObjectId, "invalid object id");
        }
        // JSON 数字不是字符串 value：按数据异常失败，不静默转换。
        string dirNum = NewCase("invalid_number_json");
        var entry = KmfEntry("4");
        entry["value"] = 4; // JsonValue 数字
        var badNum = Child("badnum", "旧名称", parameters: Arr(entry));
        AssertFailClosed(dirNum, RootBytes(Parent("p", Arr(badNum))), "校验目标 KMFX", "字符串");
    }

    private static void TestDuplicates()
    {
        string dir1 = NewCase("duplicate_conflict");
        var conflict = Child("c", "旧名称", parameters: Arr(KmfEntry("1.0")), ignoreParameters: Arr(KmfEntry("2.0")));
        var ex = AssertFailClosed(dir1, RootBytes(Parent("p", Arr(conflict))), "校验目标 KMFX", "冲突");
        AssertEqual("c", ex.ObjectId, "conflict id");

        string dir2 = NewCase("duplicate_same");
        var same = Child("c", "旧名称", parameters: Arr(KmfEntry("1")), ignoreParameters: Arr(KmfEntry("1.0")));
        byte[] input = RootBytes(Parent("p", Arr(same)));
        var r = ProcessBytes(dir2, "input.json", input);
        AssertSummary(r, 2, 1, 1, 1, 0, 1, 1, 0);
        AssertEqual(1, r.Targets[0].KmfIntegerValue, "same dup normalized");
        AssertEqual("1", r.Targets[0].KmfRawValue, "same dup first raw");
        AssertEqual("parameters[0].name, ignoreParameters[0].name", r.Targets[0].KmfSource, "same dup sources");
        AssertEqual("右开门板", r.Targets[0].NewModelName, "same dup mapping");
        AssertContains("右开门板", Encoding.UTF8.GetString(File.ReadAllBytes(r.OutputPath)), "same dup output new name");
        AssertTrue(!Encoding.UTF8.GetString(File.ReadAllBytes(r.OutputPath)).Contains("旧名称", StringComparison.Ordinal), "old name replaced");

        string dir3 = NewCase("duplicate_valid_then_invalid");
        var mix = Child("c", "旧名称", parameters: Arr(KmfEntry("1")), ignoreParameters: Arr(KmfEntry("abc")));
        AssertFailClosed(dir3, RootBytes(Parent("p", Arr(mix))), "校验目标 KMFX");
    }

    private static void TestStructuralAndParseFailures()
    {
        int n = 0;
        void Bad(string label, byte[] bytes, string stage)
        {
            n++;
            AssertFailNoOutput(NewCase("bad_" + n), bytes, stage);
        }
        Bad("truncated json", Encoding.UTF8.GetBytes("{"), "解析输入 JSON");
        Bad("empty file", Array.Empty<byte>(), "解析输入 JSON");
        Bad("invalid utf8 in string", new byte[] { 0x7B, 0x22, 0x78, 0x22, 0x3A, 0x22, 0xFF, 0x22, 0x7D }, "解析输入 JSON");
        Bad("trailing garbage", Encoding.UTF8.GetBytes("{\"paramModel\":[]} xxx"), "解析输入 JSON");
        Bad("root array", Encoding.UTF8.GetBytes("[1,2]"), "校验数据结构");
        Bad("missing paramModel", Encoding.UTF8.GetBytes("{}"), "校验数据结构");
        Bad("paramModel null", Encoding.UTF8.GetBytes("{\"paramModel\":null}"), "校验数据结构");
        Bad("paramModel element number", Encoding.UTF8.GetBytes("{\"paramModel\":[1]}"), "校验数据结构");

        var missingName = new JsonObject { ["id"] = "x" };
        Bad("model missing modelName", JsonBytes(new JsonObject { ["paramModel"] = Arr(missingName) }), "校验数据结构");
        var numericName = new JsonObject { ["id"] = "x", ["modelName"] = 5 };
        Bad("modelName not string", JsonBytes(new JsonObject { ["paramModel"] = Arr(numericName) }), "校验数据结构");
        var missingId = new JsonObject { ["modelName"] = "旧名" };
        Bad("model missing id", JsonBytes(new JsonObject { ["paramModel"] = Arr(missingId) }), "校验数据结构");
        var badSubs = new JsonObject { ["id"] = "x", ["modelName"] = "旧名", ["subModels"] = "oops" };
        Bad("subModels not array", JsonBytes(new JsonObject { ["paramModel"] = Arr(badSubs) }), "校验数据结构");
        var badParams = new JsonObject { ["id"] = "p", ["modelName"] = "父", ["prodCatId"] = 498, ["parameters"] = "oops", ["subModels"] = Arr() };
        Bad("parameters not array for qualified parent", JsonBytes(new JsonObject { ["paramModel"] = Arr(badParams) }), "校验数据结构");
        var nonObjectChild = new JsonObject { ["id"] = "p", ["modelName"] = "父", ["subModels"] = Arr(JsonValue.Create("not-an-object")) };
        Bad("subModels contains nonobject", JsonBytes(new JsonObject { ["paramModel"] = Arr(nonObjectChild) }), "校验数据结构");
    }

    private static void TestFileFailures()
    {
        string dirMissing = NewCase("missing_input");
        string missing = Path.Combine(dirMissing, "不存在.json");
        ExpectProcessingException(() => JsonPostProcessor.ProcessFile(missing), "读取输入文件");

        string dir = NewCase("locked_target");
        var c = Child("c", "旧名称", parameters: Arr(KmfEntry("1")));
        byte[] input = RootBytes(Parent("p", Arr(c)));
        string inputPath = WriteBytes(dir, "input.json", input);
        string output = Path.Combine(dir, "后处理-input.json");
        byte[] sentinel = Encoding.UTF8.GetBytes("锁定的旧目标必须保持原样");
        File.WriteAllBytes(output, sentinel);
        ProcessingException? caught = null;
        using (var fs = new FileStream(output, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            try { JsonPostProcessor.ProcessFile(inputPath); }
            catch (ProcessingException ex) { caught = ex; }
        }
        AssertTrue(caught != null, "locked target must throw ProcessingException");
        AssertEqual("提交输出文件", caught!.Stage, "locked failure stage");
        AssertByteEqual(sentinel, File.ReadAllBytes(output), "locked old target preserved");
        AssertByteEqual(input, File.ReadAllBytes(inputPath), "input preserved after commit failure");
        AssertEqual(2, Directory.GetFiles(dir).Length, "temp cleaned after commit failure");

        // 输出路径已存在为目录时也不能破坏旧目录。
        string dirDir = NewCase("target_is_directory");
        string inputPath2 = WriteBytes(dirDir, "input.json", input);
        string output2 = Path.Combine(dirDir, "后处理-input.json");
        Directory.CreateDirectory(output2);
        bool threw = false;
        try { JsonPostProcessor.ProcessFile(inputPath2); } catch (ProcessingException ex) { threw = true; AssertEqual("提交输出文件", ex.Stage, "dir target stage"); }
        AssertTrue(threw, "target-is-directory should fail");
        AssertTrue(Directory.Exists(output2), "old directory preserved");
        AssertEqual(1, Directory.GetFiles(dirDir).Length, "only input file plus directory; no temp residue");
    }

    private static void TestZeroMatchesAndPrefix()
    {
        string dir = NewCase("zero_matches");
        var c = Child("c", "x", parameters: Arr(new JsonObject { ["name"] = "openDirection", ["value"] = "1" }));
        byte[] input = RootBytes(Parent("p", Arr(c)));
        string fileName = "后处理-零命中 空格#样本.json";
        string inputPath = WriteBytes(dir, fileName, input);
        DateTime mtimeBefore = File.GetLastWriteTimeUtc(inputPath);
        var r = JsonPostProcessor.ProcessFile(inputPath, () => new DateTime(2026, 12, 16, 14, 10, 0, DateTimeKind.Local));
        AssertSummary(r, 2, 1, 1, 0, 0, 0, 0, 0);
        AssertEqual(Path.Combine(dir, "后处理-" + fileName), r.OutputPath, "prefixed filename gets another prefix");
        AssertEqual(false, r.OverwroteExisting, "zero target new overwrite flag false");
        AssertByteEqual(input, File.ReadAllBytes(r.OutputPath), "zero-match bytes identical");
        AssertEqual(Sha256(input), r.OutputSha256, "zero-match output hash same");
        AssertEqual(mtimeBefore, File.GetLastWriteTimeUtc(inputPath), "input mtime untouched");
        var again = JsonPostProcessor.ProcessFile(inputPath);
        AssertEqual(true, again.OverwroteExisting, "second zero-target run overwrote");
        AssertByteEqual(input, File.ReadAllBytes(again.OutputPath), "overwrite zero match same bytes");
    }

    private static void TestAlreadyConforming()
    {
        string dir = NewCase("already_conforming");
        var c = Child("c", "右开门板", ignoreParameters: Arr(KmfEntry("1.0")));
        byte[] input = RootBytes(Parent("p", Arr(c)));
        var r = ProcessBytes(dir, "input.json", input);
        AssertSummary(r, 2, 1, 1, 1, 0, 1, 0, 1);
        AssertEqual(false, r.Targets[0].Changed, "no change flag");
        AssertEqual("名称已符合", r.Targets[0].Status, "already status text");
        AssertByteEqual(input, File.ReadAllBytes(r.OutputPath), "already conforming bytes identical");
        AssertEqual(r.InputSha256, r.OutputSha256, "already conforming hash same");
    }

    private static void TestRawBytesFidelity()
    {
        string json = "{\n  \"保留\": \"\\u4e2d\\u6587原样\", \"num\": 1190.0, \"paramModel\": [\n" +
                      "    {\"id\":\"p\",\"modelName\":\"父\",\"prodCatId\":498,\"parameters\":[{\"name\":\"openDirection\",\"simpleName\":\"KMFX\",\"value\":\"1\"}], \"subModels\":[\n" +
                      "      {\"id\":\"c\",\"modelName\":\"\\u65e7\\u540d\",\"parameters\":[{\"name\":\"KMFX\",\"value\":\"1.0\"}], \"extra\": {\"n\":1190.0}}\n" +
                      "    ]}\n  ], \"tail\": [true, null, 1e3, -0.0]\n}";
        byte[] payload = Encoding.UTF8.GetBytes(json);
        byte[] input = new byte[payload.Length + 3];
        input[0] = 0xEF; input[1] = 0xBB; input[2] = 0xBF;
        payload.CopyTo(input, 3);
        var plan = JsonPostProcessor.BuildPlan(input);
        AssertEqual(1, plan.Targets.Count, "raw fixture target count");
        var pt = plan.Targets[0];
        AssertEqual("旧名", pt.Detail.OriginalModelName, "escaped modelName decoded");
        string rawSpan = Encoding.UTF8.GetString(input, pt.ModelNameNode.Start, pt.ModelNameNode.End - pt.ModelNameNode.Start);
        AssertEqual("\"\\u65e7\\u540d\"", rawSpan, "modelName original escape spelling");
        var expected = new byte[input.Length - (pt.ModelNameNode.End - pt.ModelNameNode.Start) + Encoding.UTF8.GetByteCount("\"右开门板\"")];
        Buffer.BlockCopy(input, 0, expected, 0, pt.ModelNameNode.Start);
        byte[] repl = Encoding.UTF8.GetBytes("\"右开门板\"");
        Buffer.BlockCopy(repl, 0, expected, pt.ModelNameNode.Start, repl.Length);
        int tail = input.Length - pt.ModelNameNode.End;
        Buffer.BlockCopy(input, pt.ModelNameNode.End, expected, pt.ModelNameNode.Start + repl.Length, tail);
        string dir = NewCase("raw_bytes_fidelity");
        var r = ProcessBytes(dir, "input.json", input);
        byte[] actual = File.ReadAllBytes(r.OutputPath);
        AssertByteEqual(expected, actual, "byte-fidelity BOM/escapes/whitespace only target value changed");
        AssertEqual(0xEF, actual[0], "BOM byte preserved"); AssertEqual(0xBB, actual[1], "BOM byte2 preserved"); AssertEqual(0xBF, actual[2], "BOM byte3 preserved");
        string s = Encoding.UTF8.GetString(actual);
        AssertContains("\"num\": 1190.0", s, "numeric literal spacing/scale preserved");
        AssertContains("1e3, -0.0", s, "other numeric literals preserved");
        AssertContains("\\u4e2d\\u6587原样", s, "unrelated unicode escape preserved");
        AssertEqual(1, plan.Modified, "one modified");
        AssertEqual("右开门板", r.Targets[0].NewModelName, "mapped Chinese name");
    }

    private static void TestReportFormatter()
    {
        string dir = NewCase("report_formatter");
        var c = Child("c", "旧名称", parameters: Arr(KmfEntry("1.0")));
        byte[] input = RootBytes(Parent("p", Arr(c)));
        var r = ProcessBytes(dir, "input.json", input, () => new DateTime(2026, 12, 16, 14, 20, 30, DateTimeKind.Local));
        string text = ReportTextFormatter.ToText(r);
        foreach (string needle in new[] { "处理报告 — 成功", r.InputPath, r.OutputPath, r.CompletedAtText, "覆盖已有目标：否", "结果状态：处理成功", "输入 SHA-256：" + r.InputSha256, "输出 SHA-256：" + r.OutputSha256, "主树扫描模型数：2", "合格父模型数：1", "合格父模型的直接子模型数：1", "命中 KMFX 的直接子模型数：1", "因 modelName 含“中间件”被排除数：0", "最终目标模型数：1", "实际修改 modelName 数：1", "名称已符合、无需修改数：0", "旧名称 → 新 modelName：右开门板", "（无）" })
            AssertContains(needle, text, "formatter includes");

        var screening = JsonPostProcessor.ScreenFile(r.InputPath, () => new DateTime(2026, 12, 16, 14, 20, 30, DateTimeKind.Local));
        string previewText = ReportTextFormatter.ToScreeningText(screening);
        foreach (string needle in new[] { "筛选报告 — 待确认修改", "仅完成只读筛选，尚未修改、尚未写入任何文件", "下一步：点击“确认修改”只在内存中生成并复核修改结果，仍不落盘", "默认导出位置（尚未写入）：", screening.InputSha256, "待改名数（计划）：1", "最终目标模型数：1", "1. 待改名", "旧名称 → 计划新 modelName：右开门板", "（无）" })
            AssertContains(needle, previewText, "screening formatter includes");
    }

    private static void TestPrepareInMemoryAndRepeatedExport()
    {
        string dir = NewCase("prepare_in_memory_export");
        var changed = Child("c1", "旧名称", parameters: Arr(KmfEntry("1.0")));
        var conform = Child("c2", "右开门板", ignoreParameters: Arr(KmfEntry("1")));
        var excluded = Child("c3", "中间件", ignoreParameters: Arr(KmfEntry("0")));
        byte[] input = RootBytes(Parent("p", Arr(changed, conform, excluded)));
        string inputPath = WriteBytes(dir, "input.json", input);
        DateTime mtimeBefore = File.GetLastWriteTimeUtc(inputPath);
        byte[] expected = ExpectedByPlan(input, JsonPostProcessor.BuildPlan(input));
        var screening = JsonPostProcessor.ScreenFile(inputPath);

        var prepared = JsonPostProcessor.PrepareModification(inputPath,
            () => new DateTime(2026, 12, 16, 17, 30, 0, DateTimeKind.Local), screening.InputSha256);
        AssertEqual(4, prepared.Summary.ScannedModels, "prepared scanned");
        AssertEqual(1, prepared.Summary.QualifiedParents, "prepared parents");
        AssertEqual(3, prepared.Summary.DirectChildren, "prepared direct children");
        AssertEqual(3, prepared.Summary.MatchedCandidates, "prepared matched");
        AssertEqual(1, prepared.Summary.ExcludedMiddle, "prepared excluded");
        AssertEqual(2, prepared.Summary.FinalTargets, "prepared final targets");
        AssertEqual(1, prepared.Summary.Modified, "prepared modified");
        AssertEqual(1, prepared.Summary.AlreadyConforming, "prepared conforming");
        AssertEqual(2, prepared.Targets.Count, "prepared detail count");
        AssertEqual(1, prepared.Excluded.Count, "prepared excluded detail count");
        AssertEqual("右开门板", prepared.Targets[0].NewModelName, "prepared new name");
        AssertEqual("2026-12-16 17:30:00", prepared.PreparedAtText, "prepared time text");
        AssertEqual(Path.Combine(dir, "后处理-input.json"), prepared.DefaultOutputPath, "prepared default export path");
        AssertEqual(expected.Length, prepared.OutputSize, "prepared output size");
        AssertEqual(Sha256(expected), prepared.OutputSha256, "prepared output hash");
        AssertEqual(Sha256(input), prepared.InputSha256, "prepared input hash");
        AssertTrue(!File.Exists(prepared.DefaultOutputPath), "PrepareModification creates no output");
        AssertEqual(1, Directory.GetFiles(dir).Length, "prepare leaves only input");
        AssertByteEqual(input, File.ReadAllBytes(inputPath), "prepare keeps input bytes");
        AssertEqual(mtimeBefore, File.GetLastWriteTimeUtc(inputPath), "prepare keeps input mtime");

        string preview = ReportTextFormatter.ToPreparedText(prepared);
        foreach (string needle in new[] { "修改完成报告 — 尚未导出", "已写入磁盘：否", "结果状态：修改完成（内存修改已复核，尚未导出文件）", prepared.DefaultOutputPath, prepared.InputSha256, prepared.OutputSha256, "实际修改 modelName 数：1", "新 modelName：右开门板" })
            AssertContains(needle, preview, "prepared text must say not yet exported");

        // 已确认结果是内存快照：之后输入变化也不影响此次导出字节；重新修改才会读新输入。
        byte[] inputAfterPrepare = new byte[input.Length + 1];
        Buffer.BlockCopy(input, 0, inputAfterPrepare, 0, input.Length);
        inputAfterPrepare[^1] = (byte)' ';
        File.WriteAllBytes(inputPath, inputAfterPrepare);
        var first = JsonPostProcessor.ExportPrepared(prepared, prepared.DefaultOutputPath,
            () => new DateTime(2026, 12, 16, 17, 31, 0, DateTimeKind.Local));
        AssertEqual(false, first.OverwroteExisting, "first export new file");
        AssertEqual(prepared.DefaultOutputPath, first.OutputPath, "first export path");
        AssertEqual("2026-12-16 17:31:00", first.CompletedAtText, "export time text");
        AssertEqual(prepared.OutputSha256, first.OutputSha256, "first export hash reported");
        AssertByteEqual(expected, File.ReadAllBytes(first.OutputPath), "first export equals confirmed in-memory bytes");
        AssertByteEqual(inputAfterPrepare, File.ReadAllBytes(inputPath), "export never alters input snapshot changes");

        string nested = Path.Combine(dir, "另存 目录 #1");
        Directory.CreateDirectory(nested);
        string alt = Path.Combine(nested, "副本 空格#2.json");
        var second = JsonPostProcessor.ExportPrepared(prepared, alt);
        AssertEqual(false, second.OverwroteExisting, "alternate export new file");
        AssertEqual(prepared.OutputSha256, second.OutputSha256, "alternate export hash same");
        AssertByteEqual(expected, File.ReadAllBytes(alt), "repeated export identical bytes");

        var third = JsonPostProcessor.ExportPrepared(prepared, prepared.DefaultOutputPath);
        AssertEqual(true, third.OverwroteExisting, "repeated export to existing target overwrites");
        AssertByteEqual(expected, File.ReadAllBytes(third.OutputPath), "overwrite repeated export identical bytes");
        AssertEqual(3, Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories).Length, "only expected exported files exist");
    }

    private static void TestPrepareGuardAndExportFailures()
    {
        string dir = NewCase("prepare_guard_export_fail");
        var c = Child("c", "旧名称", parameters: Arr(KmfEntry("1.0")));
        byte[] original = RootBytes(Parent("p", Arr(c)));
        string inputPath = WriteBytes(dir, "input.json", original);
        var screening = JsonPostProcessor.ScreenFile(inputPath);
        byte[] sentinel = Encoding.UTF8.GetBytes("旧目标哨兵-导出失败也不能破坏");
        File.WriteAllBytes(screening.OutputPath, sentinel);

        byte[] changed = new byte[original.Length + 1];
        Buffer.BlockCopy(original, 0, changed, 0, original.Length);
        changed[^1] = (byte)'\n';
        File.WriteAllBytes(inputPath, changed);
        ExpectProcessingException(() => JsonPostProcessor.PrepareModification(inputPath, expectedInputSha256: screening.InputSha256),
            "确认筛选结果", "已发生变化");
        AssertByteEqual(sentinel, File.ReadAllBytes(screening.OutputPath), "stale prepare does not touch old target");
        AssertByteEqual(changed, File.ReadAllBytes(inputPath), "stale prepare keeps current input");
        AssertEqual(2, Directory.GetFiles(dir).Length, "stale prepare leaves no temp");

        var fresh = JsonPostProcessor.ScreenFile(inputPath);
        var prepared = JsonPostProcessor.PrepareModification(inputPath, expectedInputSha256: fresh.InputSha256);
        AssertByteEqual(sentinel, File.ReadAllBytes(screening.OutputPath), "prepare after confirm still writes nothing");
        AssertEqual(2, Directory.GetFiles(dir).Length, "prepare after confirm leaves just input+sentinel");

        var same = ExpectProcessingException(() => JsonPostProcessor.ExportPrepared(prepared, inputPath), "校验导出路径", "不能与输入原文件相同");
        AssertByteEqual(changed, File.ReadAllBytes(inputPath), "export to input path rejected without write");
        AssertEqual(Path.GetFullPath(inputPath), same.FilePath, "same-path error locator");

        using (var hold = new FileStream(screening.OutputPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            ExpectProcessingException(() => JsonPostProcessor.ExportPrepared(prepared, screening.OutputPath), "提交输出文件");
        }
        AssertByteEqual(sentinel, File.ReadAllBytes(screening.OutputPath), "locked export failure preserves old target");
        AssertEqual(2, Directory.GetFiles(dir).Length, "locked export failure leaves no temp residue");

        var retry = JsonPostProcessor.ExportPrepared(prepared, screening.OutputPath);
        AssertEqual(true, retry.OverwroteExisting, "same prepared can retry after export failure");
        AssertEqual(prepared.OutputSha256, Sha256(File.ReadAllBytes(retry.OutputPath)), "retried export equals prepared bytes");
        AssertByteEqual(changed, File.ReadAllBytes(inputPath), "input unchanged through exports");
    }

    private static void TestScreeningReadOnly()
    {
        string dir = NewCase("screening_readonly");
        var changed = Child("c1", "旧名称一", parameters: Arr(KmfEntry("1.0")));
        var conform = Child("c2", "右开门板", ignoreParameters: Arr(KmfEntry("1")));
        var excluded = Child("c3", "中间件(门板五金组合)", ignoreParameters: Arr(KmfEntry("0")));
        var noHit = Child("c4", "普通子件", parameters: Arr(new JsonObject { ["name"] = "openDirection", ["value"] = "1" }));
        byte[] input = RootBytes(Parent("p", Arr(changed, conform, excluded, noHit)));
        string inputPath = WriteBytes(dir, "sample.json", input);
        DateTime mtimeBefore = File.GetLastWriteTimeUtc(inputPath);
        var s = JsonPostProcessor.ScreenFile(inputPath, () => new DateTime(2026, 12, 16, 15, 5, 0, DateTimeKind.Local));

        AssertEqual(5, s.Summary.ScannedModels, "screening scanned");
        AssertEqual(1, s.Summary.QualifiedParents, "screening parents");
        AssertEqual(4, s.Summary.DirectChildren, "screening direct children");
        AssertEqual(3, s.Summary.MatchedCandidates, "screening matched");
        AssertEqual(1, s.Summary.ExcludedMiddle, "screening excluded");
        AssertEqual(2, s.Summary.FinalTargets, "screening final targets");
        AssertEqual(1, s.Summary.Modified, "screening planned modified");
        AssertEqual(1, s.Summary.AlreadyConforming, "screening already conforming");
        AssertEqual(2, s.Targets.Count, "screening targets detail");
        AssertEqual(1, s.Excluded.Count, "screening excluded detail");
        AssertEqual("待改名", s.Targets[0].PendingStatus, "preview pending status");
        AssertEqual("名称已符合", s.Targets[1].PendingStatus, "preview conformed status");
        AssertEqual("右开门板", s.Targets[0].NewModelName, "preview planned name");
        AssertEqual(Sha256(input), s.InputSha256, "screening input hash");
        AssertEqual("2026-12-16 15:05:00", s.ScreenedAtText, "screening time text");
        AssertTrue(!File.Exists(s.OutputPath), "screening creates no output");
        AssertEqual(1, Directory.GetFiles(dir).Length, "screening leaves only input, no temp");
        AssertByteEqual(input, File.ReadAllBytes(inputPath), "screening leaves input bytes");
        AssertEqual(mtimeBefore, File.GetLastWriteTimeUtc(inputPath), "screening leaves input mtime");

        var r = JsonPostProcessor.ProcessFile(inputPath, expectedInputSha256: s.InputSha256);
        AssertSummary(r, 5, 1, 4, 3, 1, 2, 1, 1);
        AssertEqual(Sha256(input), r.InputSha256, "confirmed input hash same");
        AssertEqual("右开门板", r.Targets[0].NewModelName, "confirmed output new name");
        AssertContains("\"右开门板\"", Encoding.UTF8.GetString(File.ReadAllBytes(r.OutputPath)), "confirmed output written");

        string invalid = NewCase("screening_invalid_readonly");
        byte[] bad = Encoding.UTF8.GetBytes("{");
        string badPath = WriteBytes(invalid, "bad.json", bad);
        ExpectProcessingException(() => JsonPostProcessor.ScreenFile(badPath), "解析输入 JSON");
        AssertEqual(1, Directory.GetFiles(invalid).Length, "invalid screening writes nothing");
    }

    private static void TestScreeningChangedGuard()
    {
        string dir = NewCase("screening_changed_guard");
        var c = Child("c", "旧名称", parameters: Arr(KmfEntry("1.0")));
        byte[] original = RootBytes(Parent("p", Arr(c)));
        string inputPath = WriteBytes(dir, "input.json", original);
        var screening = JsonPostProcessor.ScreenFile(inputPath);
        AssertTrue(!File.Exists(screening.OutputPath), "preview no target yet");
        byte[] sentinel = Encoding.UTF8.GetBytes("旧目标哨兵-筛选后输入必须重筛");
        File.WriteAllBytes(screening.OutputPath, sentinel);

        byte[] changed = new byte[original.Length + 1];
        Buffer.BlockCopy(original, 0, changed, 0, original.Length);
        changed[^1] = (byte)'\n';
        File.WriteAllBytes(inputPath, changed);
        var ex = ExpectProcessingException(() => JsonPostProcessor.ProcessFile(inputPath, expectedInputSha256: screening.InputSha256), "确认筛选结果", "已发生变化");
        AssertEqual("确认筛选结果", ex.Stage, "stale token stage");
        AssertByteEqual(sentinel, File.ReadAllBytes(screening.OutputPath), "stale token preserves old target");
        AssertByteEqual(changed, File.ReadAllBytes(inputPath), "stale token preserves current input");
        AssertEqual(2, Directory.GetFiles(dir).Length, "stale token leaves no temp residue");

        var fresh = JsonPostProcessor.ScreenFile(inputPath);
        AssertTrue(fresh.InputSha256 != screening.InputSha256, "rescreen computes new hash");
        AssertEqual(1, fresh.Summary.Modified, "fresh screening still sees target");
        var r = JsonPostProcessor.ProcessFile(inputPath, expectedInputSha256: fresh.InputSha256);
        AssertEqual(true, r.OverwroteExisting, "fresh confirmation overwrites old target");
        AssertEqual("右开门板", r.Targets[0].NewModelName, "fresh confirmation maps target");
        AssertTrue(File.ReadAllBytes(r.OutputPath).Length > sentinel.Length, "fresh confirmation writes output");
    }

    private static void TestExactNumericBoundaries()
    {
        foreach (string text in new[] {
            "4e-1000", "-1e-1000", "5e-1000", "4e999999999999999999999",
            "4.0000000000000000000000000001", "4.00000000000000000000000000001",
            "1.00000000000000000000000000001", "-0.00000000000000000000000000001", "0e" })
        {
            AssertTrue(!JsonPostProcessor.TryNormalizeKmfValue(text, out _), "exact parser must reject: " + text);
        }
        foreach (var (text, expected) in new (string, int)[] {
            ("0e-99999999999999999999", 0), ("-0e99999999999999999999", 0),
            ("4.000e0", 4), ("40e-1", 4), ("0.0001e4", 1), ("0.1e1", 1) })
        {
            AssertTrue(JsonPostProcessor.TryNormalizeKmfValue(text, out int actual), "exact parser should accept: " + text);
            AssertEqual(expected, actual, "exact numeric value: " + text);
        }

        string dir = NewCase("exact_parent_category");
        const string prefix = "{\"paramModel\":[{\"id\":\"p\",\"modelName\":\"p\",\"prodCatId\":";
        const string suffix = ",\"parameters\":[{\"simpleName\":\"KMFX\"}],\"subModels\":[]}]}";
        string invalidPath = WriteBytes(dir, "invalid.json", Encoding.UTF8.GetBytes(prefix + "498.00000000000000000000000000001" + suffix));
        AssertEqual(0, JsonPostProcessor.ScreenFile(invalidPath).Summary.QualifiedParents, "rounded category must not qualify");
        string validPath = WriteBytes(dir, "valid.json", Encoding.UTF8.GetBytes(prefix + "498.000e0" + suffix));
        AssertEqual(1, JsonPostProcessor.ScreenFile(validPath).Summary.QualifiedParents, "exact 498 with exponent should qualify");
        AssertEqual(2, Directory.GetFiles(dir).Length, "exact category screening writes no files");
    }

    private static void TestInputAliasProtection()
    {
        if (!OperatingSystem.IsWindows()) return;
        string dir = NewCase("input_alias_protection");
        byte[] original = RootBytes(Parent("p", Arr(Child("c", "旧名称", parameters: Arr(KmfEntry("1"))))));
        string inputPath = WriteBytes(dir, "input.json", original);
        var prepared = JsonPostProcessor.PrepareModification(inputPath);

        string deviceAlias = @"\\?\" + inputPath;
        ExpectProcessingException(() => JsonPostProcessor.ExportPrepared(prepared, deviceAlias), "校验导出路径", "同一文件");
        AssertByteEqual(original, File.ReadAllBytes(inputPath), "device alias cannot overwrite input");
        AssertEqual(1, Directory.GetFiles(dir).Length, "device alias leaves no output or temp");

        string hardLink = Path.Combine(dir, "hardlink.json");
        if (!CreateHardLinkW(hardLink, inputPath, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateHardLinkW failed");
        ExpectProcessingException(() => JsonPostProcessor.ExportPrepared(prepared, hardLink), "校验导出路径", "同一文件");
        AssertByteEqual(original, File.ReadAllBytes(inputPath), "hardlink alias cannot overwrite input");
        AssertByteEqual(original, File.ReadAllBytes(hardLink), "hardlink remains original bytes");
        AssertEqual(2, Directory.GetFiles(dir).Length, "hardlink alias leaves no output or temp");

        string replacedDir = NewCase("input_rename_then_path_replaced");
        string originalPath = WriteBytes(replacedDir, "input.json", original);
        var stalePathPrepared = JsonPostProcessor.PrepareModification(originalPath);
        string renamedOriginal = Path.Combine(replacedDir, "renamed-original.json");
        File.Move(originalPath, renamedOriginal);
        byte[] replacement = Encoding.UTF8.GetBytes("{\"replacement\":true}");
        File.WriteAllBytes(originalPath, replacement);
        ExpectProcessingException(() => JsonPostProcessor.ExportPrepared(stalePathPrepared, renamedOriginal), "校验导出路径", "同一文件");
        AssertByteEqual(original, File.ReadAllBytes(renamedOriginal), "renamed original input stays unchanged");
        AssertByteEqual(replacement, File.ReadAllBytes(originalPath), "replacement at original path stays unchanged");
        var exportedAfterRename = JsonPostProcessor.ExportPrepared(stalePathPrepared, Path.Combine(replacedDir, "exported.json"));
        AssertEqual(true, Sha256(File.ReadAllBytes(exportedAfterRename.OutputPath)) == stalePathPrepared.OutputSha256, "saved original identity allows unrelated output");
        AssertByteEqual(original, File.ReadAllBytes(renamedOriginal), "successful export still preserves renamed original");
    }

    private static void TestOverwriteAuthorization()
    {
        string dir = NewCase("overwrite_authorization");
        byte[] original = RootBytes(Parent("p", Arr(Child("c", "旧名称", parameters: Arr(KmfEntry("1"))))));
        string inputPath = WriteBytes(dir, "input.json", original);
        var prepared = JsonPostProcessor.PrepareModification(inputPath);
        string outputPath = prepared.DefaultOutputPath;
        byte[] sentinel = Encoding.UTF8.GetBytes("未获覆盖授权的目标");
        File.WriteAllBytes(outputPath, sentinel);

        ExpectProcessingException(() => JsonPostProcessor.ExportPrepared(prepared, outputPath, allowOverwrite: false), "提交输出文件");
        AssertByteEqual(sentinel, File.ReadAllBytes(outputPath), "unapproved existing target preserved");
        AssertEqual(2, Directory.GetFiles(dir).Length, "unapproved overwrite leaves no temp");

        var overwritten = JsonPostProcessor.ExportPrepared(prepared, outputPath, allowOverwrite: true);
        AssertEqual(true, overwritten.OverwroteExisting, "approved overwrite reports replacement");
        AssertEqual(prepared.OutputSha256, Sha256(File.ReadAllBytes(outputPath)), "approved overwrite writes prepared bytes");
        string newPath = Path.Combine(dir, "new-output.json");
        var created = JsonPostProcessor.ExportPrepared(prepared, newPath, allowOverwrite: false);
        AssertEqual(false, created.OverwroteExisting, "no-overwrite export creates new target");
        AssertByteEqual(original, File.ReadAllBytes(inputPath), "overwrite authorization never changes input");
    }

    private static void TestCleanupReportingAndClock()
    {
        string dir = NewCase("cleanup_reporting_clock");
        string tempPath = Path.Combine(dir, ".cleanup-test.tmp");
        int attempts = 0;
        Exception? cleanupFailure = JsonPostProcessor.DeleteTemporaryFileWithRetry(tempPath, path =>
        {
            attempts++;
            AssertEqual(tempPath, path, "cleanup callback path");
            return new IOException("模拟临时文件删除失败");
        });
        AssertEqual(4, attempts, "cleanup retries four attempts");
        AssertTrue(cleanupFailure is IOException, "cleanup failure is returned, not swallowed");
        File.WriteAllBytes(tempPath, new byte[] { 1, 2, 3 });
        AssertEqual(null, JsonPostProcessor.DeleteTemporaryFileWithRetry(tempPath), "real cleanup succeeds");
        AssertTrue(!File.Exists(tempPath), "real cleanup removes temp");
        AssertEqual(null, JsonPostProcessor.DeleteTemporaryFileWithRetry(Path.Combine(dir, "missing.tmp")), "missing temp is already clean");
        string stuckTemp = Path.Combine(dir, "stuck.tmp");
        File.WriteAllBytes(stuckTemp, new byte[] { 4, 5, 6 });
        Exception? stuckFailure = JsonPostProcessor.DeleteTemporaryFileWithRetry(stuckTemp,
            _ => new UnauthorizedAccessException("模拟无权限删除"));
        AssertTrue(stuckFailure is UnauthorizedAccessException, "permission cleanup failure is reported");
        AssertTrue(File.Exists(stuckTemp), "failed cleanup does not pretend the temp file disappeared");
        File.Delete(stuckTemp);

        byte[] original = RootBytes(Parent("p", Arr(Child("c", "旧名称", parameters: Arr(KmfEntry("1"))))));
        string inputPath = WriteBytes(dir, "input.json", original);
        int clockCalls = 0;
        Func<DateTime> clock = () =>
        {
            clockCalls++;
            if (clockCalls == 1) return new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Local);
            throw new InvalidOperationException("模拟导出时钟失败");
        };
        try
        {
            JsonPostProcessor.ProcessFile(inputPath, clock);
            throw new Exception("Expected export clock failure");
        }
        catch (InvalidOperationException ex)
        {
            AssertContains("导出时钟", ex.Message, "clock failure message");
        }
        AssertEqual(2, clockCalls, "prepare and export each read clock once");
        AssertTrue(!File.Exists(JsonPostProcessor.BuildOutputPath(inputPath)), "clock failure happens before output commit");
        AssertByteEqual(original, File.ReadAllBytes(inputPath), "clock failure preserves input");
        AssertEqual(1, Directory.GetFiles(dir).Length, "clock failure leaves no output or temp");
    }

    private static void TestUiSelectionAndErrorText()
    {
        string dir = NewCase("ui_selection_error_text");
        byte[] firstBytes = RootBytes(Parent("p1", Arr(Child("c1", "旧名称一", parameters: Arr(KmfEntry("1"))))));
        byte[] secondBytes = RootBytes(Parent("p2", Arr(Child("c2", "旧名称二", parameters: Arr(KmfEntry("0"))))));
        string firstPath = WriteBytes(dir, "first.json", firstBytes);
        string secondPath = WriteBytes(dir, "second.json", secondBytes);
        string invalidPath = WriteBytes(dir, "invalid.txt", new byte[] { 1, 2, 3 });
        var select = typeof(DoorRenameWorkspace).GetMethod("SelectFile", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var preparedField = typeof(DoorRenameWorkspace).GetField("_prepared", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var inputField = typeof(DoorRenameWorkspace).GetField("_inputPath", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var lastExportField = typeof(DoorRenameWorkspace).GetField("_lastExportPath", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        using (var form = new MainForm())
        {
            DoorRenameWorkspace workspace = form.DoorWorkspace;
            select.Invoke(workspace, new object[] { firstPath });
            var prepared = JsonPostProcessor.PrepareModification(firstPath);
            preparedField.SetValue(workspace, prepared);
            lastExportField.SetValue(workspace, "previous-export.json");

            select.Invoke(workspace, new object[] { invalidPath });
            AssertEqual(firstPath, (string?)inputField.GetValue(workspace), "invalid extension preserves selected input");
            AssertTrue(ReferenceEquals(prepared, preparedField.GetValue(workspace)), "invalid extension preserves prepared result");
            AssertEqual("previous-export.json", (string?)lastExportField.GetValue(workspace), "invalid extension preserves last export path");

            select.Invoke(workspace, new object[] { Path.Combine(dir, "missing.json") });
            AssertEqual(firstPath, (string?)inputField.GetValue(workspace), "missing candidate preserves selected input");
            AssertTrue(ReferenceEquals(prepared, preparedField.GetValue(workspace)), "missing candidate preserves prepared result");

            select.Invoke(workspace, new object[] { secondPath });
            AssertEqual(secondPath, (string?)inputField.GetValue(workspace), "valid new selection replaces input");
            AssertEqual(null, preparedField.GetValue(workspace), "valid new selection clears old prepared result");
            AssertEqual(null, lastExportField.GetValue(workspace), "valid new selection clears last export path");
        }

        using (var cleanupDialog = new ErrorDialog(new ProcessingException("清理临时文件", "failed",
            filePath: "output.json", temporaryFilePath: "leftover.tmp"), "input.json", "output.json"))
        {
            string text = string.Join("\n", DescendantLabels(cleanupDialog).Select(label => label.Text));
            AssertContains("临时文件清理失败", text, "cleanup warning is visible");
            AssertContains("leftover.tmp", text, "cleanup temp path is visible");
        }
        using (var unknownDialog = new ErrorDialog(new ProcessingException("程序异常", "failed",
            filePath: "output.json", commitStateUnknown: true), "input.json", "output.json"))
        {
            string text = string.Join("\n", DescendantLabels(unknownDialog).Select(label => label.Text));
            AssertContains("未能确认", text, "unknown commit state uses cautious wording");
        }
    }

    private static IEnumerable<Label> DescendantLabels(Control root)
    {
        foreach (Control child in root.Controls)
        {
            if (child is Label label) yield return label;
            foreach (Label nested in DescendantLabels(child)) yield return nested;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(string newLinkPath, string existingFilePath, IntPtr securityAttributes);
}
