using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace KujialeJsonPostProcessor.Core;

/// <summary>文本材质修正的纯内存结果；不包含任何文件路径或写盘状态。</summary>
public sealed class MaterialTextProcessResult
{
    public string OutputText { get; init; } = "";
    public int ModifiedGroupCount { get; init; }
    public int ModifiedStringCount => ModifiedGroupCount * 3;
    public bool Changed => ModifiedGroupCount > 0;
    internal IReadOnlyList<MaterialTextPatch> Patches { get; init; } = Array.Empty<MaterialTextPatch>();
}

/// <summary>一处已计划替换的材质字面量范围（UTF-8 字节，End 排他）。仅用于内部复核与测试。</summary>
internal sealed class MaterialTextPatch
{
    public int GroupIndex { get; init; }
    public int Slot { get; init; }
    public int StartByte { get; init; }
    public int EndByte { get; init; }
    public string OldValue { get; init; } = "";
    public string NewValue { get; init; } = "";
}

/// <summary>
/// 粘贴 JSON 文本的材质字段修正。严格解析 JSON，只在内存中替换已确认的连续字符串三元组：
/// [旧基材, 品牌_花色, 空串] → [品牌/花色, 品牌, 花色]。其余原始字节原样保留。
/// 本类不读写文件，也不操作剪贴板。
/// </summary>
public static class MaterialTextProcessor
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly JsonSerializerOptions StringLiteralOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>处理任意合法 JSON 文本；任何严格校验失败都会抛 <see cref="ProcessingException"/>，不返回部分结果。</summary>
    public static MaterialTextProcessResult Process(string input)
    {
        ArgumentNullException.ThrowIfNull(input);

        byte[] inputBytes;
        try
        {
            inputBytes = StrictUtf8.GetBytes(input);
        }
        catch (EncoderFallbackException ex)
        {
            throw new ProcessingException("编码 JSON 文本",
                "输入文本包含无法按严格 UTF-8 编码的孤立 UTF-16 代理字符，未生成处理结果。", innerException: ex);
        }

        RawJsonNode root = ParseStrict(inputBytes);
        var groups = FindGroups(root);
        if (groups.Count == 0)
            return new MaterialTextProcessResult { OutputText = input };

        var patches = new List<MaterialTextPatch>(groups.Count * 3);
        for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
        {
            var group = groups[groupIndex];
            string display = group.Brand + "/" + group.Series;
            AddPatch(patches, groupIndex, 0, group.First, display);
            AddPatch(patches, groupIndex, 1, group.Second, group.Brand);
            AddPatch(patches, groupIndex, 2, group.Third, group.Series);
        }

        byte[] outputBytes = BuildPatchedBytes(inputBytes, patches);
        string output;
        try
        {
            output = StrictUtf8.GetString(outputBytes);
        }
        catch (DecoderFallbackException ex)
        {
            throw new ProcessingException("复核输出文本", "生成结果不是有效的严格 UTF-8 文本，已停止且未返回部分结果。", innerException: ex);
        }

        RawJsonNode outputRoot = ParseStrict(outputBytes, "复核输出文本");
        if (FindGroups(outputRoot).Count != 0)
            throw new ProcessingException("复核输出文本", "复核发现仍有可修正的旧材质三元组，已停止且未返回部分结果。");

        return new MaterialTextProcessResult
        {
            OutputText = output,
            ModifiedGroupCount = groups.Count,
            Patches = patches
        };
    }

    private static RawJsonNode ParseStrict(byte[] utf8, string stage = "解析 JSON 文本")
    {
        try
        {
            return RawJsonParser.Parse(utf8);
        }
        catch (InvalidDataException ex)
        {
            throw new ProcessingException(stage, ex.Message, innerException: ex);
        }
        catch (JsonException ex)
        {
            string location = ex.LineNumber.HasValue
                ? $"（第 {ex.LineNumber.Value + 1} 行，第 {ex.BytePositionInLine.GetValueOrDefault() + 1} 列）"
                : "";
            throw new ProcessingException(stage, "JSON 语法无效" + location + "：" + ex.Message, innerException: ex);
        }
        catch (InvalidOperationException ex)
        {
            // Utf8JsonReader.GetString 会拒绝例如 lone surrogate 的 \uD800 转义。
            throw new ProcessingException(stage, "JSON 文本包含无效的 Unicode 字符串转义或编码，未生成处理结果。", innerException: ex);
        }
    }

    private static List<MaterialGroup> FindGroups(RawJsonNode root)
    {
        var groups = new List<MaterialGroup>();
        var pending = new Stack<RawJsonNode>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            RawJsonNode node = pending.Pop();
            if (node is RawJsonObject obj)
            {
                // 属性名不是候选；只扫描对象值，再递归进入子容器。
                foreach (var property in obj.AllProperties)
                    pending.Push(property.Value);
                continue;
            }
            if (node is not RawJsonArray array)
                continue;

            // 同一数组内从左到右检查连续三项；命中后跳过这三项，避免重叠。
            for (int i = 0; i + 2 < array.Items.Count;)
            {
                if (array.Items[i] is RawJsonString first
                    && array.Items[i + 1] is RawJsonString second
                    && array.Items[i + 2] is RawJsonString third
                    && TryCreateGroup(first, second, third, out var group))
                {
                    groups.Add(group);
                    i += 3;
                }
                else
                {
                    i++;
                }
            }

            // 子数组或子对象中的材质三元组同样处理（例如数组套数组）。
            foreach (RawJsonNode item in array.Items)
            {
                if (item is RawJsonArray || item is RawJsonObject)
                    pending.Push(item);
            }
        }

        groups.Sort((left, right) => left.First.Start.CompareTo(right.First.Start));
        return groups;
    }

    private static bool TryCreateGroup(RawJsonString first, RawJsonString second, RawJsonString third, out MaterialGroup group)
    {
        group = null!;
        if (first.Value.Length == 0 || third.Value.Length != 0)
            return false;

        int separator = second.Value.IndexOf('_');
        if (separator <= 0 || separator >= second.Value.Length - 1)
            return false;

        string brand = second.Value[..separator];
        string series = second.Value[(separator + 1)..];
        // 合同只要求按非空长度可拆；不能额外把仅空白的品牌/花色当作非目标。
        if (brand.Length == 0 || series.Length == 0)
            return false;

        group = new MaterialGroup(first, second, third, brand, series);
        return true;
    }

    private static void AddPatch(List<MaterialTextPatch> patches, int groupIndex, int slot, RawJsonString source, string newValue)
    {
        patches.Add(new MaterialTextPatch
        {
            GroupIndex = groupIndex,
            Slot = slot,
            StartByte = source.Start,
            EndByte = source.End,
            OldValue = source.Value,
            NewValue = newValue
        });
    }

    private static byte[] BuildPatchedBytes(byte[] input, List<MaterialTextPatch> patches)
    {
        patches.Sort((left, right) => left.StartByte.CompareTo(right.StartByte));
        var literals = new List<(MaterialTextPatch Patch, byte[] Literal)>(patches.Count);
        long outputLength = input.Length;
        int previousEnd = 0;

        foreach (MaterialTextPatch patch in patches)
        {
            if (patch.StartByte < 0 || patch.EndByte > input.Length || patch.StartByte >= patch.EndByte)
                throw new ProcessingException("复核材质字段计划", "材质字段的原始字节区间无效，已停止。");
            if (patch.StartByte < previousEnd)
                throw new ProcessingException("复核材质字段计划", "材质字段的替换区间发生重叠，已停止。");

            // 复核计划中的旧值确实来自已严格解析的原始字面量区间。
            try
            {
                string? decoded = JsonSerializer.Deserialize<string>(input.AsSpan(patch.StartByte, patch.EndByte - patch.StartByte));
                if (!string.Equals(decoded, patch.OldValue, StringComparison.Ordinal))
                    throw new ProcessingException("复核材质字段计划", "原始材质字段的字节区间与旧值不一致，已停止。");
            }
            catch (JsonException ex)
            {
                throw new ProcessingException("复核材质字段计划", "无法复核原始 JSON 材质字段，已停止。", innerException: ex);
            }

            byte[] literal = StrictUtf8.GetBytes(SerializeString(patch.NewValue));
            literals.Add((patch, literal));
            outputLength += literal.Length - (patch.EndByte - patch.StartByte);
            previousEnd = patch.EndByte;
        }

        if (outputLength > int.MaxValue)
            throw new ProcessingException("生成修正文本", "生成结果超出可支持的文本大小，未返回部分结果。");

        byte[] output = new byte[(int)outputLength];
        int sourceCursor = 0;
        int targetCursor = 0;
        foreach (var (patch, literal) in literals)
        {
            int unchanged = patch.StartByte - sourceCursor;
            Buffer.BlockCopy(input, sourceCursor, output, targetCursor, unchanged);
            targetCursor += unchanged;
            Buffer.BlockCopy(literal, 0, output, targetCursor, literal.Length);
            targetCursor += literal.Length;
            sourceCursor = patch.EndByte;
        }
        Buffer.BlockCopy(input, sourceCursor, output, targetCursor, input.Length - sourceCursor);
        return output;
    }

    private static string SerializeString(string value) => JsonSerializer.Serialize(value, StringLiteralOptions);

    private sealed class MaterialGroup
    {
        public MaterialGroup(RawJsonString first, RawJsonString second, RawJsonString third, string brand, string series)
        {
            First = first;
            Second = second;
            Third = third;
            Brand = brand;
            Series = series;
        }

        public RawJsonString First { get; }
        public RawJsonString Second { get; }
        public RawJsonString Third { get; }
        public string Brand { get; }
        public string Series { get; }
    }
}
