using System.Text;
using System.Text.Json;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.Tests;

internal static partial class Program
{
    private const string SevenMaterialOldTriplet = "\"合成基材A\", \"测试品牌_测试花色#合成\", \"\"";
    private const string SevenMaterialNewTriplet = "\"测试品牌/测试花色#合成\", \"测试品牌\", \"测试花色#合成\"";

    private static string MaterialSevenJson()
    {
        var rows = new List<string>();
        for (int i = 0; i < 7; i++)
        {
            rows.Add("    {\"id\": " + i + ", \"mat\": [\"合成基材A\", \"测试品牌_测试花色#合成\", \"\"], \"keepEmpty\": \"\"}");
        }
        return "\uFEFF{\r\n  \"keep\": \"A\\u0042\\nC\\/D\",\r\n  \"number\": 1.2300e+02,\r\n  \"文件\": [\r\n" + string.Join(",\r\n", rows) + "\r\n  ],\r\n  \"ucs\": [1,0,0]\r\n}\r\n";
    }

    private static int CountMaterialTextOccurrences(string text, string needle)
    {
        int count = 0;
        int start = 0;
        while ((start = text.IndexOf(needle, start, StringComparison.Ordinal)) >= 0)
        {
            count++;
            start += needle.Length;
        }
        return count;
    }

    private static void TestMaterialTextSevenGroupsAndFormatFidelity()
    {
        string before = MaterialSevenJson();
        MaterialTextProcessResult result = MaterialTextProcessor.Process(before);
        AssertTrue(result.Changed, "material result changed flag");
        AssertEqual(7, result.ModifiedGroupCount, "material group count");
        AssertEqual(21, result.ModifiedStringCount, "material string count");
        AssertEqual(21, result.Patches.Count, "material patch count");

        string expected = before.Replace(SevenMaterialOldTriplet, SevenMaterialNewTriplet, StringComparison.Ordinal);
        AssertEqual(expected, result.OutputText, "format, whitespace, BOM, other escapes and number spelling stay exact");
        AssertEqual(7, CountMaterialTextOccurrences(before, SevenMaterialOldTriplet), "fixture exact old triple count");
        AssertEqual(0, CountMaterialTextOccurrences(result.OutputText, SevenMaterialOldTriplet), "no old triple remains");
        AssertTrue(result.OutputText.StartsWith("\uFEFF", StringComparison.Ordinal), "BOM character preserved");
        byte[] outputBytes = Encoding.UTF8.GetBytes(result.OutputText);
        AssertTrue(outputBytes.Length >= 3 && outputBytes[0] == 0xEF && outputBytes[1] == 0xBB && outputBytes[2] == 0xBF, "UTF-8 BOM bytes preserved");
        AssertContains("\"keep\": \"A\\u0042\\nC\\/D\"", result.OutputText, "unrelated string escape text stays raw");
        AssertContains("\"number\": 1.2300e+02", result.OutputText, "number literal spelling preserved");
        AssertContains("\"ucs\": [1,0,0]", result.OutputText, "unrelated array preserved");
        AssertEqual(7, CountMaterialTextOccurrences(result.OutputText, "\"\""), "only unrelated keepEmpty empty strings remain");

        string[] oldBySlot = { "合成基材A", "测试品牌_测试花色#合成", "" };
        string[] newBySlot = { "测试品牌/测试花色#合成", "测试品牌", "测试花色#合成" };
        int previousEnd = 0;
        for (int i = 0; i < result.Patches.Count; i++)
        {
            MaterialTextPatch patch = result.Patches[i];
            AssertEqual(i / 3, patch.GroupIndex, "patch group index " + i);
            AssertEqual(i % 3, patch.Slot, "patch slot " + i);
            AssertEqual(oldBySlot[i % 3], patch.OldValue, "patch old value " + i);
            AssertEqual(newBySlot[i % 3], patch.NewValue, "patch new value " + i);
            AssertTrue(patch.StartByte >= previousEnd && patch.EndByte > patch.StartByte, "patch ranges are ordered and non-overlapping " + i);
            previousEnd = patch.EndByte;
        }
    }

    private static void TestMaterialTextCandidatesAndNested()
    {
        string input = "{"
            + "\"brand_花色\":\"\","
            + "\"a\":[\"\",\"甲_乙\",\"\"],"
            + "\"b\":[\"基材\",\"没有下划线\",\"\"],"
            + "\"c\":[\"基材\",\"_花色\",\"\"],"
            + "\"d\":[\"基材\",\"品牌_\",\"\"],"
            + "\"e\":[\"基材\",\"品牌_花色\",\"非空第三项\"],"
            + "\"f\":[\"基材\",\"  _花色\",\"\"],"
            + "\"g\":[\"基材\",\"品牌_花色\",\"\"],"
            + "\"n\":[[[\"嵌套基材\",\"甲_乙_丙\",\"\"]]],"
            + "\"i\":[\"品牌/花色\",\"品牌\",\"花色\"],"
            + "\"k\":{\"x\":[\"对象内基材\",\"北_杉_木\",\"\"]}"
            + "}";

        MaterialTextProcessResult result = MaterialTextProcessor.Process(input);
        AssertEqual(4, result.ModifiedGroupCount, "only valid candidates are accepted");
        AssertEqual(12, result.ModifiedStringCount, "three strings per accepted candidate");

        string expected = input
            .Replace("\"基材\",\"品牌_花色\",\"\"", "\"品牌/花色\",\"品牌\",\"花色\"", StringComparison.Ordinal)
            .Replace("\"基材\",\"  _花色\",\"\"", "\"  /花色\",\"  \",\"花色\"", StringComparison.Ordinal)
            .Replace("\"嵌套基材\",\"甲_乙_丙\",\"\"", "\"甲/乙_丙\",\"甲\",\"乙_丙\"", StringComparison.Ordinal)
            .Replace("\"对象内基材\",\"北_杉_木\",\"\"", "\"北/杉_木\",\"北\",\"杉_木\"", StringComparison.Ordinal);
        AssertEqual(expected, result.OutputText, "candidate replacement without incidental edits");

        using JsonDocument doc = JsonDocument.Parse(result.OutputText);
        JsonElement root = doc.RootElement;
        AssertEqual("", root.GetProperty("brand_花色").GetString() ?? "", "property names are never rewritten");
        AssertEqual("", root.GetProperty("a")[0].GetString() ?? "", "empty first slot rejects candidate");
        AssertEqual("甲_乙", root.GetProperty("a")[1].GetString() ?? "", "non-candidate second slot untouched");
        AssertEqual("没有下划线", root.GetProperty("b")[1].GetString() ?? "", "missing underscore rejects candidate");
        AssertEqual("_花色", root.GetProperty("c")[1].GetString() ?? "", "leading underscore rejects candidate");
        AssertEqual("品牌_", root.GetProperty("d")[1].GetString() ?? "", "trailing underscore rejects candidate");
        AssertEqual("品牌_花色", root.GetProperty("e")[1].GetString() ?? "", "non-empty third slot rejects candidate");
        AssertEqual("  /花色", root.GetProperty("f")[0].GetString() ?? "", "non-empty whitespace brand is not over-restricted");
        AssertEqual("  ", root.GetProperty("f")[1].GetString() ?? "", "whitespace brand stays as decoded value");
        AssertEqual("花色", root.GetProperty("f")[2].GetString() ?? "", "series after the first underscore");
        AssertEqual("品牌/花色", root.GetProperty("g")[0].GetString() ?? "", "top-level array candidate display value");
        AssertEqual("品牌", root.GetProperty("g")[1].GetString() ?? "", "top-level array candidate brand");
        AssertEqual("花色", root.GetProperty("g")[2].GetString() ?? "", "top-level array candidate series");
        AssertEqual("甲/乙_丙", root.GetProperty("n")[0][0][0].GetString() ?? "", "nested arrays use first underscore only");
        AssertEqual("乙_丙", root.GetProperty("n")[0][0][2].GetString() ?? "", "nested array series rest after first underscore");
        AssertEqual("品牌", root.GetProperty("i")[1].GetString() ?? "", "already new-format triple stays untouched");
        AssertEqual("北/杉_木", root.GetProperty("k").GetProperty("x")[0].GetString() ?? "", "array nested in object value matched");

        string duplicate = "{\"x\":[\"基材\",\"甲_乙\",\"\"],\"x\":0}";
        MaterialTextProcessResult duplicateResult = MaterialTextProcessor.Process(duplicate);
        AssertEqual(1, duplicateResult.ModifiedGroupCount, "duplicate property earlier value is still scanned");
        AssertEqual("{\"x\":[\"甲/乙\",\"甲\",\"乙\"],\"x\":0}", duplicateResult.OutputText, "duplicate property earlier triple is patched, later value untouched");
        string duplicateBoth = "{\"x\":[\"基材\",\"甲_乙\",\"\"],\"x\":[\"基材\",\"丙_丁\",\"\"]}";
        MaterialTextProcessResult bothResult = MaterialTextProcessor.Process(duplicateBoth);
        AssertEqual(2, bothResult.ModifiedGroupCount, "both duplicate property array values are scanned");
        AssertEqual("{\"x\":[\"甲/乙\",\"甲\",\"乙\"],\"x\":[\"丙/丁\",\"丙\",\"丁\"]}", bothResult.OutputText, "both duplicate property values patched");
    }

    private static void TestMaterialTextNoHitAndIdempotent()
    {
        string noHit = " { \"a\" : [\"x\",\"y_z\",\"third\"] } \r\n";
        MaterialTextProcessResult unchanged = MaterialTextProcessor.Process(noHit);
        AssertTrue(!unchanged.Changed, "no-hit changed flag false");
        AssertEqual(0, unchanged.ModifiedGroupCount, "no-hit group count");
        AssertEqual(0, unchanged.ModifiedStringCount, "no-hit string count");
        AssertEqual(noHit, unchanged.OutputText, "no-hit text returns exactly");
        AssertEqual(0, unchanged.Patches.Count, "no-hit has no patches");

        string onceInput = "{\"a\":[\"基材\",\"甲_乙\",\"\"]}";
        MaterialTextProcessResult once = MaterialTextProcessor.Process(onceInput);
        AssertEqual("{\"a\":[\"甲/乙\",\"甲\",\"乙\"]}", once.OutputText, "single group output");
        AssertEqual(1, once.ModifiedGroupCount, "single group count");
        MaterialTextProcessResult twice = MaterialTextProcessor.Process(once.OutputText);
        AssertTrue(!twice.Changed, "second pass changed flag false");
        AssertEqual(0, twice.ModifiedGroupCount, "second pass no groups");
        AssertEqual(once.OutputText, twice.OutputText, "second pass is byte-for-byte unchanged");

        foreach (string scalar in new[] { "null", "true", "42", "\"品牌_花色\"", "{}", "[]" })
        {
            MaterialTextProcessResult result = MaterialTextProcessor.Process(scalar);
            AssertEqual(0, result.ModifiedGroupCount, "valid scalar/empty container has no groups: " + scalar);
            AssertEqual(scalar, result.OutputText, "valid scalar/empty container returns exactly: " + scalar);
        }
    }

    private static void TestMaterialTextEscaping()
    {
        string input = "{\"keep\":\"A\\u0042\\nC\\/D\",\"v\":[\"旧基材\",\"品牌\\\"甲_花色\\\\乙\\n尾\",\"\"]}";
        string brand = "品牌\"甲";
        string series = "花色\\乙\n尾";
        MaterialTextProcessResult result = MaterialTextProcessor.Process(input);
        AssertEqual(1, result.ModifiedGroupCount, "escaped-values group count");
        AssertEqual(3, result.ModifiedStringCount, "escaped-values string count");
        AssertEqual(brand + "/" + series, result.Patches[0].NewValue, "escaped display decoded value");
        AssertEqual(brand, result.Patches[1].NewValue, "escaped brand decoded value");
        AssertEqual(series, result.Patches[2].NewValue, "escaped series decoded value");

        using JsonDocument doc = JsonDocument.Parse(result.OutputText);
        JsonElement values = doc.RootElement.GetProperty("v");
        AssertEqual(brand + "/" + series, values[0].GetString() ?? "", "quote/backslash/newline decode in display slot");
        AssertEqual(brand, values[1].GetString() ?? "", "quote/backslash/newline decode in brand slot");
        AssertEqual(series, values[2].GetString() ?? "", "quote/backslash/newline decode in series slot");
        AssertContains("\"keep\":\"A\\u0042\\nC\\/D\"", result.OutputText, "unrelated escapes stay literal");
        AssertTrue(!result.OutputText.Contains('\n'), "newline in new value must be JSON escaped");
        AssertContains("\\n尾", result.OutputText, "newline escape present in output literal");
    }

    private static ProcessingException CaptureMaterialFailure(string input)
    {
        try
        {
            _ = MaterialTextProcessor.Process(input);
        }
        catch (ProcessingException ex)
        {
            return ex;
        }
        throw new Exception("MaterialTextProcessor should have thrown ProcessingException");
    }

    private static void TestMaterialTextStrictFailures()
    {
        foreach (string invalid in new[] { "", "   ", "{", "{\"a\":1,}", "{\"a\":1} trailing", "[1,]" })
        {
            ProcessingException ex = CaptureMaterialFailure(invalid);
            AssertEqual("解析 JSON 文本", ex.Stage, "invalid JSON stage for [" + invalid + "]");
            AssertTrue(!string.IsNullOrWhiteSpace(ex.Message), "invalid JSON message is non-empty");
        }

        string loneSurrogate = "{\"a\":\"" + (char)0xD800 + "\"}";
        ProcessingException surrogate = CaptureMaterialFailure(loneSurrogate);
        AssertEqual("编码 JSON 文本", surrogate.Stage, "lone UTF-16 surrogate stage");
        AssertContains("UTF-16", surrogate.Message, "lone surrogate message");

        ProcessingException escapedSurrogate = CaptureMaterialFailure("{\"a\":\"\\uD800\"}");
        AssertEqual("解析 JSON 文本", escapedSurrogate.Stage, "escaped lone surrogate is a parse-processing failure");
        AssertContains("Unicode", escapedSurrogate.Message, "escaped lone surrogate message is explicit");
    }
}
