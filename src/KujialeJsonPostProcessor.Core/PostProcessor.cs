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
        if (!ExactNumberParser.TryParseInt32(text, out value)) return false;
        return value >= 0 && value <= 4;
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
    /// 兼容入口：读取→校验/生成计划→内存改写并复核→立即导出到默认输出路径。
    /// 当前界面流程使用 ScreenFile → 用户确认 → PrepareModification → 退出报告 → ExportPrepared。
    /// </summary>
    public static ProcessingResult ProcessFile(string inputPath, Func<DateTime>? clock = null, string? expectedInputSha256 = null)
    {
        PreparedModification prepared = PrepareModification(inputPath, clock, expectedInputSha256);
        return ExportPrepared(prepared, prepared.DefaultOutputPath, clock);
    }

    /// <summary>
    /// “确认修改”：重新读取输入，校验/生成计划 → 内存定点改写 → 重新解析并规则复核。
    /// 仅返回内存中的 PreparedModification，不写输入、输出或临时文件；还需要调用 ExportPrepared 才落盘。
    /// 若提供 expectedInputSha256（筛选报告时记下的原始字节摘要），不一致就失败并要求重新点“修改门板名称”。
    /// </summary>
    public static PreparedModification PrepareModification(string inputPath, Func<DateTime>? clock = null, string? expectedInputSha256 = null)
    {
        if (string.IsNullOrWhiteSpace(inputPath))
            throw new ProcessingException("校验输入路径", "没有选择待处理的 JSON 文件。", filePath: inputPath);

        string fullInput;
        try { fullInput = Path.GetFullPath(inputPath); }
        catch (Exception ex) when (IsIoLike(ex))
        {
            throw new ProcessingException("校验输入路径", "输入文件路径无效：" + ex.Message, filePath: inputPath, innerException: ex);
        }

        string defaultOutputPath;
        try { defaultOutputPath = BuildOutputPath(fullInput); }
        catch (Exception ex) when (IsIoLike(ex) || ex is ArgumentException or ArgumentOutOfRangeException)
        {
            throw new ProcessingException("校验输出路径", "无法根据输入文件名计算默认导出路径：" + ex.Message, filePath: fullInput, innerException: ex);
        }

        if (string.Equals(Path.GetFullPath(fullInput), Path.GetFullPath(defaultOutputPath), StringComparison.OrdinalIgnoreCase))
            throw new ProcessingException("校验输出路径", "输出路径不能与输入路径相同；原文件绝不被修改。", filePath: fullInput);

        byte[] original;
        FileIdentity inputIdentity;
        try { original = FileIdentityGuard.ReadInputBytesAndIdentity(fullInput, out inputIdentity); }
        catch (Exception ex) when (IsIoLike(ex))
        {
            throw new ProcessingException("读取输入文件", "无法读取输入文件：" + ex.Message, filePath: fullInput, innerException: ex);
        }

        if (expectedInputSha256 is not null)
        {
            string currentInputSha256 = Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant();
            if (!string.Equals(currentInputSha256, expectedInputSha256, StringComparison.OrdinalIgnoreCase))
                throw new ProcessingException("确认筛选结果",
                    "筛选后输入文件已发生变化。请重新点击“修改门板名称”后再确认；本次未写入任何文件。",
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
            throw new ProcessingException("生成后处理副本", "无法在内存中生成修改结果：" + ex.Message,
                objectPath: "$", filePath: fullInput, innerException: ex);
        }

        VerifyGeneratedOutput(outputBytes, plan);

        return new PreparedModification
        {
            InputPath = fullInput,
            DefaultOutputPath = defaultOutputPath,
            PreparedAt = (clock ?? (() => DateTime.Now))(),
            Summary = MakeSummary(plan),
            Targets = plan.Targets.Select(t => t.Detail).ToList(),
            Excluded = plan.Excluded.Select(e => e.Detail).ToList(),
            InputSha256 = Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant(),
            OutputSha256 = Convert.ToHexString(SHA256.HashData(outputBytes)).ToLowerInvariant(),
            OutputSize = outputBytes.Length,
            OutputBytes = outputBytes,
            Plan = plan,
            InputIdentity = inputIdentity
        };
    }

    /// <summary>
    /// “导出后处理文件”：把此前确认并在内存中复核的字节写到用户选择的路径。
    /// 同目录 GUID 临时文件 → 写透 → 回读比较 → 再按原计划复核 → 原子移动覆盖；失败保留旧目标且清理临时文件。
    /// 可对同一 PreparedModification 重复调用（原样字节）；成功后不产生也不能替代新的修改确认。
    /// </summary>
    public static ProcessingResult ExportPrepared(PreparedModification modification, string outputPath, Func<DateTime>? clock = null) =>
        ExportPrepared(modification, outputPath, allowOverwrite: true, clock);

    /// <summary>导出已确认结果；allowOverwrite=false 时用不覆盖移动阻止检查后新出现的目标被替换。</summary>
    public static ProcessingResult ExportPrepared(PreparedModification modification, string outputPath, bool allowOverwrite, Func<DateTime>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(modification);
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ProcessingException("校验导出路径", "没有选择后处理文件的保存路径。", filePath: outputPath);

        string fullOutput;
        try { fullOutput = Path.GetFullPath(outputPath); }
        catch (Exception ex) when (IsIoLike(ex))
        {
            throw new ProcessingException("校验导出路径", "导出路径无效：" + ex.Message, filePath: outputPath, innerException: ex);
        }

        if (string.Equals(Path.GetFullPath(modification.InputPath), fullOutput, StringComparison.OrdinalIgnoreCase))
            throw new ProcessingException("校验导出路径", "导出路径不能与输入原文件相同；原文件绝不被修改。", filePath: fullOutput);
        FileIdentityGuard.EnsureOriginalInputIsNotOutput(modification.InputIdentity, fullOutput);
        FileIdentityGuard.EnsureInputIsNotOutput(Path.GetFullPath(modification.InputPath), fullOutput);

        if (modification.Plan is null || modification.OutputBytes.Length == 0 ||
            modification.OutputSize != modification.OutputBytes.Length ||
            !string.Equals(Convert.ToHexString(SHA256.HashData(modification.OutputBytes)).ToLowerInvariant(), modification.OutputSha256, StringComparison.OrdinalIgnoreCase))
            throw new ProcessingException("导出后处理文件", "内部状态异常：没有可验证的已确认修改结果。", filePath: fullOutput);

        DateTime completedAt = (clock ?? (() => DateTime.Now))();
        bool overwrote;
        try { overwrote = WriteTempVerifyAndCommit(Path.GetFullPath(modification.InputPath), fullOutput, modification.OutputBytes,
            modification.Plan, allowOverwrite, modification.InputIdentity); }
        catch (ProcessingException) { throw; }
        catch (Exception ex)
        {
            throw new ProcessingException("导出后处理文件", "导出后处理文件时发生未预期错误，操作已停止：" + ex.Message,
                filePath: fullOutput, innerException: ex, commitStateUnknown: true);
        }

        return new ProcessingResult
        {
            InputPath = modification.InputPath,
            OutputPath = fullOutput,
            CompletedAt = completedAt,
            OverwroteExisting = overwrote,
            Summary = modification.Summary,
            Targets = modification.Targets,
            Excluded = modification.Excluded,
            InputSha256 = modification.InputSha256,
            OutputSha256 = modification.OutputSha256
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
        if (!ExactNumberParser.TryParseInt32(category.Raw, out int cat)) return false;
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
    /// <summary>v1.5：若两种 KMFX 字段都未命中，则只对直接子件的 active parameters[] 尝试旧语义的 openDirection 回退。</summary>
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

        // v1.5 新格式兼容：部分样本的子门板不再带 name=="KMFX"，而只在 active parameters[] 中带：
        // name=="openDirection" + displayName=="开门方向" + 字符串 value。
        // 只有完全没有 KMFX 命中时才回退，避免改变旧样本的命中数量、来源与冲突校验。
        if (matches.Count > 0) return matches;

        var activeParameters = GetOptionalObjectArray(child, "parameters");
        if (activeParameters is null) return matches;
        for (int i = 0; i < activeParameters.Count; i++)
        {
            RawJsonObject p = activeParameters[i];
            if (p.Get("name") is RawJsonString aliasName && aliasName.Value == "openDirection"
                && p.Get("displayName") is RawJsonString aliasDisplay && aliasDisplay.Value == "开门方向")
            {
                matches.Add(new KmfMatch
                {
                    Collection = "parameters",
                    Index = i,
                    ParameterObject = p,
                    // 明确标注是回退来源，报告里不会把它误报成原生的 name=="KMFX"。
                    Location = $"parameters[{i}].openDirection"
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

        var replacements = new byte[patches.Count][];
        long finalLength = original.Length;
        int cursor = 0;
        for (int i = 0; i < patches.Count; i++)
        {
            var patch = patches[i];
            RawJsonString node = patch.ModelNameNode;
            if (node.Start < cursor || node.End < node.Start || node.End > original.Length)
                throw new ProcessingException("生成后处理副本", "内部错误：目标 modelName 的原始字节区间重叠或越界。",
                    objectPath: patch.Detail.ChildPath, objectId: patch.Detail.ChildId);
            if (!string.Equals(node.Value, patch.OldModelName, StringComparison.Ordinal))
                throw new ProcessingException("生成后处理副本", "内部错误：modelName 原文与解析值不一致。",
                    objectPath: patch.Detail.ChildPath, objectId: patch.Detail.ChildId);

            replacements[i] = Encoding.UTF8.GetBytes("\"" + patch.NewModelName + "\"");
            finalLength += replacements[i].LongLength - (node.End - node.Start);
            cursor = node.End;
        }
        if (finalLength < 0 || finalLength > int.MaxValue)
            throw new ProcessingException("生成后处理副本", "输出大小超出当前支持范围，处理已停止。");

        var output = new byte[(int)finalLength];
        cursor = 0;
        int outputOffset = 0;
        for (int i = 0; i < patches.Count; i++)
        {
            RawJsonString node = patches[i].ModelNameNode;
            int prefixLength = node.Start - cursor;
            Buffer.BlockCopy(original, cursor, output, outputOffset, prefixLength);
            outputOffset += prefixLength;
            Buffer.BlockCopy(replacements[i], 0, output, outputOffset, replacements[i].Length);
            outputOffset += replacements[i].Length;
            cursor = node.End;
        }
        Buffer.BlockCopy(original, cursor, output, outputOffset, original.Length - cursor);
        return output;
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

    private static bool WriteTempVerifyAndCommit(string inputPath, string outputPath, byte[] outputBytes,
        PlannedResult originalPlan, bool allowOverwrite, FileIdentity originalInputIdentity)
    {
        string? directory = Path.GetDirectoryName(outputPath);
        if (string.IsNullOrEmpty(directory))
            throw new ProcessingException("写入临时文件", "无法确定输出目录。", filePath: outputPath);
        string tempPath = Path.Combine(directory, ".酷家乐JSON后处理-" + Guid.NewGuid().ToString("N") + ".tmp");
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
            FileIdentityGuard.EnsureOriginalInputIsNotOutput(originalInputIdentity, outputPath);
            FileIdentityGuard.EnsureInputIsNotOutput(inputPath, outputPath);
            try { File.Move(tempPath, outputPath, overwrite: allowOverwrite); }
            catch (Exception ex) when (IsIoLike(ex))
            {
                throw new ProcessingException("提交输出文件",
                    "无法写入或覆盖输出文件：可能被其他程序占用、只读或无写入权限。旧目标保持未修改。" + ex.Message,
                    filePath: outputPath, innerException: ex);
            }
            return existed;
        }
        catch (Exception ex)
        {
            Exception? cleanupFailure = DeleteTemporaryFileWithRetry(tempPath);
            if (cleanupFailure is not null)
            {
                throw new ProcessingException("清理临时文件",
                    "导出失败，且临时文件未能删除。请按提供的临时路径检查；如失败发生在提交阶段，请同时核对目标文件。原始错误：" +
                    ex.Message + "；清理错误：" + cleanupFailure.Message,
                    filePath: outputPath, innerException: ex, temporaryFilePath: tempPath);
            }
            throw;
        }
    }

    internal static Exception? DeleteTemporaryFileWithRetry(string tempPath, Func<string, Exception?>? deleteAttempt = null)
    {
        deleteAttempt ??= path =>
        {
            try
            {
                File.Delete(path);
                return null;
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (Exception ex) { return ex; }
        };
        Exception? lastFailure = null;
        for (int i = 0; i < 4; i++)
        {
            try
            {
                lastFailure = deleteAttempt(tempPath);
                if (lastFailure is null) return null;
            }
            catch (Exception ex)
            {
                lastFailure = ex;
            }
            if (i < 3) Thread.Sleep(80);
        }
        return lastFailure ?? new IOException("临时文件删除失败。");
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
