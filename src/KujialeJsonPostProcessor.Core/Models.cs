using System.Globalization;
using System.Text;

namespace KujialeJsonPostProcessor.Core;

/// <summary>带阶段、对象定位和中文业务信息的可预期失败。失败即停止，不携带部分提交结果。</summary>
public sealed class ProcessingException : Exception
{
    public ProcessingException(string stage, string message, string? objectPath = null, string? objectId = null,
        string? filePath = null, Exception? innerException = null, string? temporaryFilePath = null,
        bool commitStateUnknown = false) : base(message, innerException)
    {
        Stage = stage;
        ObjectPath = objectPath;
        ObjectId = objectId;
        FilePath = filePath;
        TemporaryFilePath = temporaryFilePath;
        CommitStateUnknown = commitStateUnknown;
    }

    public string Stage { get; }
    public string? ObjectPath { get; }
    public string? ObjectId { get; }
    public string? FilePath { get; }
    public string? TemporaryFilePath { get; }
    public bool CommitStateUnknown { get; }
}

public sealed class ReportSummary
{
    public int ScannedModels { get; init; }
    public int QualifiedParents { get; init; }
    public int DirectChildren { get; init; }
    public int MatchedCandidates { get; init; }
    public int ExcludedMiddle { get; init; }
    public int FinalTargets { get; init; }
    public int Modified { get; init; }
    public int AlreadyConforming { get; init; }
}

public sealed class TargetDetail
{
    public int Sequence { get; init; }
    public string ParentPath { get; init; } = "";
    public string ParentName { get; init; } = "";
    public string ParentId { get; init; } = "";
    public string ChildPath { get; init; } = "";
    public string ChildName { get; init; } = "";
    public string ChildId { get; init; } = "";
    public string KmfRawValue { get; init; } = "";
    public string KmfSource { get; init; } = "";
    public int KmfIntegerValue { get; init; }
    public string OriginalModelName { get; init; } = "";
    public string NewModelName { get; init; } = "";
    public string Status { get; init; } = "";
    public bool Changed { get; init; }
    /// <summary>筛选阶段面向用户的计划状态；不改写 ProcessingResult 中已提交后的 Status。</summary>
    public string PendingStatus => Changed ? "待改名" : "名称已符合";
}

public sealed class ExcludedDetail
{
    public int Sequence { get; init; }
    public string ParentPath { get; init; } = "";
    public string ParentName { get; init; } = "";
    public string ParentId { get; init; } = "";
    public string ChildPath { get; init; } = "";
    public string ChildName { get; init; } = "";
    public string ChildId { get; init; } = "";
    public string Reason { get; init; } = "";
}

public sealed class ProcessingResult
{
    public string InputPath { get; init; } = "";
    public string OutputPath { get; init; } = "";
    public DateTime CompletedAt { get; init; }
    public bool OverwroteExisting { get; init; }
    public ReportSummary Summary { get; init; } = new();
    public IReadOnlyList<TargetDetail> Targets { get; init; } = Array.Empty<TargetDetail>();
    public IReadOnlyList<ExcludedDetail> Excluded { get; init; } = Array.Empty<ExcludedDetail>();
    public string InputSha256 { get; init; } = "";
    public string OutputSha256 { get; init; } = "";

    public string CompletedAtText => CompletedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}

/// <summary>“确认修改”的内存结果：已生成并复核修正后的完整字节，但尚未写入磁盘；可由用户反复导出。</summary>
public sealed class PreparedModification
{
    public string InputPath { get; init; } = "";
    public string DefaultOutputPath { get; init; } = "";
    public DateTime PreparedAt { get; init; }
    public ReportSummary Summary { get; init; } = new();
    public IReadOnlyList<TargetDetail> Targets { get; init; } = Array.Empty<TargetDetail>();
    public IReadOnlyList<ExcludedDetail> Excluded { get; init; } = Array.Empty<ExcludedDetail>();
    public string InputSha256 { get; init; } = "";
    public string OutputSha256 { get; init; } = "";
    public int OutputSize { get; init; }
    public string PreparedAtText => PreparedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    internal byte[] OutputBytes { get; init; } = Array.Empty<byte>();
    internal JsonPostProcessor.PlannedResult? Plan { get; init; }
    internal FileIdentity InputIdentity { get; init; }
}

/// <summary>第一步“筛选门板”的只读分析结果：只读取输入、展示目标与计划新名，不写任何文件。</summary>
public sealed class ScreeningResult
{
    public string InputPath { get; init; } = "";
    public string OutputPath { get; init; } = "";
    public DateTime ScreenedAt { get; init; }
    public ReportSummary Summary { get; init; } = new();
    /// <summary>复用 TargetDetail；显示筛选状态请使用 PendingStatus（待改名 / 名称已符合）。</summary>
    public IReadOnlyList<TargetDetail> Targets { get; init; } = Array.Empty<TargetDetail>();
    public IReadOnlyList<ExcludedDetail> Excluded { get; init; } = Array.Empty<ExcludedDetail>();
    public string InputSha256 { get; init; } = "";
    public string ScreenedAtText => ScreenedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}

/// <summary>报告纯文本副本，供界面“复制报告”使用。</summary>
public static class ReportTextFormatter
{
    public static string ToText(ProcessingResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("处理报告 — 成功");
        sb.AppendLine("输入文件：" + r.InputPath);
        sb.AppendLine("输出文件：" + r.OutputPath);
        sb.AppendLine("处理完成时间：" + r.CompletedAtText);
        sb.AppendLine("覆盖已有目标：" + (r.OverwroteExisting ? "是" : "否"));
        sb.AppendLine("结果状态：处理成功");
        sb.AppendLine("输入 SHA-256：" + r.InputSha256);
        sb.AppendLine("输出 SHA-256：" + r.OutputSha256);
        sb.AppendLine();
        sb.AppendLine("【动态汇总】");
        sb.AppendLine("主树扫描模型数：" + r.Summary.ScannedModels);
        sb.AppendLine("合格父模型数：" + r.Summary.QualifiedParents);
        sb.AppendLine("合格父模型的直接子模型数：" + r.Summary.DirectChildren);
        sb.AppendLine("命中 KMFX 的直接子模型数：" + r.Summary.MatchedCandidates);
        sb.AppendLine("因 modelName 含“中间件”被排除数：" + r.Summary.ExcludedMiddle);
        sb.AppendLine("最终目标模型数：" + r.Summary.FinalTargets);
        sb.AppendLine("实际修改 modelName 数：" + r.Summary.Modified);
        sb.AppendLine("名称已符合、无需修改数：" + r.Summary.AlreadyConforming);
        sb.AppendLine();
        sb.AppendLine("【目标明细】");
        if (r.Targets.Count == 0)
        {
            sb.AppendLine("（无最终目标）");
        }
        foreach (var t in r.Targets)
        {
            sb.Append(t.Sequence).Append(". ").Append(t.Status).Append(" | 父模型：").Append(t.ParentName)
                .Append(" | ").Append(t.ParentPath).Append(" | id=").Append(t.ParentId).AppendLine();
            sb.Append("   子部件：").Append(t.ChildName).Append(" | ").Append(t.ChildPath)
                .Append(" | id=").Append(t.ChildId).AppendLine();
            sb.Append("   KMFX 原值：").Append(t.KmfRawValue).Append("；整数值：").Append(t.KmfIntegerValue)
                .Append("；来源：").Append(t.KmfSource).AppendLine();
            sb.Append("   原 modelName：").Append(t.OriginalModelName).Append(" → 新 modelName：").Append(t.NewModelName).AppendLine();
        }
        sb.AppendLine();
        sb.AppendLine("【排除项】");
        if (r.Excluded.Count == 0)
        {
            sb.AppendLine("（无）");
        }
        foreach (var e in r.Excluded)
        {
            sb.Append(e.Sequence).Append(". ").Append(e.ChildName).Append(" | ").Append(e.ChildPath)
                .Append(" | id=").Append(e.ChildId).Append(" | 原因：").Append(e.Reason).AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>“修改完成、尚未导出”的可复制纯文本；不能误显示为已经写入文件。</summary>
    public static string ToPreparedText(PreparedModification r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("修改完成报告 — 尚未导出");
        sb.AppendLine("输入文件：" + r.InputPath);
        sb.AppendLine("默认导出位置（尚未写入）：" + r.DefaultOutputPath);
        sb.AppendLine("修改完成时间：" + r.PreparedAtText);
        sb.AppendLine("结果状态：修改完成（内存修改已复核，尚未导出文件）");
        sb.AppendLine("已写入磁盘：否");
        sb.AppendLine("输入 SHA-256：" + r.InputSha256);
        sb.AppendLine("输出 SHA-256：" + r.OutputSha256);
        sb.AppendLine("输出大小：" + r.OutputSize + " 字节");
        sb.AppendLine();
        sb.AppendLine("【动态汇总】");
        sb.AppendLine("主树扫描模型数：" + r.Summary.ScannedModels);
        sb.AppendLine("合格父模型数：" + r.Summary.QualifiedParents);
        sb.AppendLine("合格父模型的直接子模型数：" + r.Summary.DirectChildren);
        sb.AppendLine("命中 KMFX 的直接子模型数：" + r.Summary.MatchedCandidates);
        sb.AppendLine("因 modelName 含“中间件”被排除数：" + r.Summary.ExcludedMiddle);
        sb.AppendLine("最终目标模型数：" + r.Summary.FinalTargets);
        sb.AppendLine("实际修改 modelName 数：" + r.Summary.Modified);
        sb.AppendLine("名称已符合、无需修改数：" + r.Summary.AlreadyConforming);
        sb.AppendLine();
        sb.AppendLine("【目标明细（已修改、待导出）】");
        if (r.Targets.Count == 0) sb.AppendLine("（无最终目标）");
        foreach (var t in r.Targets)
        {
            sb.Append(t.Sequence).Append(". ").Append(t.Status).Append(" | 父模型：").Append(t.ParentName)
                .Append(" | ").Append(t.ParentPath).Append(" | id=").Append(t.ParentId).AppendLine();
            sb.Append("   子部件：").Append(t.ChildName).Append(" | ").Append(t.ChildPath)
                .Append(" | id=").Append(t.ChildId).AppendLine();
            sb.Append("   KMFX 原值：").Append(t.KmfRawValue).Append("；整数值：").Append(t.KmfIntegerValue)
                .Append("；来源：").Append(t.KmfSource).AppendLine();
            sb.Append("   原 modelName：").Append(t.OriginalModelName).Append(" → 新 modelName：").Append(t.NewModelName).AppendLine();
        }
        sb.AppendLine();
        sb.AppendLine("【排除项】");
        if (r.Excluded.Count == 0) sb.AppendLine("（无）");
        foreach (var e in r.Excluded)
        {
            sb.Append(e.Sequence).Append(". ").Append(e.ChildName).Append(" | ").Append(e.ChildPath)
                .Append(" | id=").Append(e.ChildId).Append(" | 原因：").Append(e.Reason).AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>第一步筛选预览的可复制纯文本，不表示已写文件。</summary>
    public static string ToScreeningText(ScreeningResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("筛选报告 — 待确认修改");
        sb.AppendLine("输入文件：" + r.InputPath);
        sb.AppendLine("默认导出位置（尚未写入）：" + r.OutputPath);
        sb.AppendLine("筛选完成时间：" + r.ScreenedAtText);
        sb.AppendLine("结果状态：仅完成只读筛选，尚未修改、尚未写入任何文件");
        sb.AppendLine("下一步：点击“确认修改”只在内存中生成并复核修改结果，仍不落盘；取消则不执行修改。");
        sb.AppendLine("输入 SHA-256：" + r.InputSha256);
        sb.AppendLine();
        sb.AppendLine("【筛选汇总】");
        sb.AppendLine("主树扫描模型数：" + r.Summary.ScannedModels);
        sb.AppendLine("合格父模型数：" + r.Summary.QualifiedParents);
        sb.AppendLine("合格父模型的直接子模型数：" + r.Summary.DirectChildren);
        sb.AppendLine("命中 KMFX 的直接子模型数：" + r.Summary.MatchedCandidates);
        sb.AppendLine("因 modelName 含“中间件”被排除数：" + r.Summary.ExcludedMiddle);
        sb.AppendLine("最终目标模型数：" + r.Summary.FinalTargets);
        sb.AppendLine("待改名数（计划）：" + r.Summary.Modified);
        sb.AppendLine("名称已符合、无需修改数：" + r.Summary.AlreadyConforming);
        sb.AppendLine();
        sb.AppendLine("【筛选出的目标门板（尚未修改）】");
        if (r.Targets.Count == 0)
        {
            sb.AppendLine("（无最终目标）");
        }
        foreach (var t in r.Targets)
        {
            sb.Append(t.Sequence).Append(". ").Append(t.PendingStatus).Append(" | 父模型：").Append(t.ParentName)
                .Append(" | ").Append(t.ParentPath).Append(" | id=").Append(t.ParentId).AppendLine();
            sb.Append("   子部件：").Append(t.ChildName).Append(" | ").Append(t.ChildPath)
                .Append(" | id=").Append(t.ChildId).AppendLine();
            sb.Append("   KMFX 原值：").Append(t.KmfRawValue).Append("；整数值：").Append(t.KmfIntegerValue)
                .Append("；来源：").Append(t.KmfSource).AppendLine();
            sb.Append("   原 modelName：").Append(t.OriginalModelName).Append(" → 计划新 modelName：").Append(t.NewModelName).AppendLine();
        }
        sb.AppendLine();
        sb.AppendLine("【排除项】");
        if (r.Excluded.Count == 0)
        {
            sb.AppendLine("（无）");
        }
        foreach (var e in r.Excluded)
        {
            sb.Append(e.Sequence).Append(". ").Append(e.ChildName).Append(" | ").Append(e.ChildPath)
                .Append(" | id=").Append(e.ChildId).Append(" | 原因：").Append(e.Reason).AppendLine();
        }
        return sb.ToString();
    }
}
