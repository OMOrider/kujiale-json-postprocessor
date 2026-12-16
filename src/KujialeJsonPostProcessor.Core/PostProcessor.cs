using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace KujialeJsonPostProcessor.Core;

/// <summary>
/// 门板 KMFX 后处理核心：严格分析、只改目标 modelName 的原文区间、临时文件回读复核后原子提交。
/// 不依赖界面，方便自动化验收。
/// </summary>
public static class JsonPostProcessor
{
    public const string OutputPrefix = "后处理-";

    public static string BuildOutputPath(string inputPath)
    {
        if (string.IsNullOrWhiteSpace(inputPath))
            throw new ArgumentException("输入路径为空。", nameof(inputPath));
        string fullInput = Path.GetFullPath(inputPath);
        string? directory = Path.GetDirectoryName(fullInput);
        string fileName = Path.GetFileName(fullInput);
        if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(fileName))
            throw new ArgumentException("输入路径无效。", nameof(inputPath));
        return Path.Combine(directory, OutputPrefix + fileName);
    }

    /// <summary>BR-05：去首尾空白后须为有限十进制数、整数值、范围 0..4。输出整数。</summary>
    public static bool TryNormalizeKmfValue(string? text, out int value)
    {
        value = 0;
        if (text is null) return false;
        string s = text.Trim();
        if (s.Length == 0) return false;
        // .NET 的 decimal 只能是有限数；NaN/Infinity 会直接解析失败。
        const NumberStyles styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint |
                                    NumberStyles.AllowExponent | NumberStyles.AllowLeadingWhite |
                                    NumberStyles.AllowTrailingWhite;
        if (!decimal.TryParse(s, styles, CultureInfo.InvariantCulture, out decimal number)) return false;
        if (number < 0m || number > 4m) return false;
        if (number != decimal.Truncate(number)) return false;
        value = (int)number;
        return true;
    }

    public static string MapModelName(int kmfx)
    {
        return kmfx switch
        {
            0 => "左开门板",
            1 => "右开门板",
            2 => "上开门板",
            3 => "下开门板",
            4 => "平板门",
            _ => throw new ArgumentOutOfRangeException(nameof(kmfx), kmfx, "KMFX 必须在 0～4 范围内。")
        };
    }

    /// <summary>
    /// 第二步“修改门板名称”：读取 → 校验/生成计划 → 内存定点改写 → 临时文件 → 回读复核 → 原子提交。
    /// 任何异常都发生在提交前或提交失败，原有输入与旧目标不被触碰；成功提交后才返回结果。
    /// 若提供 <paramref name="expectedInputSha256"/>（第一步筛选得到的摘要），原始字节摘要不一致时按失败停止，要求重新筛选。
    /// </summary>
    public static ProcessingResult ProcessFile(string inputPath, Func<DateTime>? clock = null, string? expectedInputSha256 = null)
    {
        if (string.IsNullOrWhiteSpace(inputPath))
            throw new ProcessingException("校验输入路径", "没有选择待处理的 JSON 文件。", filePath: inputPath);

        string fullInput;
        try { fullInput = Path.GetFullPath(inputPath); }
        catch (Exception ex) when (IsIoLike(ex))
        {
            throw new ProcessingException("校验输入路径", "输入文件路径无效：" + ex.Message, filePath: inputPath, innerException: ex);
        }

        string outputPath;
        try { outputPath = BuildOutputPath(fullInput); }
        catch (Exception ex) when (IsIoLike(ex) || ex is ArgumentException or ArgumentOutOfRangeException)
        {
            throw new ProcessingException("校验输出路径", "无法根据输入文件名计算输出路径：" + ex.Message, filePath: fullInput, innerException: ex);
        }

        if (string.Equals(Path.GetFullPath(fullInput), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            throw new ProcessingException("校验输出路径", "输出路径不能与输入路径相同；原文件绝不被修改。", filePath: fullInput);

        byte[] original;
        try { original = File.ReadAllBytes(fullInput); }
        catch (Exception ex) when (IsIoLike(ex))
        {
            throw new ProcessingException("读取输入文件", "无法读取输入文件：" + ex.Message, filePath: fullInput, innerException: ex);
        }

        if (expectedInputSha256 is not null)
        {
            string currentInputSha256 = Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant();
            if (!string.Equals(currentInputSha256, expectedInputSha256, StringComparison.OrdinalIgnoreCase))
                throw new ProcessingException("确认筛选结果",
                    "筛选后输入文件已发生变化。请重新点击“筛选门板”后再修改门板名称；本次未写入任何文件。",
                    filePath: fullInput);
        }

        PlannedResult plan;
        try
        {
            ValidateStrictUtf8(original);
            plan = BuildPlan(original);
        }
        catch (ProcessingException) { throw; }
        catch (Exception ex)
        {
            throw new ProcessingException("解析输入 JSON", "不是有效的 UTF-8 JSON，或文本无法解析：" + ex.Message,
                objectPath: "$", filePath: fullInput, innerException: ex);
        }

        byte[] outputBytes;
        try { outputBytes = BuildPatchedBytes(original, plan); }
        catch (ProcessingException) { throw; }
        catch (Exception ex)
        {
            throw new ProcessingException("生成后处理副本", "无法生成后处理副本：" + ex.Message,
                objectPath: "$", filePath: outputPath, innerException: ex);
        }

        VerifyGeneratedOutput(outputBytes, plan);

        bool overwrote;
        try { overwrote = WriteTempVerifyAndCommit(outputPath, outputBytes, plan); }
        catch (ProcessingException) { throw; }
        catch (Exception ex)
        {
            throw new ProcessingException("写入输出文件", "写入输出文件时发生未预期错误，处理已停止：" + ex.Message,
                filePath: outputPath, innerException: ex);
        }

        DateTime completed = (clock ?? (() => DateTime.Now))();
        var detailTargets = plan.Targets.Select(t => t.Detail).ToList();
        var excluded = plan.Excluded.Select(e => e.Detail).ToList();

        return new ProcessingResult
        {
            InputPath = fullInput,
            OutputPath = outputPath,
            CompletedAt = completed,
            OverwroteExisting = overwrote,
            Summary = MakeSummary(plan),
            Targets = detailTargets,
            Excluded = excluded,
            InputSha256 = Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant(),
            OutputSha256 = Convert.ToHexString(SHA256.HashData(outputBytes)).ToLowerInvariant()
        };
    }

    /// <summary>
    /// 第一步“筛选门板”：只读读取并应用规则，返回目标明细、排除项、计数与输入摘要。
    /// 不改输入、不创建输出、不写临时文件；第二步必须携带本结果的 InputSha256。
    /// </summary>
    public static ScreeningResult ScreenFile(string inputPath, Func<DateTime>? clock = null)
    {
        if (string.IsNullOrWhiteSpace(inputPath))
            throw new ProcessingException("校验输入路径", "没有选择待处理的 JSON 文件。", filePath: inputPath);

        string fullInput;
        try { fullInput = Path.GetFullPath(inputPath); }
        catch (Exception ex) when (IsIoLike(ex))
        {
            throw new ProcessingException("校验输入路径", "输入文件路径无效：" + ex.Message, filePath: inputPath, innerException: ex);
        }

        string outputPath;
        try { outputPath = BuildOutputPath(fullInput); }
        catch (Exception ex) when (IsIoLike(ex) || ex is ArgumentException or ArgumentOutOfRangeException)
        {
            throw new ProcessingException("校验输出路径", "无法根据输入文件名计算输出路径：" + ex.Message, filePath: fullInput, innerException: ex);
        }

        if (string.Equals(Path.GetFullPath(fullInput), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            throw new ProcessingException("校验输出路径", "输出路径不能与输入路径相同；原文件绝不被修改。", filePath: fullInput);

        byte[] original;
        try { original = File.ReadAllBytes(fullInput); }
        catch (Exception ex) when (IsIoLike(ex))
        {
            throw new ProcessingException("读取输入文件", "无法读取输入文件：" + ex.Message, filePath: fullInput, innerException: ex);
        }

        PlannedResult plan;
        try
        {
            ValidateStrictUtf8(original);
            plan = BuildPlan(original);
        }
        catch (ProcessingException) { throw; }
        catch (Exception ex)
        {
            throw new ProcessingException("解析输入 JSON", "不是有效的 UTF-8 JSON，或文本无法解析：" + ex.Message,
                objectPath: "$", filePath: fullInput, innerException: ex);
        }

        return new ScreeningResult
        {
            InputPath = fullInput,
            OutputPath = outputPath,
            ScreenedAt = (clock ?? (() => DateTime.Now))(),
            Summary = MakeSummary(plan),
            Targets = plan.Targets.Select(t => t.Detail).ToList(),
            Excluded = plan.Excluded.Select(e => e.Detail).ToList(),
            InputSha256 = Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant()
        };
    }

    private static void ValidateStrictUtf8(byte[] bytes)
    {
        try { _ = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetCharCount(bytes); }
        catch (DecoderFallbackException ex)
        {
            throw new ProcessingException("解析输入 JSON", "文件不是有效的 UTF-8 编码。", objectPath: "$", innerException: ex);
        }
    }

    private static bool IsIoLike(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException
            or System.Security.SecurityException;

    private static ReportSummary MakeSummary(PlannedResult p) => new()
    {
        ScannedModels = p.ScannedModels,
        QualifiedParents = p.QualifiedParents,
        DirectChildren = p.DirectChildren,
        MatchedCandidates = p.MatchedCandidates,
        ExcludedMiddle = p.ExcludedMiddle,
        FinalTargets = p.FinalTargets,
        Modified = p.Modified,
        AlreadyConforming = p.AlreadyConforming
    };

    /// <summary>分析原始字节，得到规则判断、报告明细和待改写的原文区间。不写磁盘。</summary>
    internal static PlannedResult BuildPlan(byte[] input)
    {
        RawJsonNode rootNode = RawJsonParser.Parse(input);
        if (rootNode is not RawJsonObject root)
            throw new ProcessingException("校验数据结构", "JSON 顶层必须是一个对象。", objectPath: "$");
        if (root.Get("paramModel") is not RawJsonArray paramModel)
            throw new ProcessingException("校验数据结构", "JSON 顶层缺少必需的 paramModel 数组。", objectPath: "$.paramModel");

        var all = new List<ModelNode>();
        for (int i = 0; i < paramModel.Items.Count; i++)
        {
            if (paramModel.Items[i] is not RawJsonObject childObject)
                throw new ProcessingException("校验数据结构", "paramModel 的元素必须是模型对象。", objectPath: $"paramModel[{i}]");
            _ = VisitModel(childObject, $"paramModel[{i}]", all);
        }

        var result = new PlannedResult { ScannedModels = all.Count };

        foreach (var parent in all)
        {
            if (!IsQualifiedParent(parent)) continue;
            result.QualifiedParents++;

            foreach (var child in parent.Children)
            {
                result.DirectChildren++;
                var matches = FindKmfMatches(child);
                if (matches.Count == 0) continue;
                result.MatchedCandidates++;

                if (child.Name.Contains("中间件", StringComparison.Ordinal))
                {
                    result.ExcludedMiddle++;
                    int excludedSeq = result.Excluded.Count + 1;
                    result.Excluded.Add(new PlannedExcluded
                    {
                        Detail = new ExcludedDetail
                        {
                            Sequence = excludedSeq,
                            ParentPath = parent.Path,
                            ParentName = parent.Name,
                            ParentId = parent.Id,
                            ChildPath = child.Path,
                            ChildName = child.Name,
                            ChildId = child.Id,
                            Reason = "modelName 含“中间件”"
                        }
                    });
                    continue; // 排除发生后再校验剩余目标：被排除项的值不参与失败判断
                }

                var validated = ValidateTargetKmf(child, matches);
                int newValue = validated.IntegerValue;
                string newName = MapModelName(newValue);
                bool changed = !string.Equals(child.Name, newName, StringComparison.Ordinal);
                int seq = result.Targets.Count + 1;

                var detail = new TargetDetail
                {
                    Sequence = seq,
                    ParentPath = parent.Path,
                    ParentName = parent.Name,
                    ParentId = parent.Id,
                    ChildPath = child.Path,
                    ChildName = child.Name,
                    ChildId = child.Id,
                    KmfRawValue = validated.RawValue,
                    KmfSource = string.Join(", ", matches.Select(m => m.Location)),
                    KmfIntegerValue = newValue,
                    OriginalModelName = child.Name,
                    NewModelName = newName,
                    Changed = changed,
                    Status = changed ? "已修改" : "名称已符合"
                };

                result.Targets.Add(new PlannedTarget
                {
                    Detail = detail,
                    ModelNameNode = child.ModelNameString,
                    OldModelName = child.Name,
                    NewModelName = newName
                });
                if (changed) result.Modified++;
                else result.AlreadyConforming++;
            }
        }

        result.FinalTargets = result.Targets.Count;
        return result;
    }

    private static ModelNode VisitModel(RawJsonObject obj, string path, List<ModelNode> all)
    {
        string? idForError = (obj.Get("id") as RawJsonString)?.Value;
        if (obj.Get("modelName") is not RawJsonString nameString)
            throw new ProcessingException("校验数据结构", "模型缺少字符串类型的必需字段 modelName。",
                objectPath: path + ".modelName", objectId: idForError);
        if (obj.Get("id") is not RawJsonString idString)
            throw new ProcessingException("校验数据结构", "模型缺少字符串类型的必需字段 id。",
                objectPath: path + ".id", objectId: idForError);

        var node = new ModelNode(obj, path, idString.Value, nameString.Value);
        all.Add(node);

        RawJsonNode? subsNode = obj.Get("subModels");
        if (subsNode is null || subsNode is RawJsonNull) return node;
        if (subsNode is not RawJsonArray subs)
            throw new ProcessingException("校验数据结构", "模型的 subModels 字段不是数组。",
                objectPath: path + ".subModels", objectId: node.Id);

        for (int i = 0; i < subs.Items.Count; i++)
        {
            string childPath = path + $".subModels[{i}]";
            if (subs.Items[i] is not RawJsonObject childObject)
                throw new ProcessingException("校验数据结构", "subModels 的元素必须是模型对象。",
                    objectPath: childPath, objectId: node.Id);
            var child = VisitModel(childObject, childPath, all);
            node.Children.Add(child);
        }
        return node;
    }

    private static bool IsQualifiedParent(ModelNode model)
    {
        if (model.Obj.Get("prodCatId") is not RawJsonNumber category) return false;
        if (!decimal.TryParse(category.Raw, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal cat)) return false;
        if (cat != 498m) return false;

        var parameters = GetOptionalObjectArray(model, "parameters");
        if (parameters is null) return false;
        foreach (var p in parameters)
        {
            if (p.Get("simpleName") is RawJsonString simpleName && simpleName.Value == "KMFX") return true;
        }
        return false;
    }

    /// <summary>父模型 parameters 与子部件两处参数数组均按需读为对象数组；缺失/null 视为空。</summary>
    private static IReadOnlyList<RawJsonObject>? GetOptionalObjectArray(ModelNode model, string fieldName)
    {
        RawJsonNode? node = model.Obj.Get(fieldName);
        if (node is null || node is RawJsonNull) return null;
        if (node is not RawJsonArray arr)
            throw new ProcessingException("校验数据结构", "模型的 " + fieldName + " 字段不是数组。",
                objectPath: model.Path + "." + fieldName, objectId: model.Id);
        var list = new List<RawJsonObject>(arr.Items.Count);
        for (int i = 0; i < arr.Items.Count; i++)
        {
            if (arr.Items[i] is not RawJsonObject item)
                throw new ProcessingException("校验数据结构", fieldName + " 的元素必须是参数对象。",
                    objectPath: model.Path + "." + fieldName + "[" + i + "]", objectId: model.Id);
            list.Add(item);
        }
        return list;
    }

    /// <summary>BR-03 双位置兼容：合并 parameters[] 与 ignoreParameters[] 中 name=="KMFX" 的项。</summary>
    private static List<KmfMatch> FindKmfMatches(ModelNode child)
    {
        var matches = new List<KmfMatch>();
        foreach (string collection in new[] { "parameters", "ignoreParameters" })
        {
            var items = GetOptionalObjectArray(child, collection);
            if (items is null) continue;
            for (int i = 0; i < items.Count; i++)
            {
                RawJsonObject p = items[i];
                if (p.Get("name") is RawJsonString nameString && nameString.Value == "KMFX")
                    matches.Add(new KmfMatch
                    {
                        Collection = collection,
                        Index = i,
                        ParameterObject = p,
                        Location = collection + "[" + i + "].name"
                    });
            }
        }
        return matches;
    }

    private static (int IntegerValue, string RawValue) ValidateTargetKmf(ModelNode child, List<KmfMatch> matches)
    {
        int? normalized = null;
        string? firstRaw = null;

        foreach (var match in matches)
        {
            RawJsonNode? valueNode = match.ParameterObject.Get("value");
            if (valueNode is not RawJsonString valueString)
            {
                string actual = valueNode?.Kind ?? "missing";
                throw new ProcessingException("校验目标 KMFX",
                    $"KMFX 参数缺少字符串 value（实际类型：{actual}），无法决定 modelName。",
                    objectPath: child.Path, objectId: child.Id);
            }

            string raw = valueString.Value;
            if (!TryNormalizeKmfValue(raw, out int integerValue))
            {
                throw new ProcessingException("校验目标 KMFX",
                    "KMFX 值 " + QuoteForMessage(raw) + " 无效：必须是 0～4 范围内的整数值，无法决定 modelName。",
                    objectPath: child.Path, objectId: child.Id);
            }

            if (normalized is null)
            {
                normalized = integerValue;
                firstRaw = raw;
            }
            else if (normalized.Value != integerValue)
            {
                throw new ProcessingException("校验目标 KMFX",
                    "同一目标存在多个 KMFX 值且互相冲突：" + QuoteForMessage(firstRaw ?? "") + " 与 " +
                    QuoteForMessage(raw) + "，无法决定 modelName。",
                    objectPath: child.Path, objectId: child.Id);
            }
        }

        if (normalized is null)
            throw new ProcessingException("校验目标 KMFX", "内部状态异常：目标未找到 KMFX。",
                objectPath: child.Path, objectId: child.Id);
        return (normalized.Value, firstRaw ?? "");
    }

    private static string QuoteForMessage(string raw)
    {
        var sb = new StringBuilder(raw.Length + 2);
        sb.Append('"');
        foreach (char c in raw)
        {
            sb.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\r' => "\\r",
                '\n' => "\\n",
                '\t' => "\\t",
                _ => c.ToString()
            });
        }
        sb.Append('"');
        return sb.ToString();
    }

    /// <summary>按原始字符串值的精确 UTF-8 字节区间拼装新字节。未命中或名称已符合时输出与输入逐字节相同。</summary>
    private static byte[] BuildPatchedBytes(byte[] original, PlannedResult plan)
    {
        var patches = plan.Targets.Where(t => t.Detail.Changed).OrderBy(t => t.ModelNameNode.Start).ToList();
        if (patches.Count == 0) return (byte[])original.Clone();

        using var ms = new MemoryStream(original.Length + 64);
        int cursor = 0;
        foreach (var patch in patches)
        {
            RawJsonString node = patch.ModelNameNode;
            if (node.Start < cursor || node.End < node.Start || node.End > original.Length)
                throw new ProcessingException("生成后处理副本", "内部错误：目标 modelName 的原始字节区间重叠或越界。",
                    objectPath: patch.Detail.ChildPath, objectId: patch.Detail.ChildId);
            if (!string.Equals(node.Value, patch.OldModelName, StringComparison.Ordinal))
                throw new ProcessingException("生成后处理副本", "内部错误：modelName 原文与解析值不一致。",
                    objectPath: patch.Detail.ChildPath, objectId: patch.Detail.ChildId);

            ms.Write(original, cursor, node.Start - cursor);
            byte[] replacement = Encoding.UTF8.GetBytes("\"" + patch.NewModelName + "\"");
            ms.Write(replacement, 0, replacement.Length);
            cursor = node.End;
        }
        ms.Write(original, cursor, original.Length - cursor);
        return ms.ToArray();
    }

    /// <summary>重新解析生成的完整字节并再次应用规则：目标数、取值和落位须一致，所有目标均已成为映射名称。</summary>
    private static void VerifyGeneratedOutput(byte[] generated, PlannedResult originalPlan)
    {
        PlannedResult after;
        try { after = BuildPlan(generated); }
        catch (ProcessingException ex)
        {
            throw new ProcessingException("复核输出副本", "生成的副本无法重新解析或规则复核失败：" + ex.Message,
                objectPath: ex.ObjectPath, objectId: ex.ObjectId, innerException: ex);
        }
        catch (Exception ex)
        {
            throw new ProcessingException("复核输出副本", "生成的副本重新解析失败：" + ex.Message, innerException: ex);
        }

        ReportSummary a = MakeSummary(after), b = MakeSummary(originalPlan);
        if (a.ScannedModels != b.ScannedModels || a.QualifiedParents != b.QualifiedParents ||
            a.DirectChildren != b.DirectChildren || a.MatchedCandidates != b.MatchedCandidates ||
            a.ExcludedMiddle != b.ExcludedMiddle || a.FinalTargets != b.FinalTargets ||
            a.Modified != 0 || a.AlreadyConforming != b.FinalTargets)
            throw new ProcessingException("复核输出副本", "生成的副本未通过计数/名称已符合复核，处理已停止。");

        if (after.Targets.Count != originalPlan.Targets.Count)
            throw new ProcessingException("复核输出副本", "生成的副本目标数量不一致，处理已停止。");

        for (int i = 0; i < originalPlan.Targets.Count; i++)
        {
            var p = originalPlan.Targets[i];
            var actual = after.Targets[i].Detail;
            if (actual.ChildId != p.Detail.ChildId || actual.ChildPath != p.Detail.ChildPath ||
                actual.ParentId != p.Detail.ParentId || actual.NewModelName != p.NewModelName ||
                actual.OriginalModelName != p.NewModelName || actual.Changed ||
                actual.KmfIntegerValue != p.Detail.KmfIntegerValue)
                throw new ProcessingException("复核输出副本", "生成的副本目标明细复核不一致，处理已停止。",
                    objectPath: p.Detail.ChildPath, objectId: p.Detail.ChildId);
        }
    }

    private static bool WriteTempVerifyAndCommit(string outputPath, byte[] outputBytes, PlannedResult originalPlan)
    {
        string? directory = Path.GetDirectoryName(outputPath);
        if (string.IsNullOrEmpty(directory))
            throw new ProcessingException("写入临时文件", "无法确定输出目录。", filePath: outputPath);
        string tempPath = Path.Combine(directory, ".酷家乐JSON后处理-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool committed = false;
        bool overwrote = false;
        try
        {
            try
            {
                using var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough);
                fs.Write(outputBytes, 0, outputBytes.Length);
                fs.Flush(flushToDisk: true);
            }
            catch (Exception ex) when (IsIoLike(ex))
            {
                throw new ProcessingException("写入临时文件",
                    "无法在输出目录写入临时文件：可能没有写入权限或磁盘不可用。" + ex.Message, filePath: outputPath, innerException: ex);
            }

            byte[] readBack;
            try { readBack = File.ReadAllBytes(tempPath); }
            catch (Exception ex) when (IsIoLike(ex))
            {
                throw new ProcessingException("复核输出副本", "无法回读已写入的临时文件：" + ex.Message, filePath: outputPath, innerException: ex);
            }
            if (!readBack.AsSpan().SequenceEqual(outputBytes))
                throw new ProcessingException("复核输出副本", "临时文件回读的字节与预期副本不一致，处理已停止。", filePath: outputPath);

            VerifyGeneratedOutput(readBack, originalPlan);

            bool existed = File.Exists(outputPath);
            try { File.Move(tempPath, outputPath, overwrite: true); }
            catch (Exception ex) when (IsIoLike(ex))
            {
                throw new ProcessingException("提交输出文件",
                    "无法写入或覆盖输出文件：可能被其他程序占用、只读或无写入权限。旧目标保持未修改。" + ex.Message,
                    filePath: outputPath, innerException: ex);
            }
            committed = true;
            overwrote = existed;
            return overwrote;
        }
        finally
        {
            if (!committed)
            {
                for (int i = 0; i < 4; i++)
                {
                    try
                    {
                        if (File.Exists(tempPath)) File.Delete(tempPath);
                        break;
                    }
                    catch
                    {
                        if (i < 3) Thread.Sleep(80);
                    }
                }
            }
        }
    }

    private sealed class ModelNode
    {
        public ModelNode(RawJsonObject obj, string path, string id, string name)
        {
            Obj = obj;
            Path = path;
            Id = id;
            Name = name;
        }
        public RawJsonObject Obj { get; }
        public string Path { get; }
        public string Id { get; }
        public string Name { get; }
        public List<ModelNode> Children { get; } = new();
        public RawJsonString ModelNameString => (RawJsonString)Obj.Get("modelName")!;
    }

    private sealed class KmfMatch
    {
        public string Collection { get; init; } = "";
        public int Index { get; init; }
        public RawJsonObject ParameterObject { get; init; } = null!;
        public string Location { get; init; } = "";
    }

    internal sealed class PlannedTarget
    {
        public TargetDetail Detail { get; init; } = new();
        public RawJsonString ModelNameNode { get; init; } = null!;
        public string OldModelName { get; init; } = "";
        public string NewModelName { get; init; } = "";
    }

    internal sealed class PlannedExcluded
    {
        public ExcludedDetail Detail { get; init; } = new();
    }

    internal sealed class PlannedResult
    {
        public int ScannedModels { get; set; }
        public int QualifiedParents { get; set; }
        public int DirectChildren { get; set; }
        public int MatchedCandidates { get; set; }
        public int ExcludedMiddle { get; set; }
        public int FinalTargets { get; set; }
        public int Modified { get; set; }
        public int AlreadyConforming { get; set; }
        public List<PlannedTarget> Targets { get; } = new();
        public List<PlannedExcluded> Excluded { get; } = new();
    }
}