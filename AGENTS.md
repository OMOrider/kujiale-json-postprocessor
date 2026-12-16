# AGENTS.md — 给后续 agent 的接手说明

> 更新时间：2026-12-16　当前版本：**v1.3.0**（v1.1 规则基线 + v1.2 拖放/筛选基线保留；v1.3.0 交互更改）。
> 修改前读完本文件，再读 [docs/06_v1.3_确认不落盘与重复导出.md](docs/06_v1.3_确认不落盘与重复导出.md)、[README.md](README.md)、[docs/02_界面流程与原型.md](docs/02_界面流程与原型.md)。用户新的明确要求优先；改完行为同步版本号、测试与文档。

## 1. 项目是什么

- 公开仓库：<https://github.com/OMOrider/kujiale-json-postprocessor>，Windows x64 的 C# / .NET 8 WinForms 自包含单 exe：**酷家乐JSON后处理**，MIT License。
- 绑定业务：主树递归合格父模型（prodCatId == 498 且主 parameters[].simpleName == "KMFX"），只看其直接 subModels；子件合并 parameters[].name == "KMFX" 与 ignoreParameters[].name == "KMFX"（ignored 不影响），先排除 modelName 含“中间件”，余下按 KMFX 0/1/2/3/4 映射左/右/上/下开门板、平板门，只改目标 modelName 的原始 UTF-8 字节区间。
- 原输入只读；原文 patch 保留 BOM/空白/转义/数字写法。零命中正常；失败 fail-closed 不留临时；默认输出同目录“后处理-<原名>.json”，原名已带前缀仍再加一次。
- 用户确认的 **v1.3 现行交互**：主窗口只见 “修改门板名称”“导出后处理文件” 两个操作按钮。载入后只修改可用。点修改 → 只读 ScreenFile → 自动弹“筛选报告 — 待确认修改”（取消 / 确认修改）。**确认修改不落盘**：按筛选 input SHA-256 守卫，PrepareModification 在内存生成/复核；自动弹“修改报告 — 已完成，尚未导出”（已写入文件：否）。点“退出”只关报告，回主窗导出按钮启用且聚焦。**导出是唯一写盘步骤**：SaveFileDialog 可改路径，已有目标程序 Yes/No 确认默认否，ExportPrepared 临时写入+复核+原子移动；成功后 _prepared 保留，**允许重复导出**同结果到同一/其他路径，失败也保留可重试。重新选文件或确认新修改才清旧结果。详见 docs/06。

## 2. 必读文档/结构

| 文档 | 用途 |
|---|---|
| [README.md](README.md) | 对外功能、构建/测试命令、当前 exe 哈希 |
| [docs/06_v1.3_确认不落盘与重复导出.md](docs/06_v1.3_确认不落盘与重复导出.md) | **当前增量（最重要）**：API、状态机、GUI 实测 |
| [docs/02_界面流程与原型.md](docs/02_界面流程与原型.md) | 当前 v1.3 窗口/状态机/导出确认 |
| [docs/01_需求规格.md](docs/01_需求规格.md) | 规则基线 + 顶部 v1.3 覆盖条款（下文旧段落为历史） |
| [docs/03_验收用例.md](docs/03_验收用例.md) | §10 是 v1.3 现行 AC-V13-01..12；§5A v1.2 历史 |
| [docs/04_实现与验收记录.md](docs/04_实现与验收记录.md) | 顶部 §10 是 v1.3；旧计数/旧 hash 为历史 |
| [docs/05_v1.2_两阶段筛选与拖放.md](docs/05_v1.2_两阶段筛选与拖放.md) | 仅 v1.2 历史，旧按钮已废弃 |

```text
src/KujialeJsonPostProcessor.Core/
  PostProcessor.cs   JsonPostProcessor: 规则/计划/原文 patch/复核/原子写/ScreenFile/PrepareModification/ExportPrepared
  RawJson.cs         Utf8JsonReader 严格解析并记录原始字节偏移
  Models.cs          ProcessingException、Summary、TargetDetail、ScreeningResult、PreparedModification、Text formatters
src/KujialeJsonPostProcessor.App/
  Program.cs         WinForms 启动、高 DPI、未处理异常
  MainForm.cs        拖放/选择、两个操作按钮状态机、ModifyNamesAsync、ExportAsync
  ScreeningReportForm.cs  只读筛选确认（取消/确认修改，蓝色待确认）
  ReportForm.cs      “修改报告 — 已完成，尚未导出”（退出，非成功落盘）
  ErrorDialog.cs     fail-closed 错误窗
  UiTheme.cs         颜色/字体/按钮禁用样式
tests/KujialeJsonPostProcessor.Tests/Program.cs
  自写 console harness；无参通用 20（4 skip）；传两参跑私有完整 24
```

## 3. Core 入口（现行）

- BuildOutputPath(input) → 同目录 后处理- + 原名；TryNormalizeKmfValue / MapModelName。
- ScreenFile(inputPath, clock=null) → ScreeningResult：只读；用于确认弹窗；不写盘。TargetDetail.PendingStatus = Changed ? “待改名” : “名称已符合”（仅预览；TargetDetail.Status 是最终“已修改/名称已符合”）。
- **PrepareModification(inputPath, clock=null, expectedInputSha256=null) → PreparedModification**：“确认修改”的纯内存步骤。expected 不等于当前原始字节 SHA-256 → ProcessingException Stage “确认筛选结果”，message 提示筛选后输入已变化、请重新点击“修改门板名称”后再确认，未写任何文件。校验/Plan/BuildPatchedBytes/VerifyGeneratedOutput 后返回 OutputBytes/Plan/hash/size/time/summary/targets；内部字段不暴露给 UI 随意改。**不得在 Prepare 里写文件**。
- **ExportPrepared(prepared, outputPath, clock=null) → ProcessingResult**：唯一落盘。非空路径、拒绝等于原 input 的路径（Stage 校验导出路径，message含不能与输入原文件相同）；核对内部 bytes/size/hash，再 WriteTempVerifyAndCommit。成功后 OverwroteExisting 反映存在；prepared 可重复导出、未被消费。失败旧目标保留，临时清理。
- ProcessFile(...) 仅为旧兼容包装 = PrepareModification + ExportPrepared；**v1.3 UI 不可调用它**，它仍会立即写盘。不要为了旧测试保留 UI 旧流程。
- ReportTextFormatter.ToPreparedText 是当前报告纯文本（“修改完成报告 — 尚未导出”，已写入磁盘：否）；ToScreeningText 标题“筛选报告 — 待确认修改”并说明确认只在内存；ToText/ToScreeningText 旧名保留兼容，不改旧 toText 语义别误用。

## 4. 不可破坏的不变量

### 4.1 业务规则（v1.1 基线）
- 主 paramModel 树递归 subModels；不处理 boolInterferenceModels/customAuxiliaries 等。
- 合格父：prodCatId 数值==498 且主 parameters[].simpleName=="KMFX"；不要按 name 找父。
- 直接子件才看 parameters[].name 与 ignoreParameters[].name 等于 KMFX；不把 simpleName/openDirection 当子命中；ignored 四态都不影响命中/值校验。
- modelName 包含“中间件”(Ordinal) 先排除，再对剩余目标校验 KMFX；排除项无效值不让整单失败。归一化接受整数0..4（“4.0”/“2e0”/“+3”/“-0.0”等），无效/冲突报错，双位置同值重复接受。固定映射不改。只改目标 modelName。
- 不用下标/ID 固定样本；汇总数字来自本次数据（回归基线366/10/16/12/6/6/5/1）。

### 4.2 字节与失败安全
- 禁止整份 JSON 重序列化回写；RawJson 原始字节区间只 patch 变化的目标 modelName 字面量。
- 临时文件必须同目录 GUID；写透（Flush true）→ 回读比较 → VerifyGeneratedOutput → 原子移动；失败清理 tmp、旧目标不动、输入不改、不要部分提交/静默跳过/自动重试。
- 错误阶段名：读取输入文件/解析输入 JSON/校验数据结构/校验目标 KMFX/确认筛选结果/校验导出路径/生成后处理副本/复核输出副本/写入临时文件/提交输出文件 等。ErrorDialog 必须显示阶段/原因/文件/对象；失败时不要给成功报告。

### 4.3 v1.3 交互（必须保持）
- MainForm 只创建两个操作按钮：_renameButton(Name btnRenameDoors) 与 _exportButton(Name btnExportFile)。不要恢复 _screenButton 或独立筛选门板按钮。
- 状态字段 _prepared (PreparedModification?)、_lastExportPath (string?)、BusyAction{None,Modifying,Exporting}。载入新文件/拖入有效新路径要清两者并只启用修改；导出禁用直到已确认内存结果。
- ModifyNamesAsync 点修改：后台 ScreenFile → 弹 ScreeningReportForm；取消/ Esc 不改不写；“确认修改”才清旧 _prepared/_lastExportPath，然后后台 PrepareModification(inputPath, expectedInputSha256: screening.InputSha256)。成功 _prepared=prepared、_outputPath=prepared.DefaultOutputPath，弹 ReportForm(prepared)（不是成功提交报告）。退出后状态“修改完成（尚未导出）…”并聚焦导出；失败清 _prepared 并 ErrorDialog，不写盘。
- ExportAsync：仅 _prepared 存在且 !_busy；SaveFileDialog seed=_lastExportPath ?? prepared.DefaultOutputPath；先拒绝 full==input；File.Exists 时自弹 Yes/No 默认 Button2=No；否不改；是才后台 ExportPrepared。成功必须保留 _prepared（可重复导出），设 _lastExportPath，显示“导出成功”+提示，再可导出；失败保留 _prepared；不得自动清空成功结果。只有重新选文件或确认新修改才替换。
- 拖动/文件选择共用 SelectFile。仅单文件、存在、.json（OrdinalIgnoreCase）；非法/多文件/文件夹保留旧选择+旧 _prepared。
- UpdateInteractiveState: renameEnabled=!busy&&hasFile；exportEnabled=!busy&&hasFile&&_prepared!=null；progress.Visible=_busy；AcceptButton 有 prepared/已就绪时为 export，否则 rename。
- 任何 UI 文案不能把“确认修改”说成已写入/已提交；修改报告必须显示“已写入文件：否”。只有导出成功是写盘结果。

## 5. 构建/测试/发布

要求 Windows 10/11 x64 + .NET 8 SDK。仓库根 powershell：

```powershell
dotnet build src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release
# 预期公开：RESULT: passed=20 failed=0 skipped=4
# 私有完整（仅本地有私有样本和旧版参考时，不要把文件/路径写进仓库）：
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release -- "<private-sample.json>" "<archived-v1.0-reference.json>"
# 预期完整：RESULT: passed=24 failed=0 skipped=0
dotnet publish src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release -r win-x64 --self-contained true -o release
```

- SDK 会多出未用的 WPF 原生 DLL；分发只保留 release\酷家乐JSON后处理.exe（release/ 已忽略，不提交）。csproj：PublishSingleFile/SelfContained/IncludeNativeLibrariesForSelfExtract=false/IncludeSourceRevisionInInformationalVersion=false。
- 本机维护者便携 SDK 与可写环境前缀在仓库外本地工作区 AGENTS；不是公开要求。工作区 exe 若继承 Low Mandatory Level 写入会 Access denied，可 icacls "<exe>" /setintegritylevel Medium。不要在测试中写原始输入。
- 改测试计数必须同步 README/docs/01/03/04/06 等。tests 的无参模式必须能公开独立跑，私有金标准缺参自动 skip。

## 6. 没做完别冒称

- v1.3 未重做真实鼠标从资源管理器拖拽（沿用 v1.2 拖放入口/事件验证），未在第二台干净机/断网复测，无代码签名。
- 过期输入只在 PrepareModification 单测合成 fixture 验证；未在 GUI 手工制造过期输入。输出和确认不要宣称超出这些验证的范围。
- 私有样本、真实客户名/路径、完整参考 JSON、截图、日志不入公开仓库。仓库外的私有验收资料只用于本地；不复制不链接进 docs。对将提交文件 grep 敏感路径后再 commit。

## 7. 当前交付事实（2026-12-16 v1.3.0）

- 功能改动完成后 commit 到 main，最终 commit hash 用 git log -1 查看（勿依赖文档写死的当前值）。公开仓库仅这些源文件/合成测试/脱敏文档；release 与私料被忽略。
- 最终 v1.3.0 发布 exe（仅本地 release，不入 Git）：62,640,876 字节，SHA-256 a439fff674f049b03be8929285643d6bac636e85b6932fec9b9cc9dd5b802002；FileVersion 1.3.0.0 / ProductVersion 1.3.0。
- 自动化：公开 20 passed / 0 failed / 4 skipped；私有完整 24 passed / 0 failed / 0 skipped；Release 构建 0 warning / 0 error。
- 真实 GUI（原始样本只读，最终独立 exe）：初始仅两操作按钮灰；载入只修改可用；点修改约0.7s弹筛选确认，取消不改不动；确认后约1.1s弹修改完成尚未导出且实读“已写入文件：否”，确认前后既有输出 mtime/hash及输入 hash 不变，无 tmp；退出报告导出启用；导出第一次、第二次新路径均成功，5719061字节、SHA-256 0eb23d447781e1cebd3afe30639907679b46d4fb32fdf20bf877b4038d6889ca；再导出到已存在路径出现覆盖确认（默认否），选是后“已覆盖”仍同 SHA；导出后结果仍保留可再导出。私有证据在仓库外验收记录/v1.3（12张截图+日志）。
- 上一代 v1.2.0（历史）：commit47765a3 拖放/筛选门板两步；v1.3 已替换其按钮流程，不要回退。