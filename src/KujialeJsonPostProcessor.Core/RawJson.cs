using System.Text;
using System.Text.Json;

namespace KujialeJsonPostProcessor.Core;

/// <summary>保留原始 UTF-8 字节位置的只读 JSON 语法树。仅用于校验、读取和定位，从不整体回写。</summary>
public abstract class RawJsonNode
{
    public int Start { get; internal set; }
    public int End { get; internal set; }
    public abstract string Kind { get; }
}

public sealed class RawJsonObject : RawJsonNode
{
    private readonly Dictionary<string, RawJsonNode> _properties = new(StringComparer.Ordinal);
    private readonly List<KeyValuePair<string, RawJsonNode>> _allProperties = new();
    internal void Set(string name, RawJsonNode value)
    {
        _properties[name] = value;
        // v1.6 文本材质扫描必须看到重复属性名的每一个值；旧调用方仍用 Properties 的最后值语义。
        _allProperties.Add(new KeyValuePair<string, RawJsonNode>(name, value));
    }
    public RawJsonNode? Get(string name) => _properties.TryGetValue(name, out var value) ? value : null;
    public IEnumerable<KeyValuePair<string, RawJsonNode>> Properties => _properties;
    /// <summary>按 JSON 原文顺序列出对象的每一个属性值（包括重复属性名），只读。</summary>
    public IReadOnlyList<KeyValuePair<string, RawJsonNode>> AllProperties => _allProperties;
    public override string Kind => "object";
}

public sealed class RawJsonArray : RawJsonNode
{
    public List<RawJsonNode> Items { get; } = new();
    public override string Kind => "array";
}

public sealed class RawJsonString : RawJsonNode
{
    public RawJsonString(string value) { Value = value; }
    public string Value { get; }
    public override string Kind => "string";
}

public sealed class RawJsonNumber : RawJsonNode
{
    public RawJsonNumber(string raw) { Raw = raw; }
    public string Raw { get; }
    public override string Kind => "number";
}

public sealed class RawJsonBoolean : RawJsonNode
{
    public RawJsonBoolean(bool value) { Value = value; }
    public bool Value { get; }
    public override string Kind => "boolean";
}

public sealed class RawJsonNull : RawJsonNode
{
    public override string Kind => "null";
}

/// <summary>
/// 用框架的 Utf8JsonReader 做严格 JSON 校验，并同时记录每个字符串值的原始字节区间。
/// 节点 Start/End 是相对于传入字节数组的 UTF-8 字节偏移，End 为排他边界。
/// </summary>
public static class RawJsonParser
{
    public static RawJsonNode Parse(byte[] utf8)
    {
        ArgumentNullException.ThrowIfNull(utf8);
        int baseOffset = 0;
        ReadOnlySpan<byte> span = utf8;
        if (utf8.Length >= 3 && utf8[0] == 0xEF && utf8[1] == 0xBB && utf8[2] == 0xBF)
        {
            baseOffset = 3;
            span = utf8.AsSpan(3);
        }
        if (span.IsEmpty)
            throw new InvalidDataException("输入文件为空，不是有效的 JSON。");

        var options = new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Disallow,
            AllowTrailingCommas = false,
            MaxDepth = 256
        };
        var reader = new Utf8JsonReader(span, options);
        RawJsonNode? root = null;
        var stack = new Stack<RawJsonNode>();
        string? pendingName = null;

        void Attach(RawJsonNode node)
        {
            if (stack.Count == 0)
            {
                if (root is not null) throw new JsonException("JSON 存在多个根值。");
                root = node;
                return;
            }
            if (stack.Peek() is RawJsonObject obj)
            {
                if (pendingName is null) throw new JsonException("对象属性缺少名称。");
                obj.Set(pendingName, node);
                pendingName = null;
            }
            else if (stack.Peek() is RawJsonArray arr)
            {
                arr.Items.Add(node);
            }
            else
            {
                throw new JsonException("JSON 容器状态异常。");
            }
        }

        while (reader.Read())
        {
            long relStartLong = reader.TokenStartIndex;
            if (relStartLong < 0 || relStartLong > span.Length || relStartLong > int.MaxValue - baseOffset)
                throw new JsonException("JSON 节点偏移量超出支持范围。");
            int relStart = (int)relStartLong;
            int start = baseOffset + relStart;

            switch (reader.TokenType)
            {
                case JsonTokenType.PropertyName:
                    pendingName = reader.GetString() ?? throw new JsonException("JSON 属性名为空。");
                    break;
                case JsonTokenType.StartObject:
                {
                    var node = new RawJsonObject { Start = start };
                    Attach(node);
                    stack.Push(node);
                    break;
                }
                case JsonTokenType.StartArray:
                {
                    var node = new RawJsonArray { Start = start };
                    Attach(node);
                    stack.Push(node);
                    break;
                }
                case JsonTokenType.EndObject:
                case JsonTokenType.EndArray:
                    if (stack.Count == 0) throw new JsonException("JSON 容器结束标记不匹配。");
                    var closed = stack.Pop();
                    closed.End = start + 1;
                    break;
                case JsonTokenType.String:
                {
                    int relEnd = FindJsonStringEnd(span, relStart);
                    var node = new RawJsonString(reader.GetString() ?? string.Empty)
                    {
                        Start = start,
                        End = baseOffset + relEnd
                    };
                    Attach(node);
                    break;
                }
                case JsonTokenType.Number:
                {
                    var node = new RawJsonNumber(Encoding.UTF8.GetString(reader.ValueSpan))
                    {
                        Start = start,
                        End = start + reader.ValueSpan.Length
                    };
                    Attach(node);
                    break;
                }
                case JsonTokenType.True:
                {
                    var node = new RawJsonBoolean(true) { Start = start, End = start + 4 };
                    Attach(node);
                    break;
                }
                case JsonTokenType.False:
                {
                    var node = new RawJsonBoolean(false) { Start = start, End = start + 5 };
                    Attach(node);
                    break;
                }
                case JsonTokenType.Null:
                {
                    var node = new RawJsonNull { Start = start, End = start + 4 };
                    Attach(node);
                    break;
                }
                default:
                    throw new JsonException($"不支持的 JSON 标记类型：{reader.TokenType}。");
            }
        }

        if (root is null) throw new InvalidDataException("输入文件为空，不是有效的 JSON。");
        if (stack.Count != 0) throw new JsonException("JSON 容器未完整闭合。");
        return root;
    }

    private static int FindJsonStringEnd(ReadOnlySpan<byte> span, int quoteStart)
    {
        int i = quoteStart + 1;
        while (i < span.Length)
        {
            byte b = span[i];
            if (b == (byte)'"') return i + 1;
            if (b == (byte)'\\')
            {
                i += 2; // 跳过转义引号或转义反斜杠
                continue;
            }
            i++;
        }
        throw new JsonException("JSON 字符串缺少结束引号。");
    }
}
