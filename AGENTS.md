# AGENTS.md — 给后续 agent 的接手说明

> 更新时间：2026-12-26（v2.1.0 桌面视觉与产品文案升级）　当前产品版本：**v2.1.0**（v1.1 规则基线 + v1.2 拖放/筛选基线 + v1.3 内存确认/显式导出交互 + v1.4 主题/对话框 + v1.5.0 子件 openDirection 回退 + v1.5.1 原输入身份/精确数值/原子覆盖/状态反馈加固 + v1.6.0 独立纯内存材质三元组模式 + v2.0.0 更名「拆单JSON后处理」与顶部双工作区 + v2.1.0 视觉与产品文案升级）。
> **新 Agent 第一步**：读 [HANDOFF.md](HANDOFF.md) → 本文件 → [handoff-baseline.json](handoff-baseline.json)，再跑 `pwsh -NoProfile -File scripts\handoff-check.ps1`。
> 修改前读完本文件，再读 [docs/12_v2.1.0_桌面视觉与文案升级.md](docs/12_v2.1.0_桌面视觉与文案升级.md)、[docs/11_v2.0.0_改名与顶部双导航.md](docs/11_v2.0.0_改名与顶部双导航.md)、[docs/10_v1.6_粘贴JSON材质字段修正.md](docs/10_v1.6_粘贴JSON材质字段修正.md)、[docs/09_v1.5.1_安全与发布加固.md](docs/09_v1.5.1_安全与发布加固.md)、[docs/08_v1.5_openDirection回退兼容.md](docs/08_v1.5_openDirection回退兼容.md)、[docs/07_v1.4_界面重排与美化.md](docs/07_v1.4_界面重排与美化.md)、[docs/06_v1.3_确认不落盘与重复导出.md](docs/06_v1.3_确认不落盘与重复导出.md)、[README.md](README.md)、[docs/02_界面流程与原型.md](docs/02_界面流程与原型.md)。用户新的明确要求优先；改完行为同步版本号、测试与文档。

## 1. 项目是什么

- 公开仓库：<https://github.com/OMOrider/kujiale-json-postprocessor>，Windows x64 的 C# / .NET 8 WinForms 自包含单 exe：**拆单JSON后处理**（v2.0.0 前称「酷家乐JSON后处理」），MIT License。
- 绑定业务：主树递归合格父模型（prodCatId == 498 且主 parameters[].simpleName == "KMFX"），只看其直接 subModels；子件主命中合并 parameters[].name == "KMFX" 与 ignoreParameters[].name == "KMFX"（ignored 不影响）。**v1.5 零主命中回退**：仅当两种 name==KMFX 都未命中时，才取该直接子件 active parameters[] 中同时满足 name=="openDirection" + displayName=="开门方向" 的项；若已有任一 KMFX 则 openDirection 不入候选。回退的 value 同校验、同 0..4 映射、先排除中间件，KmfSource 标为 `parameters[i].openDirection`。只改目标 modelName 的原始 UTF-8 字节区间。
- 原输入只读；原文 patch 保留 BOM/空白/转义/数字写法。零命中正常；提交前失败清理临时，但清理也失败会显式报告残留路径，提交异常可能无法确认状态，不能绝对保证无残留；默认输出同目录“后处理-<原名>.json”，原名已带前缀仍再加一次。
- 当前外壳（v2.1.0，顶部双导航结构自 v2.0.0）：单窗口顶部两个同高同级导航——默认「修改门板名称」，另有常驻「修正材质字段」独立工作区；两区切换保留现场，任一 busy 禁切换或退出。文件工作区沿用 **v1.3 交互**（v2.1.0 主题/对话框、v1.5 规则保持）：只创建 “修改门板名称”“导出后处理文件” 两个操作按钮；载入后只修改可用。点修改 → 只读 ScreenFile → 自动弹“筛选报告 — 待确认修改”（取消 / 确认修改）。**确认修改不落盘**：按筛选 input SHA-256 守卫，PrepareModification 在内存生成/复核；自动弹“修改报告 — 尚未导出”（已写入文件：否）。点“关闭报告”只关报告，回门板工作区导出按钮启用且聚焦。**导出是唯一写盘步骤**：SaveFileDialog 可改路径，已有目标程序 Yes/No 确认默认否，ExportPrepared 临时写入+复核+原子移动；成功后 _prepared 保留，**允许重复导出**同结果到同一/其他路径，失败也保留可重试。重新选文件或确认新修改才清旧结果。详见 docs/06 与 docs/11。

## 2. 必读文档/结构

| 文档 | 用途 |
|---|---|
| [HANDOFF.md](HANDOFF.md) | **新 Agent 第一入口**：10分钟接手顺序、复读地图、验证命令、红线、接手复述格式 |
| [handoff-baseline.json](handoff-baseline.json) | 机器可读已验证基线；交接自检脚本直接读取 |
| [scripts/handoff-check.ps1](scripts/handoff-check.ps1) | 本机/克隆自检：必需文件、版本、链接、Git、可选 exe SHA、公开发布测试与可选私有基线 |
| [scripts/verify-material-sample.ps1](scripts/verify-material-sample.ps1) | 仓库外真实材质样本的脱敏独立回放：输出 `MATERIAL SAMPLE PASS: groups=7 strings=21`，不打印值/路径 |
| [README.md](README.md) | 对外首页：产品定位、使用流程、运行/构建与少量文档入口；验证哈希/计数不在此重复 |
| [docs/12_v2.1.0_桌面视觉与文案升级.md](docs/12_v2.1.0_桌面视觉与文案升级.md) | **v2.1.0 当前呈现层增量（入口）**：全 App 视觉/文案改版、主题 tokens、UiButton、DialogHeader/SummaryStrip、紧凑门板任务卡、hint只busy显示、37/4 公开回归、最终 exe 哈希与未验证项 |
| [docs/11_v2.0.0_改名与顶部双导航.md](docs/11_v2.0.0_改名与顶部双导航.md) | **v2.0.0 双导航结构基线**：更名「拆单JSON后处理」、顶部双导航、两常驻工作区、busy 守卫、最小 900×760、Kimi 复核；旧视觉/文案与 v2.0.0 哈希为当时事实，现由 docs/12 覆盖 |
| [docs/10_v1.6_粘贴JSON材质字段修正.md](docs/10_v1.6_粘贴JSON材质字段修正.md) | **v1.6 材质合同（仍现行；入口/窗封装已被 docs/11 覆盖）**：材质三元组合同、纯内存与显式复制状态、真实样本回放、v1.6.0 发布事实；35/4 与 TextBatchForm/链接为当时历史 |
| [docs/09_v1.5.1_安全与发布加固.md](docs/09_v1.5.1_安全与发布加固.md) | **v1.5.1 文件流程安全基线**：原输入身份、精确数值、原子不覆盖、清理反馈；其 26/4 计数为当时历史 |
| [assets/readme/hero.svg](assets/readme/hero.svg) · [assets/readme/workflow.svg](assets/readme/workflow.svg) | README 首屏 KMFX 映射与五步写盘边界的公开纯 SVG；维护规则见 §4.5 |
| [docs/08_v1.5_openDirection回退兼容.md](docs/08_v1.5_openDirection回退兼容.md) | **当前规则增量（最重要）**：新格式根因、零主命中回退、4 目标基线、最终 exe/实测 |
| [docs/07_v1.4_界面重排与美化.md](docs/07_v1.4_界面重排与美化.md) | v1.4 历史视觉/布局（v2.0.0 顶部双导航已取代其 footer 位置、尺寸/品牌）；其 20/24 与 v1.4 哈希为历史 |
| [docs/06_v1.3_确认不落盘与重复导出.md](docs/06_v1.3_确认不落盘与重复导出.md) | v1.3 行为基线：API、状态机、GUI 实测（v1.4 原样保留） |
| [docs/02_界面流程与原型.md](docs/02_界面流程与原型.md) | v1.3 行为状态机；§3 线框旧视觉，当前双导航结构见 docs/11、当前视觉/文案见 docs/12 |
| [docs/01_需求规格.md](docs/01_需求规格.md) | 规则基线 + 文档顶部 v2.0.0/v1.6 等覆盖条款（下文旧段落为历史） |
| [docs/03_验收用例.md](docs/03_验收用例.md) | §10 AC-V13、§11 AC-V14；§5A v1.2 历史 |
| [docs/04_实现与验收记录.md](docs/04_实现与验收记录.md) | 顶部 v2.0.0 摘要见 docs/11；§11 v1.4 UI、§10 v1.3 及旧计数/hash 为历史 |
| [docs/05_v1.2_两阶段筛选与拖放.md](docs/05_v1.2_两阶段筛选与拖放.md) | 仅 v1.2 历史，旧按钮已废弃 |

```text
src/KujialeJsonPostProcessor.Core/
  PostProcessor.cs   JsonPostProcessor: 规则/计划/原文 patch/复核/原子写/ScreenFile/PrepareModification/ExportPrepared
  ExactNumberParser.cs  按十进制字符精确解析 Int32，不经 decimal/double 舍入
  FileIdentityGuard.cs  Windows 卷序列号+文件索引：原输入与导出别名守卫
  RawJson.cs         Utf8JsonReader 严格解析并记录原始字节偏移
  Models.cs          ProcessingException、Summary、TargetDetail、ScreeningResult、PreparedModification、Text formatters
  MaterialTextProcessor.cs  v1.6 独立粘贴文本材质三元组：严格 UTF-8/JSON、原文区间 patch、纯内存结果与输出复核
src/KujialeJsonPostProcessor.App/
  Program.cs         WinForms 启动、高 DPI、未处理异常
  MainForm.cs        v2.1.0 外壳：品牌头、顶部双导航、两常驻工作区、全局退出与 busy 守卫
  DoorRenameWorkspace.cs  原文件流程：拖放/选择、两按钮状态机、ModifyNamesAsync、ExportAsync
  MaterialTextWorkspace.cs  常驻“修正材质字段”工作区：快照/版本/busy/清结果/显式复制（原 TextBatchForm）
  AssemblyInfo.cs    对测试程序集开放 internal 测试注入点
  ScreeningReportForm.cs  只读筛选确认（取消/确认修改，蓝色待确认）
  ReportForm.cs      “修改完成，尚未导出”（关闭报告，非成功落盘）
  ErrorDialog.cs     fail-closed 错误窗
  UiTheme.cs         v2.1.0 色板/字体/UiButton/DialogHeader/SummaryStrip/StyleGrid（旧 GradientPanel 等保留）
tests/KujialeJsonPostProcessor.Tests/Program.cs
  自写 console harness；无参通用 37（4 skip）；传两参完整模式逻辑注册 41（无旧 KMFX 私有 fixture，本次未重跑）
  MaterialTextTests.cs / TextBatchFormTests.cs  v1.6 的 5 核心 + 4 材质 UI；v2.0.0 三项 MainForm 外壳回归（顶部导航/隔离/真实门板 async busy）；v2.1.0 新视觉/文案断言
  MaterialSampleVerification.cs  --material-sample <处理前> <处理后> 独立重建/结构路径复核/二次幂等，不泄露值或路径
assets/readme/
  hero.svg           KMFX 0–4 与门板 modelName 映射（1200×388 viewBox）
  workflow.svg       选择→修改→确认→关闭报告→导出及写盘边界（1200×372 viewBox）
```

## 3. Core 入口（现行）

- BuildOutputPath(input) → 同目录 后处理- + 原名；TryNormalizeKmfValue / MapModelName。
- ScreenFile(inputPath, clock=null) → ScreeningResult：只读；用于确认弹窗；不写盘。TargetDetail.PendingStatus = Changed ? “待改名” : “名称已符合”（仅预览；TargetDetail.Status 是最终“已修改/名称已符合”）。
- **PrepareModification(inputPath, clock=null, expectedInputSha256=null) → PreparedModification**：“确认修改”的纯内存步骤。expected 不等于当前原始字节 SHA-256 → ProcessingException Stage “确认筛选结果”，message 提示筛选后输入已变化、请重新点击“修改门板名称”后再确认，未写任何文件。校验/Plan/BuildPatchedBytes/VerifyGeneratedOutput 后返回 OutputBytes/Plan/hash/size/time/summary/targets；同时用同一 FileStream 句柄读取原字节并捕获卷序列号+文件索引，随结果保存为内部文件身份（不暴露给 UI 随意改）。**不得在 Prepare 里写文件**。
- **ExportPrepared(prepared, outputPath, clock=null) / ExportPrepared(prepared, outputPath, allowOverwrite, clock) → ProcessingResult**：唯一落盘。旧三参重载默认 allowOverwrite=true，仅为旧 API/ProcessFile 兼容；UI 对检查时已存在且用户确认才 true，对新目标 false，最终 File.Move 原子不覆盖。非空路径；拒绝路径文本相同及原文件身份别名（准备时保存的原身份 + 当前 input 身份都在写临时前与 Move 前核对，防设备路径、硬链接、改名/替换）；核对内部 bytes/size/hash，再 WriteTempVerifyAndCommit。成功后 OverwroteExisting 反映存在；prepared 可重复导出、未被消费。提交前失败旧目标保留并尝试清理；清理也失败抛“清理临时文件”并携带 TemporaryFilePath；提交结果不确定必须标 CommitStateUnknown。
- ProcessFile(...) 仅为旧兼容包装 = PrepareModification + ExportPrepared；**v1.3 UI 不可调用它**，它仍会立即写盘。不要为了旧测试保留 UI 旧流程。
- ReportTextFormatter.ToPreparedText 是当前报告纯文本（“修改完成报告 — 尚未导出”，已写入磁盘：否）；ToScreeningText 标题“筛选报告 — 待确认修改”并说明确认只在内存；ToText/ToScreeningText 旧名保留兼容，不改旧 toText 语义别误用。
- **v1.6 MaterialTextProcessor.Process(string input) → MaterialTextProcessResult**：专用纯内存材质文本入口。`OutputText`、`ModifiedGroupCount`、`ModifiedStringCount=组×3`、`Changed`；internal `Patches` 记录 21 个原始 UTF-8 区间。不调用 ExportPrepared、不碰文件；MaterialTextWorkspace 与它解耦，KMFX 文件 API 未变。详见 docs/10。

## 4. 不可破坏的不变量

### 4.1 业务规则（v1.1 基线）
- 主 paramModel 树递归 subModels；不处理 boolInterferenceModels/customAuxiliaries 等。
- 合格父：prodCatId 数值==498 且主 parameters[].simpleName=="KMFX"；不要按 name 找父。
- 直接子件主命中只看 parameters[].name 与 ignoreParameters[].name 等于 KMFX；不凭 simpleName 命中。**v1.5 窄回退**：仅当主命中数为0时，再看直接子件 active parameters[] 的 name=="openDirection" && displayName=="开门方向"（ignored 不影响，仅限 active；值同归一化/映射/失败安全）。有 KMFX 时绝不加入 openDirection，旧样本输出/计数/来源/冲突判定保持不变。
- modelName 包含“中间件”(Ordinal) 先排除，再对剩余目标校验 KMFX；排除项无效值不让整单失败。归一化接受整数0..4（“4.0”/“2e0”/“+3”/“-0.0”等），无效/冲突报错，双位置同值重复接受。固定映射不改。只改目标 modelName。
- 不用下标/ID 固定样本；汇总数字来自本次数据。v1.1 旧金标准基线 366/10/16/12/6/6/5/1 与 v1.5 新格式私有基线 86/4/8/8/4/4/4/0（含4回退目标）为 v1.5.0 当时验证历史；v1.5.1 未重跑私有金标准。

### 4.2 字节与失败安全
- 禁止整份 JSON 重序列化回写；RawJson 原始字节区间只 patch 变化的目标 modelName 字面量。
- 临时文件必须同目录 GUID；写透（Flush true）→ 回读比较 → VerifyGeneratedOutput → 原子移动；常规失败清理 tmp、旧目标不动、输入不改，不部分提交/静默跳过/自动重试。清理不能以 File.Exists==false 判成功：直接 File.Delete，明确捕获异常并重试，最终失败以 TemporaryFilePath 报告且 ErrorDialog 不再保证无残留。
- 错误阶段名：读取输入文件/解析输入 JSON/校验数据结构/校验目标 KMFX/确认筛选结果/校验导出路径/生成后处理副本/复核输出副本/写入临时文件/提交输出文件/清理临时文件 等。ErrorDialog 必须显示阶段/原因/文件/对象，必要时显示临时路径；提交状态未知或清理失败时不得使用绝对无残留文案；失败时不要给成功报告。

### 4.3 v1.3 交互（必须保持）
- `DoorRenameWorkspace` 只创建两个操作按钮：_renameButton(Name btnRenameDoors) 与 _exportButton(Name btnExportFile)。不要恢复 _screenButton 或独立筛选门板按钮；外壳的顶部导航/退出不是这两个业务按钮。
- 状态字段 _prepared (PreparedModification?)、_lastExportPath (string?)、BusyAction{None,Modifying,Exporting}。载入新文件/拖入有效新路径要清两者并只启用修改；导出禁用直到已确认内存结果。
- ModifyNamesAsync 点修改：后台 ScreenFile → 弹 ScreeningReportForm；取消/ Esc 不改不写；“确认修改”才清旧 _prepared/_lastExportPath，然后后台 PrepareModification(inputPath, expectedInputSha256: screening.InputSha256)。成功 _prepared=prepared、_outputPath=prepared.DefaultOutputPath，弹 ReportForm(prepared)（不是成功提交报告）。退出后状态“修改完成（尚未导出）…”并聚焦导出；失败清 _prepared 并 ErrorDialog，不写盘。
- ExportAsync：仅 _prepared 存在且 !_busy；SaveFileDialog seed=_lastExportPath ?? prepared.DefaultOutputPath；先拒绝 full==input；记录 File.Exists 为 targetExists，存在时自弹 Yes/No 默认 Button2=No；否不改；是才后台 ExportPrepared(..., allowOverwrite: targetExists)，由最终 Move 关闭检查后目标新出现的竞态。成功必须保留 _prepared（可重复导出），设 _lastExportPath，显示“导出成功”+提示，再可导出；失败保留 _prepared；不得自动清空成功结果。只有合法重新选文件或确认新修改才替换。
- 拖动/文件选择共用 SelectFile。仅单文件、存在、.json（OrdinalIgnoreCase）；非法/多文件/文件夹保留旧选择+旧 _prepared。
- UpdateInteractiveState: renameEnabled=!busy&&hasFile；exportEnabled=!busy&&hasFile&&_prepared!=null；progress.Visible=_busy；触发 StateChanged。宿主 MainForm.UpdateShellState 读当前工作区 DefaultButton 设置 AcceptButton：busy 或按钮禁用时 null；门板 prepared/就绪时 export，否则rename，材质有可处理输入时 process。
- 仅测试注入：DoorRenameWorkspace 的 internal `ScreenFileOverride`/`ConfirmScreeningOverride` 默认 null，生产路径仍调用真实 JsonPostProcessor.ScreenFile 与 ScreeningReportForm；测试用它们门控真实 ModifyNamesAsync 的 busy 启停/关窗取消，不绕过生产状态机。
- 任何 UI 文案不能把“确认修改”说成已写入/已提交；修改报告必须显示“已写入文件：否”。只有导出成功是写盘结果。

### 4.4 顶部双工作区 UI（v2.1.0 当前视觉/文案；结构自 v2.0.0）
- 单窗口 `MainForm`：ClientSize 1100×780、MinimumSize **900×760**；84px 品牌头（去光晕、去旧右侧badge；徽标「拆」44×44、标题20pt、副标题「门板改名与材质字段修正」）+60px 顶部导航。`btnNavDoorRename`/`btnNavMaterialText` 为 UiButton 164×38 同级列0/1；`lblWorkspaceHint`列2**空闲隐藏且Text为空**，仅busy显示「正在处理，请稍候；完成前不能切换或退出。」；`btnExit` Quiet 76×38列3；选中浅青底深青字+3px底线，AccessibleDescription用「当前标签页」。**全局退出只在顶部**；不得恢复 v1.4 footer 内退出/旧 linkTextBatchMode，也不得恢复 v2.0.0 的旧 badge「两个独立工作区」或 idle hint「切换时各自现场保留」。
- 两常驻 UserControl 位于 `workspaceHost`：默认 DoorRename，`ShowMaterialWorkspace()/ShowDoorWorkspace()` 只切换 Visible/BringToFront，不重建、不清空现场；主窗/材质区 `AllowDrop=false`，拖放仍仅门板工作区。`SwitchWorkspace` 在聚合 `IsBusy` 时直接 return。
- `DoorRenameWorkspace`：保留原控件 Name/AccessibleName 与 v1.3 状态机；v2.1.0 用内容决定尺寸、在可用区域垂直居中的紧凑任务卡（去掉 Percent 空白行与卡内温馨提示）。流程提示「选择 JSON → 筛选并确认 → 导出后处理文件」；同名不存在时 hint 隐藏，存在时提示覆盖。footer 3列：修改门板名称(列0)、说明(列1)、导出后处理文件(列2)。**单一主操作**：无 prepared 时改名 Primary/导出 Secondary（禁用），prepared 后导出 Primary/改名 Secondary；默认按钮规则不变（DefaultButton busy→null，否则 export 可用优先，再 rename，再 null）。`FocusInitial` 无文件聚焦选择、其余聚焦默认主操作（prepared 时导出）。
- `MaterialTextWorkspace`：流程提示「粘贴 JSON → 修正材质字段 → 复制结果」；标签「处理前的 JSON（可编辑）/修正结果（只读）」；双框各 50% 高、圆角10、Consolas 10pt；busy 状态右侧显示 Marquee 进度条。控件名 txtMaterialInput/txtMaterialOutput/btnProcessMaterialText/btnCopyMaterialResult/lblMaterialStatus 保留；`DefaultButton` 仅处理按钮 Enabled 时返回（空/纯空白输入 null），`FocusInitial` 聚焦输入框。只有显式复制按钮才写系统剪贴板。
- `MainForm.UpdateShellState`：聚合任一方 busy 时禁用非活动导航与 btnExit、保留 active 标签 enabled 做选中态、hint 显示「正在处理，请稍候；完成前不能切换或退出。」、`AcceptButton=null`；idle 恢复并把 AcceptButton 设当前工作区 DefaultButton。`HandleShellFormClosing`：任一方 busy 取消关闭并让当前工作区 `WarnBusyClose` 显示「正在处理，完成后才能退出。」。`StateChanged` 两区都订阅。改这两页 guard 时至少过三外壳回归与真实 async 门控。
- `UiTheme` v2.1.0 设计事实见 [docs/12](docs/12_v2.1.0_桌面视觉与文案升级.md)：画布 #F3F6F7、品牌 #123C43→#155E63、Accent #0F766E、Focus #2F6FED；自绘 `UiButton`（Primary/Secondary/Quiet/Nav，仍标准 Button 行为）；`DialogHeader`/`SummaryStrip` 统一三对话框；StyleGrid/JSON字体/状态条重排。v1.4 的旧 GradientPanel头、彩条对话头与旧视觉位置已由 v2.1.0 覆盖；只有历史记录在 docs/07/11，不要当现行规格。改 UI 要真实消息循环预览检查初始/切换/结果/busy/最小 900×760；证据仅存仓库外。

### 4.5 README 展示资产（不是产品 UI）
- `assets/readme/hero.svg` 与 `assets/readme/workflow.svg` 是 2026-12-19 加入的公开、确定性静态 SVG；只含公开项目名、现行规则、流程和写盘边界，不含真实样本、客户名、私有路径或验收截图。
- 两张图必须有 `viewBox`、`<title>`、`<desc>`，README 的 `<img>` 必须有完整语义 alt；不得加入 `<script>`、`foreignObject`、远程字体/图片或把关键说明只藏在图中。正文、命令、链接和方向映射仍保留可检索的 Markdown。
- 改 SVG 或流程文案时，先对照 §4.1/§4.3 的现行规则，不要让图片与代码分叉。保持 1200 单位 viewBox，并按 900px GitHub 内容宽度检查 light/dark，再检查 360px 窄屏、文本裁切和页面横向溢出；手机端所需关键细节必须同时存在于相邻 Markdown。
- 仅 README 展示的独立改版属于文档范围：**不要单独因此改 App 版本、exe/SHA 或测试期望**。若 README/SVG 随产品界面一起改版（如 v2.1.0），跟随同一次版本闭环并同步 docs12/基线。
- `handoff-baseline.json.requiredFiles` 已包含 hero/workflow 两张 SVG、两个合成 UI 截图 `preview-door.png` / `preview-material.png`，以及用户明确要求用于 README「修正材质字段 → 在晨丰里的效果 → 处理界面 → 粘贴回晨丰后的结构」的两张真实前后对比 `material-before.png` / `material-after.png`；交接自检会检查它们存在。合成 UI 截图只来自仓库外 `Application.Run` 预览（C:\Demo 是统一示意路径）；真实对比由项目作者提供，截图含真实材质字段/账号区域，公开用图仅遮罩右上账号名，除 README 图片外不得把其真实值抄入文本/alt/测试夹具。改图时注意不复用含本地路径的旧截图；临时预览 HTML/截图/审计工具留在仓库外。
- 2026-12-26 v2.1.0 README 首页按 beautify-github-readme 做 README-mode 优化（docs-only）：hero 改为「拆」徽章 + v2.1 tokens + 两项处理示例（1200×402）；新增两张合成数据的真实 UI 截图；workflow 色值对齐 v2.1；KMFX 六列表改移动安全单句；README 先给价值/真实截图，再给功能步骤/写盘边界/构建/docs。之后按用户要求将两张晨丰材质对接前后对比（material-before/after.png）嵌入修正材质字段：处理前图/说明在前 → 处理界面/步骤 → 粘贴回晨丰后的结构（after 图）。`audit_readme.py` PASS；GitHub Markdown API GFM 本地 980/360 预览六图加载、页面无横向溢出（仅 pre 内长代码可横滚）；未在远端 GitHub 实机检查。此 docs-only 改动不升版本、不改 exe/哈希/测试期望。
- 2026-12-19 README 随后精简为对外首页：只保留产品定位、使用流程、运行/构建与少量文档入口。规则细节、验证基线、FAQ、接手索引和仓库范围分别由 docs/01/08/09、HANDOFF、AGENTS 与 handoff-baseline 负责，不要重新塞回 README；单纯的 README 更新属于 docs-only；v2.1.0 是与 App 视觉同次发布，已由 docs12 记录。

### 4.6 v2.0.0 材质文本工作区（独立纯内存，不得回退）
- 顶部 `btnNavMaterialText` 切换常驻 `MaterialTextWorkspace`；不再有 v1.6 的 `linkTextBatchMode` 或 `TextBatchForm` 模态窗。切换保留双方输入/结果/门板 prepared 状态；busy 时外壳禁切页与 Close，active busy tab 保持 enabled 选中态。不要把它并入门板导出，也不要改回旧链接/旧模态。
- `MaterialTextProcessor.Process(string)` 只扫对象值与任意嵌套数组（包括同名重复属性的每个出现值；旧 Properties 最后值语义不变），不扫属性名；候选是数组内连续 3 个字符串字面量：第一非空、第三为空、第二按第一个 `_` 拆出两个非空段（仅长度≥1，不修剪/不额外拒绝空白）。命中变成 `[品牌+"/"+花色, 品牌, 花色]`；其他形态一律原文跳过。不要按名称/ID/索引放宽规则。
- 用 `new UTF8Encoding(false,true)` 严格编码，孤立 UTF-16 代理项失败（阶段“编码 JSON 文本”）；`RawJsonParser` 严格解析（阶段“解析 JSON 文本”；转义孤立代理项等 Unicode 转义失败也包装为 ProcessingException）。只 patch 三处原文 UTF-8 区间，BOM/空白/键顺序/数字拼写/其他转义保留；输出必须严格解码、重解析且复扫 0 组；无命中返回原输入；二次处理幂等。任何失败清旧结果，不返回部分文本。
- 材质工作区纯内存：不调用 ExportPrepared、不写文件；只有 btnCopyMaterialResult→CopyResult 才调 `Clipboard.SetText`。输入变化/处理开始/失败清 `_resultText` 与输出并禁复制；快照+版本号+Task.Run，`_busy` 防重入并禁编辑/复制；busy 期间 shell FormClosing 取消、禁切页；程序化改文本必须完成时丢弃。N>0 报 N 组/3N 字符串且“尚未复制”，N=0 明确无需修改；复制失败保留结果可重试。不要套用文件 ErrorDialog 的落盘保证。
- 回归基线：公开 **37 passed / 0 failed / 4 skipped**；完整两参逻辑注册 **41**，但无旧 KMFX 私有 fixture 不得声称已跑。真实样本独立模式 `--material-sample` + `scripts/verify-material-sample.ps1` 只输出脱敏计数；期望 `MATERIAL SAMPLE PASS: groups=7 strings=21`，忽略 after 的 numeric 差异且绝不带入输出。私有真实样本值/路径不入库。

## 5. 构建/测试/发布

要求 Windows 10/11 x64 + .NET 8 SDK。仓库根 powershell：

```powershell
dotnet build src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release
# 预期公开：RESULT: passed=37 failed=0 skipped=4
# 私有完整（仅本地有私有样本和旧版参考时，不要把文件/路径写进仓库）：
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release -- "<private-sample.json>" "<archived-v1.0-reference.json>"
# 预期完整（逻辑注册 41；无旧私有 fixture 时未运行，不能声称通过）：RESULT: passed=41 failed=0 skipped=0
# 真实材质样本回放（三个路径都留在仓库外；期望 MATERIAL SAMPLE PASS: groups=7 strings=21）：
pwsh -NoProfile -File scripts\verify-material-sample.ps1 -Dotnet $dotnet -Before "<before.json>" -After "<after.json>"
dotnet publish src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release -r win-x64 --self-contained true -o release
```

- v2.1.0 发布目录仅输出 release\拆单JSON后处理.exe（release/ 已忽略，不提交；旧 v1.6 exe 已备份到仓库外），csproj：PublishSingleFile/SelfContained/IncludeNativeLibrariesForSelfExtract=true/IncludeSourceRevisionInInformationalVersion=false。原生库包含于单 exe，首次运行由宿主解压到缓存；不要再改回 false 仅分发 exe。
- 本机维护者便携 SDK 与可写环境前缀在仓库外本地工作区 AGENTS；不是公开要求。工作区 exe 若继承 Low Mandatory Level 写入会 Access denied，可 icacls "<exe>" /setintegritylevel Medium。不要在测试中写原始输入。
- 改测试计数必须同步 docs/01/03/04/06、docs/09、docs/10、docs/11、docs/12 与 AGENTS/HANDOFF，并更新 `handoff-baseline.json` 对应期望；README 不再展示计数。tests 的无参模式必须能公开独立跑，私有金标准缺参自动 skip。
- 交接自检：`pwsh -NoProfile -File scripts\handoff-check.ps1`（可使用 `-Dotnet` 指向本机 SDK；`-RequireClean -RequireRelease` 严格；可选私有样本/归档参考与 v1.5 快照哈希核对参数见脚本 param 区）。仅当路径指向与 baseline 完全一致的历史快照时才可传 v1.5 私有基线路标；活样本被用户更新不是代码回归，先报告，不要改金标准去凑通过。

## 6. 没做完别冒称

- v2.1.0 公开合成测试 **37 passed / 0 failed / 4 skipped** 通过；真实材质样本独立回放 7组/21字符串通过。Release build 0 warnings/0 errors；仓库外 Application.Run+DrawToBitmap 13张预览（合成数据）覆盖默认/成功/错误/prepared/busy/最小900×760/三类对话窗，真实发布 exe 启动冒烟通过（句柄非零、标题拆单JSON后处理、Responding=True、CloseMainWindow后ExitCode0）。未做真实手工逐页点击/hover/系统剪贴板端到端；完整41未重跑；125%/150%高DPI、第二台干净机/断网/签名未验。构建/测试/回放/publish 均用仓库外可写镜像（仓库目录 ACL 不能写 obj），未改 ACL。详见 docs/12。
- v1.6.0 历史：公开 35/0/4 通过（含 STA 线程实例化与文本窗异步状态）；真实材质样本独立回放7/21通过。当时 v1.6 发布 exe 的真实窗口/系统剪贴板冒烟因桌面自动化审批超时未做、未启动发布 exe；旧 v1.5.1 私有完整未重跑；v1.5.1 发布 exe SmartScreen 阻断历史仍保留。这些是 v1.6.0 当时状态，不代表 v2.1.0 当前结论。
- 过期输入只在 PrepareModification 单测合成 fixture 验证；未在 GUI 手工制造过期输入。输出和确认不要宣称超出这些验证的范围。
- 私有样本、真实客户名/路径、完整参考 JSON、截图、日志不入公开仓库。仓库外的私有验收资料只用于本地；不复制不链接进 docs。对将提交文件 grep 敏感路径后再 commit。

## 7. 当前交付事实（2026-12-26 v2.1.0）

- 功能改动完成后 commit 到 main，最终 commit hash 用 git log -1 查看（勿依赖文档写死当前值）。公开仓库仅源文件/合成测试/脱敏文档；release 与私料被忽略。
- 最终 v2.1.0 发布 exe（仅本地 release，不入 Git）：**66,388,789 字节**，SHA-256 `7b737877a93e2f6a5b33d3f187ed672667a753b73480815d3a77f6834cb8125d`；FileVersion 2.1.0.0 / ProductVersion 2.1.0；ProductName/FileDescription「拆单JSON后处理」；release 目录仅此单 exe；旧 v2.0.0 exe 已备份到仓库外。已验证代码提交 `0675dbe7f5cf4a5eca087c365e9caa3ef65e3909`（v2.1.0 应用/界面代码提交为 `91134df28a1ea0e108e62f590e4569b49c98443d`；该提交仅修正 CI 环境敏感的窗口布局断言，不改 App/exe）。
- v2.1.0 自动化与验收：公开 **37 passed / 0 failed / 4 skipped** 通过；完整两参逻辑注册 **41**，无旧 KMFX 私有 fixture 未重跑；真实样本 `MATERIAL SAMPLE PASS: groups=7 strings=21` 通过；Release build 0 warnings/0 errors；仓库外 Application.Run+DrawToBitmap 13张合成预览与真实 exe 启动/响应/关闭冒烟通过。GitHub Actions windows-latest 整套 build-and-test workflow 已实跑成功（2026-12-26 run 51924174714，commit `0675dbe7f5cf4a5eca087c365e9caa3ef65e3909`：build/public suite/publish/handoff 均 success；此前首跑发现 1024×768 runner 把窗口最小高度夹为 900×718、原固定 900×760 断言失败，已修为校验实际最小窗口下门板两个路径框完整可见，仅改测试）。未做真实手工逐页点击、hover、系统剪贴板端到端；125%/150%高DPI、第二台干净机/断网/代码签名未验。实际构建、公开测试、回放和 publish 均因当前工作站仓库目录 ACL 不能写 obj 而用工作区外可写镜像；未改 ACL。详见 docs/12。
- v2.0.0 历史：66,387,276 字节，SHA-256 `93a3ba076237017930da4b51547424487c304c9e7734b04fe17ea5740e52ea34`；FileVersion 2.0.0.0 / ProductVersion 2.0.0；代码提交 `89b658080e279ad1d9c2a4aff95cec7b5f027fda`；公开37/0/4；旧品牌/双导航/旧视觉的当时记录见 docs/11。
- v1.6.0 历史发布 exe（仅本地 release，不入 Git）：66,385,194 字节，SHA-256 `37c2c9e6389bc5d7f05c5c0d7c8b7d27091554c0b275b8fc3398159841d94011`；FileVersion 1.6.0.0 / ProductVersion 1.6.0；publish 目录仅此单 exe。 代码提交 `03c956f38373bf526c508e5589a8a41b85492d43`。
- v1.6.0 历史自动化：公开 35 passed / 0 failed / 4 skipped（新增 5 核心 + 4 UI 材质文本回归（含重复属性名、转义孤立代理项））；完整两参逻辑注册 39，因无旧 KMFX 私有 fixture 未重跑；真实材质样本独立回放 `MATERIAL SAMPLE PASS: groups=7 strings=21`，只认 21 个字符串区间并保留 before 的数字原样。实际构建、公开测试、回放和 publish 因当前工作站仓库目录 ACL 不能写 obj，均由工作区外的可写构建镜像执行；未改 ACL。真实窗口截图/系统剪贴板冒烟因桌面自动化访问审批超时未做，列为未验证。详见 docs/10。
- v1.5.1 历史发布 exe（仅本地 release，不入 Git）：66,374,856 字节，SHA-256 `eeb067ff18ff2034b7af02dede025c4b07c115ebb61457e6a66827ead017f0cc`；FileVersion 1.5.1.0 / ProductVersion 1.5.1。代码提交 `5b6ae380ea2227b264e1e6580832d8e5864a5cb2`，见 docs/09。
- v1.5.0 历史 exe：62,644,847 字节，SHA-256 `4a7b1274e000b1f2dac4e9f58cdaf310685529fbf73ffefb3b440fe350478758`；FileVersion 1.5.0.0。
- v1.5.1 自动化：公开 26 passed / 0 failed / 4 skipped（新增精确数值、设备路径/硬链接/改名替换身份、不授权覆盖、清理异常、UI 状态与错误文案回归）；完整模式注册 30，因本次无私有样本未重跑，不能声称私有金标准已复验。Release build/publish 成功、发布目录仅单 exe；实际发布 exe 交互启动尝试被 Windows SmartScreen 扫描拦住，未获主窗口/解压缓存，扫描进程已终止、无残留应用进程，因此 GUI 启动验收未完成。
- v1.5.0 历史真实新格式 GUI（当时 release，对 2026-12-18 私有新格式样本只读）：载入→修改→筛选确认（8卡86/4/8/8/4/4/4/0，4行目标全待改名，来源 parameters[13].openDirection / parameters[9].openDirection，列加宽后完整）→确认→未导出报告（已写入：否；4行目标新名左/右/左/右，全已修改）→退出→导出到私有参考 `参考输出/v1.5/后处理-参考输出.json` 成功：1,499,818字节 SHA64c653f7cfb8c7fcf236f3a5ea1eab4b9d4c144b01041a746bd422342c5c121a；原输入1,499,829字节 SHA a2644661…b448 及既有默认输出hash/mtime/size不变，无tmp。证据 `验收记录/v1.5/`（7张截图+2测试日志+摘要/真实验证输出）。
- 2026-12-19 README 视觉重设计（历史）：hero + workflow 两张公开静态 SVG，README 重排为价值→流程→使用→规则→基线→FAQ→文档；900px light/dark、360px 窄屏、GitHub GFM 与图片/SVG 审计通过。该历史提交只改文档/展示资产和交接说明，未改 v1.5.0 当时业务代码、exe 或测试基线；v1.5.1 安全修复见 docs/09。
- `.github/workflows/build-and-test.yml` 提供 Windows 构建/公开回归/publish/交接检查工作流；v2.1.0 于 2026-12-26 已实际触发云端并通过：首次在 1024×768 GitHub runner 上暴露 `MainForm.MinimumSize` 被 Windows 从 900×760 夹到 900×718 的环境敏感断言，最终改为 Show 后设实际最小尺寸并验证 `txtInputPath`/`txtOutputPath` 都在客户区内（test-only，App/exe 未改）。成功 run 51924174714，commit `0675dbe7f5cf4a5eca087c365e9caa3ef65e3909`（build、public regression、publish、handoff 全 success）。私有完整 41 未跑；不再声称 GitHub Actions 未云端验证。
- 旧版历史：v1.4.0 exe 62,644,623 / ae110230…，commit442040a（UI改版）；v1.3.0 62,640,876/a439fff6…、commit dd42954（内存确认/显式导出）；v1.2.0 47765a3。不要回退 v2.0.0 顶部双导航/工作区隔离/最小900×760，或 v1.3 状态机。
