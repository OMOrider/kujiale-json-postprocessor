using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.Tests;

internal static partial class Program
{
    private sealed class MaterialSampleFailure : Exception
    {
        public string Code { get; }
        public MaterialSampleFailure(string code) : base(code) { Code = code; }
    }

    private sealed class MaterialStringChange
    {
        public int ParentArrayId { get; init; }
        public int Index { get; init; }
        public string OldValue { get; init; } = "";
        public string NewValue { get; init; } = "";
        public string AfterValue { get; init; } = "";
    }

    private static void ExpectMaterialSample(bool condition, string code)
    {
        if (!condition) throw new MaterialSampleFailure(code);
    }

    /// <summary>
    /// Repo-external sample replay. Stdout has counts only; no material values, customer names, or paths.
    /// Does not run the normal suite or alter the public/private registration counts.
    /// </summary>
    private static int RunMaterialSampleVerification(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length != 3)
        {
            Console.Error.WriteLine("MATERIAL SAMPLE FAIL: usage --material-sample <before> <after>");
            return 1;
        }

        try
        {
            var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            byte[] beforeBytes = File.ReadAllBytes(args[1]);
            byte[] afterBytes = File.ReadAllBytes(args[2]);
            string beforeText = strictUtf8.GetString(beforeBytes);
            _ = strictUtf8.GetString(afterBytes);

            MaterialTextProcessResult result = MaterialTextProcessor.Process(beforeText);
            ExpectMaterialSample(result.ModifiedGroupCount == 7 && result.ModifiedStringCount == 21, "expected-groups-7-strings-21");
            ExpectMaterialSample(result.Patches.Count == 21, "expected-21-internal-patches");
            ValidateMaterialSamplePatches(beforeBytes, result);

            byte[] outputBytes = strictUtf8.GetBytes(result.OutputText);
            byte[] rebuilt = RebuildMaterialSampleOutput(beforeBytes, result.Patches);
            ExpectMaterialSample(outputBytes.AsSpan().SequenceEqual(rebuilt), "independent-rebuild-differs-from-output");

            var jsonOptions = new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 256
            };
            using JsonDocument beforeDoc = JsonDocument.Parse(StripUtf8Bom(beforeBytes), jsonOptions);
            using JsonDocument outputDoc = JsonDocument.Parse(StripUtf8Bom(outputBytes), jsonOptions);
            using JsonDocument afterDoc = JsonDocument.Parse(StripUtf8Bom(afterBytes), jsonOptions);

            var changes = new List<MaterialStringChange>();
            int nextArrayId = 0;
            CompareMaterialSampleJson(beforeDoc.RootElement, outputDoc.RootElement, afterDoc.RootElement, -1, -1, changes, ref nextArrayId);
            ValidateMaterialSampleChanges(changes, result);

            MaterialTextProcessResult second = MaterialTextProcessor.Process(result.OutputText);
            ExpectMaterialSample(second.ModifiedGroupCount == 0 && second.ModifiedStringCount == 0, "second-pass-not-no-op");
            ExpectMaterialSample(string.Equals(second.OutputText, result.OutputText, StringComparison.Ordinal), "second-pass-not-byte-identical");
            ExpectMaterialSample(strictUtf8.GetBytes(second.OutputText).AsSpan().SequenceEqual(outputBytes), "second-pass-encoding-differs");

            Console.WriteLine("MATERIAL SAMPLE PASS: groups=7 strings=21");
            return 0;
        }
        catch (MaterialSampleFailure ex)
        {
            Console.Error.WriteLine("MATERIAL SAMPLE FAIL: " + ex.Code);
            return 1;
        }
        catch (Exception ex)
        {
            // Never print exception text in this mode: sample paths/values must not leak into logs.
            Console.Error.WriteLine("MATERIAL SAMPLE FAIL: " + ex.GetType().Name);
            return 1;
        }
    }

    private static ReadOnlyMemory<byte> StripUtf8Bom(byte[] bytes)
    {
        return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF
            ? bytes.AsMemory(3)
            : bytes;
    }

    private static void ValidateMaterialSamplePatches(byte[] beforeBytes, MaterialTextProcessResult result)
    {
        ExpectMaterialSample(result.Patches.Count == 21, "patch-count-not-21");
        int previousEnd = 0;
        foreach (MaterialTextPatch patch in result.Patches.OrderBy(p => p.StartByte))
        {
            ExpectMaterialSample(patch.StartByte >= previousEnd && patch.EndByte > patch.StartByte && patch.EndByte <= beforeBytes.Length, "patch-range-invalid-or-overlap");
            string? decoded;
            try
            {
                decoded = JsonSerializer.Deserialize<string>(beforeBytes.AsSpan(patch.StartByte, patch.EndByte - patch.StartByte));
            }
            catch (JsonException)
            {
                throw new MaterialSampleFailure("patch-range-not-a-json-string");
            }
            ExpectMaterialSample(string.Equals(decoded, patch.OldValue, StringComparison.Ordinal), "patch-old-value-mismatch");
            previousEnd = patch.EndByte;
        }

        for (int groupIndex = 0; groupIndex < 7; groupIndex++)
        {
            MaterialTextPatch[] group = result.Patches
                .Where(p => p.GroupIndex == groupIndex)
                .OrderBy(p => p.Slot)
                .ToArray();
            ExpectMaterialSample(group.Length == 3, "patch-group-needs-three-slots");
            ExpectMaterialSample(group[0].Slot == 0 && group[1].Slot == 1 && group[2].Slot == 2, "patch-slot-order");
            string[] oldValues = group.Select(p => p.OldValue).ToArray();
            string[] expected = MaterialSampleExpectedReplacement(oldValues, "patch-old-triple-invalid");
            for (int slot = 0; slot < 3; slot++)
                ExpectMaterialSample(string.Equals(group[slot].NewValue, expected[slot], StringComparison.Ordinal), "patch-new-value-violates-rule");
        }
    }

    private static string[] MaterialSampleExpectedReplacement(string[] oldValues, string code)
    {
        ExpectMaterialSample(oldValues.Length == 3, code);
        ExpectMaterialSample(oldValues[0].Length > 0 && oldValues[2].Length == 0, code);
        int separator = oldValues[1].IndexOf('_');
        ExpectMaterialSample(separator > 0 && separator < oldValues[1].Length - 1, code);
        string brand = oldValues[1][..separator];
        string series = oldValues[1][(separator + 1)..];
        ExpectMaterialSample(brand.Length > 0 && series.Length > 0, code);
        return new[] { brand + "/" + series, brand, series };
    }

    private static byte[] RebuildMaterialSampleOutput(byte[] input, IReadOnlyList<MaterialTextPatch> reportedPatches)
    {
        MaterialTextPatch[] ordered = reportedPatches.OrderBy(p => p.StartByte).ToArray();
        var serializerOptions = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using var rebuilt = new MemoryStream(input.Length + 256);
        int inputCursor = 0;
        foreach (MaterialTextPatch patch in ordered)
        {
            ExpectMaterialSample(patch.StartByte >= inputCursor && patch.EndByte > patch.StartByte && patch.EndByte <= input.Length, "rebuild-range-invalid");
            rebuilt.Write(input, inputCursor, patch.StartByte - inputCursor);
            byte[] literal = JsonSerializer.SerializeToUtf8Bytes(patch.NewValue, serializerOptions);
            rebuilt.Write(literal, 0, literal.Length);
            inputCursor = patch.EndByte;
        }
        rebuilt.Write(input, inputCursor, input.Length - inputCursor);
        return rebuilt.ToArray();
    }

    private static void CompareMaterialSampleJson(
        JsonElement before,
        JsonElement output,
        JsonElement after,
        int parentArrayId,
        int indexInParentArray,
        List<MaterialStringChange> changes,
        ref int nextArrayId)
    {
        ExpectMaterialSample(before.ValueKind == output.ValueKind && output.ValueKind == after.ValueKind, "json-kind-or-structure-differs");
        switch (before.ValueKind)
        {
            case JsonValueKind.Object:
            {
                JsonProperty[] beforeProps = before.EnumerateObject().ToArray();
                JsonProperty[] outputProps = output.EnumerateObject().ToArray();
                JsonProperty[] afterProps = after.EnumerateObject().ToArray();
                ExpectMaterialSample(beforeProps.Length == outputProps.Length && outputProps.Length == afterProps.Length, "object-property-count-differs");
                for (int i = 0; i < beforeProps.Length; i++)
                {
                    ExpectMaterialSample(beforeProps[i].Name == outputProps[i].Name && outputProps[i].Name == afterProps[i].Name, "object-property-name-or-order-differs");
                    CompareMaterialSampleJson(beforeProps[i].Value, outputProps[i].Value, afterProps[i].Value, -1, -1, changes, ref nextArrayId);
                }
                break;
            }
            case JsonValueKind.Array:
            {
                int beforeLength = before.GetArrayLength();
                ExpectMaterialSample(beforeLength == output.GetArrayLength() && output.GetArrayLength() == after.GetArrayLength(), "array-length-differs");
                int arrayId = nextArrayId++;
                for (int i = 0; i < beforeLength; i++)
                {
                    CompareMaterialSampleJson(before[i], output[i], after[i], arrayId, i, changes, ref nextArrayId);
                }
                break;
            }
            case JsonValueKind.String:
            {
                string beforeValue = before.GetString() ?? "";
                string outputValue = output.GetString() ?? "";
                string afterValue = after.GetString() ?? "";
                if (string.Equals(beforeValue, outputValue, StringComparison.Ordinal))
                {
                    ExpectMaterialSample(string.Equals(afterValue, beforeValue, StringComparison.Ordinal), "after-unrelated-string-diff");
                    ExpectMaterialSample(string.Equals(before.GetRawText(), output.GetRawText(), StringComparison.Ordinal), "unchanged-string-token-raw-diff");
                }
                else
                {
                    ExpectMaterialSample(string.Equals(outputValue, afterValue, StringComparison.Ordinal), "changed-output-string-differs-from-after");
                    changes.Add(new MaterialStringChange
                    {
                        ParentArrayId = parentArrayId,
                        Index = indexInParentArray,
                        OldValue = beforeValue,
                        NewValue = outputValue,
                        AfterValue = afterValue
                    });
                }
                break;
            }
            case JsonValueKind.Number:
                // Extra renumbering/coordinate changes in the after sample are intentionally ignored and never copied.
                ExpectMaterialSample(string.Equals(before.GetRawText(), output.GetRawText(), StringComparison.Ordinal), "numeric-token-raw-diff");
                break;
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
                ExpectMaterialSample(string.Equals(before.GetRawText(), output.GetRawText(), StringComparison.Ordinal), "other-token-raw-diff");
                ExpectMaterialSample(string.Equals(after.GetRawText(), before.GetRawText(), StringComparison.Ordinal), "after-other-token-diff");
                break;
            default:
                throw new MaterialSampleFailure("unsupported-json-value-kind");
        }
    }

    private static void ValidateMaterialSampleChanges(List<MaterialStringChange> changes, MaterialTextProcessResult result)
    {
        ExpectMaterialSample(changes.Count == 21, "changed-string-count-not-21");
        var byArray = changes.GroupBy(c => c.ParentArrayId).ToArray();
        ExpectMaterialSample(byArray.All(g => g.Key >= 0), "changed-string-not-inside-array");
        int changedGroupCount = 0;
        foreach (var arrayGroup in byArray)
        {
            MaterialStringChange[] ordered = arrayGroup.OrderBy(c => c.Index).ToArray();
            ExpectMaterialSample(ordered.Length % 3 == 0, "changed-string-count-not-divisible-by-three");
            for (int offset = 0; offset < ordered.Length; offset += 3)
            {
                MaterialStringChange[] triple = ordered.Skip(offset).Take(3).ToArray();
                ExpectMaterialSample(triple[1].Index == triple[0].Index + 1 && triple[2].Index == triple[0].Index + 2, "changed-group-slots-not-consecutive");
                string[] expected = MaterialSampleExpectedReplacement(triple.Select(c => c.OldValue).ToArray(), "changed-old-triple-invalid");
                for (int slot = 0; slot < 3; slot++)
                {
                    ExpectMaterialSample(string.Equals(triple[slot].NewValue, expected[slot], StringComparison.Ordinal), "changed-output-violates-rule");
                    ExpectMaterialSample(string.Equals(triple[slot].AfterValue, expected[slot], StringComparison.Ordinal), "after-target-value-violates-rule");
                }
                changedGroupCount++;
            }
        }
        ExpectMaterialSample(changedGroupCount == 7, "changed-groups-not-seven");

        string[] patchOld = result.Patches.Select(p => p.OldValue).OrderBy(v => v, StringComparer.Ordinal).ToArray();
        string[] outputOld = changes.Select(c => c.OldValue).OrderBy(v => v, StringComparer.Ordinal).ToArray();
        string[] patchNew = result.Patches.Select(p => p.NewValue).OrderBy(v => v, StringComparer.Ordinal).ToArray();
        string[] outputNew = changes.Select(c => c.NewValue).OrderBy(v => v, StringComparer.Ordinal).ToArray();
        ExpectMaterialSample(patchOld.SequenceEqual(outputOld, StringComparer.Ordinal), "patch-old-values-differ-from-tree-diff");
        ExpectMaterialSample(patchNew.SequenceEqual(outputNew, StringComparer.Ordinal), "patch-new-values-differ-from-tree-diff");
    }
}
