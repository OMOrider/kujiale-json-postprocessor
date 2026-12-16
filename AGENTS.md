# AGENTS.md — 给后续 agent 的接手说明

> 更新时间：2026-12-16　基线：v1.2.0 功能提交 `47765a3c29ee6f6cb86d175c80a6b2632ae225f2`。
> 这是本仓库对所有 coding agent / 维护者的入口。开始修改前读完本文件，再读 `docs/05_v1.2_两阶段筛选与拖放.md` 和 `README.md`。用户新的明确要求优先于本文件；改完行为要同步文档与测试。

## 1. 项目是什么

- Windows x64 桌面工具 **酷家乐JSON后处理**；C# / .NET 8 WinForms，自包含单文件 exe，MIT License。
- 功能：处理酷家乐对接 JSON 中的门板 `KMFX`（开门方向）→ 把命中的门板子部件 `modelName` 改为方向名称（左/右/上/下开门板/平板门）。
- 只读原文件，在同目录写 `后处理-<原文件名>.json`；只对改变的目标 `modelName` 做原文 UTF-8 字节区间替换，保留 BOM、空白、转义、数字原写法。
- v1.2.0 当前交互：`选择文件 或 拖入单个 .json → 筛选门板（只读预览） → 关闭预览 → 修改门板名称（写副本） → 处理报告 — 成功`。
- 公开仓库：<https://github.com/OMOrider/kujiale-json-postprocessor>。`release/`、真实数据、私有验收资料不进 Git。

## 2. 先读哪些文档

| 文档 | 用途 |
|---|---|
| [README.md](README.md) | 对外功能、构建、测试与目录 |
| [docs/05_v1.2_两阶段筛选与拖放.md](docs/05_v1.2_两阶段筛选与拖放.md) | **当前增量（最重要）**：拖放、只读筛选、待确认、SHA-256 守卫、v1.2 验收与最终 exe 哈希 |
| [docs/02_界面流程与原型.md](docs/02_界面流程与原型.md) | 当前 v1.2 界面状态机与线框 |
| [docs/01_需求规格.md](docs/01_需求规格.md) | 规则/数据契约；v1.1 基线 + v1.2 增量条目 |
| [docs/03_验收用例.md](docs/03_验收用例.md) | 验收基线；§5A 是 v1.2 新增用例 |
| [docs/04_实现与验收记录.md](docs/04_实现与验收记录.md) | 顶部是 v1.2 摘要；§1～§8 里 16/20 计数、旧哈希是 v1.1 历史，不要当当前值 |

## 3. 架构地图

```text
src/KujialeJsonPostProcessor.Core/
  PostProcessor.cs   JsonPostProcessor 规则/计划/原文 patch/临时文件+复核+原子提交/ScreenFile
  RawJson.cs         Utf8JsonReader 严格解析并记录原始字节区间的轻量 DOM
  Models.cs          ProcessingException、ReportSummary、TargetDetail/PendingStatus、ScreeningResult、ReportTextFormatter
src/KujialeJsonPostProcessor.App/
  Program.cs         WinForms 启动/高 DPI/未处理异常
  MainForm.cs        拖放、按钮状态机、ScreenDoorsAsync、ModifyNamesAsync
  ScreeningReportForm.cs  第一步蓝色待确认只读预览（8 卡/目标/排除/复制/关闭）
  ReportForm.cs      提交成功后绿色处理报告（8 卡/目标/排除/复制）
  ErrorDialog.cs     阻塞错误窗（阶段/原因/文件/对象）
  UiTheme.cs         颜色、字体、DataGridView/按钮样式（禁用主按钮灰底灰字）
tests/KujialeJsonPostProcessor.Tests/Program.cs
  自写 console harness；无参通用测试，两个参数时再跑私有金标准四项
docs/                 需求、界面、验收、实现、v1.2 增量
```

Core 公共入口（在 `PostProcessor.cs`）：
- `JsonPostProcessor.BuildOutputPath(string)` → 同目录 `后处理-` 前缀。
- `JsonPostProcessor.TryNormalizeKmfValue(string?, out int)` / `MapModelName(int)`。
- `JsonPostProcessor.ProcessFile(string inputPath, Func<DateTime>? clock = null, string? expectedInputSha256 = null)`：第二步写文件。
- `JsonPostProcessor.ScreenFile(string inputPath, Func<DateTime>? clock = null)`：第一步只读返回 `ScreeningResult`，**不创建/覆盖任何文件、不写临时文件**。
- `TargetDetail.PendingStatus`：筛选显示用计算属性（`Changed ? "待改名" : "名称已符合"`）。不要改 `Status`（`已修改/名称已符合`）的最终处理语义。

## 4. 不可破坏的业务不变量

### 4.1 匹配规则（v1.1 基线）

- 只走主树：顶层 `paramModel` 及递归 `subModels`；不处理 `boolInterferenceModels`、`customAuxiliaries` 等分支。
- 合格父模型：`prodCatId == 498` 且主 `parameters[]` 中 `simpleName == "KMFX"`（不能按 `parameters[].name == "KMFX"` 找父）。
- 子件只看合格父模型的**直接** `subModels`，不递归孙层。子件同时看 `parameters[].name == "KMFX"` 与 `ignoreParameters[].name == "KMFX"`；不把子件 `simpleName` 或 `openDirection` 当作命中。
- `ignored` 字段不参与命中/取值/校验（true/false/缺失/错型一律忽略它）。
- 先按 `modelName.Contains("中间件", StringComparison.Ordinal)` 排除，再校验剩余目标（被排除项的无效 KMFX 不能让全单失败）。
- 归一化：字符串按数值等价（`"4.0"`/`"4"` 等），只接受整数 0–4；`NaN`/无穷/小数/越界/非数值等 fail-closed。同目标多处 KMFX 合并两处，同值接受，冲突或无效报错。
- 映射：0 左开门板、1 右开门板、2 上开门板、3 下开门板、4 平板门。只改目标 `modelName`。
- 零目标正常成功：生成与输入字节相同的副本（可覆盖）；输入原名已带 `后处理-` 仍再加前缀（不自动去重）。

### 4.2 数据与写入安全

- **不要把整份 JSON 解析后再 `JSON.stringify`/重序列化**：会改写 `1190.0` 等数字字面量。用 `RawJson` 的原始字节区间，仅替换变化目标 `modelName` 的字面量。
- 生成“完整新字节 → 重新解析/规则复核 → 同目录 GUID 临时文件写透 → 回读比较 → 原子移动覆盖”；失败不覆盖旧目标、原输入不改、临时文件清理。
- `ProcessingException.Stage` 是中文阶段名（如 `读取输入文件`、`解析输入 JSON`、`校验数据结构`、`校验目标 KMFX`、`确认筛选结果`、`提交输出文件`）；错误窗应继续显示阶段/原因/文件/对象和“未写出/未改原文件”的保证。
- 不要吞异常、不要部分提交、不要自动重试、不要跳过失败对象。

### 4.3 v1.2 两步语义（新改动必须保留）

- **筛选门板** = 只读预览，弹“筛选报告 — 待确认”；**不能在里面写任何文件**。只有第二步提交成功后才能弹绿色“处理报告 — 成功”。
- 筛选显示 8 个汇总，其中第 7 个是“待改名数（计划）”；筛选后的空状态需要用户点“关闭预览”回到主窗，随后才启用“修改门板名称”。
- 第二步 `ModifyNamesAsync` 必须把筛选结果的 `InputSha256` 传入 `ProcessFile(expectedInputSha256: …)`；Core 在读完原始字节后比对当前 SHA-256（OrdinalIgnoreCase），不同则抛 `ProcessingException(Stage="确认筛选结果", …)`，不写任何文件。
- 修改成功、修改失败或重新选择/拖入另一个文件后都要清空 `_screening`：成功后重新只需“筛选门板”可用，不能跳过筛选直接再次修改。
- 拖放：主窗+输入框 `AllowDrop=true`；仅接受**恰好一个、存在、扩展名 `.json`（忽略大小写）**的 `FileDrop`。非法/多文件/文件夹/非文件拒绝且不改变当前选择和已有筛选；两条载入路径共用一个 `SelectFile`。
- 初始两按钮禁用并显示明显灰底；载入后只启用“筛选门板”；筛选完成关闭预览后才启用“修改门板名称”。`UiTheme.SetPrimaryAvailable` 负责禁用态视觉。

## 5. 构建与测试（在仓库根执行）

要求 Windows 10/11 x64 + .NET 8 SDK。

```powershell
dotnet build src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release
# 预期公开：RESULT: passed=18 failed=0 skipped=4 （4 个私有金标准自动 [SKIP]）

# 仅当本地有私有真实样本和旧版私有参考时（二者不入库，不要提交）：
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release -- `
  "<private-sample.json>" "<archived-v1.0-reference.json>"
# 预期完整：RESULT: passed=22 failed=0 skipped=0
```

- 不要为了测试把真实私有数据、客户名称、真实路径、截图/日志写进仓库；不要在没有私有样本时伪造私人金标准通过。改动测试计数时同步 README/docs/04/docs/05/docs/03。
- 样本基线（仅作回归期望，不是程序常量）：主树 366 / 合格父 10 / 直接子 16 / 命中 12 / 排除 6 / 最终目标 6 / 改 5 / 已符合 1。
- 变更业务规则或 UI 流程时：加/改合成测试 → 保持公开默认可跑 → 可选跑私有完整回归 → 更新相关 docs 与版本号（App csproj 的 Version/FileVersion）。
- 发布：`dotnet publish src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release -r win-x64 --self-contained true -o release`。SDK 会附带几个本程序不用的 WPF 原生 DLL；分发只保留 `release\酷家乐JSON后处理.exe`。`release/` 被 `.gitignore` 忽略，切勿 `git add -f` 二进制或私料。
- `.csproj` 刻意启用 `PublishSingleFile` / `SelfContained` / `IncludeNativeLibrariesForSelfExtract=false` / `IncludeSourceRevisionInInformationalVersion=false`（可复现）。改发布设置时重新确认真实单 exe。

## 6. 改动后检查清单

1. `dotnet build ... -c Release` 为 **0 warning / 0 error**。
2. 公开测试 **18 pass / 0 fail / 4 skip**；有私料时额外完整 **22 pass / 0 fail / 0 skip**。
3. 若改 GUI：至少实际走一遍 选择/拖放 → 筛选预览 → 关闭 → 修改 → 成功报告 → 关闭；确认只读阶段不写文件、成功后清空筛选。
4. `git diff --check`；`git status --short --untracked-files=all` 应只有你预期的源码/文档，不能有真实 JSON、截图、release/、临时目录。
5. 对将提交的全部文件搜敏感词/私人路径（客户名、样本名、家目录、token 等）。本仓库只允许脱敏通用示例与合成 fixture。
6. 更新 docs/README（数字、版本、行为/接口有变化时都要改）。提交并推送 `main`；不要 force push。

## 7. 当前交付事实（2026-12-16）

- v1.2.0 功能提交 `47765a3`（`feat: add drag-drop and two-step screening workflow`），已推 `origin/main`；上一功能提交 `0f7d855` 是产品更名。之后新增本 AGENTS 文档的提交只做导航。
- 最终 v1.2.0 自包含单 exe（本地 `release/`，不入 Git）：62,637,645 字节，SHA-256 `AC2AB1292EBD706231CA7C96647FB449CEF382ABA5E5003AF814A0E9126B353F`；FileVersion 1.2.0.0，ProductVersion 1.2.0。
- 自动化：公开 18 pass / 0 fail / 4 skip；完整 22 pass / 0 fail；另有拖放探针 15/15（合法单个 JSON 载入并只启用筛选；非 JSON/多文件/文件夹拒绝且保留旧选择）。
- 真实 GUI（原样本，只读输入）：筛选只读不写文件 → 关闭预览后修改可用 → 成功报告，8 汇总 366/10/16/12/6/6/5/1；保存输出字节仍 `0eb23d44…889ca`，输入哈希仍 `34ffcacb…f76aa`。私有截图/日志在仓库外私有验收资料 `验收记录/v1.2/`。
- 说明过的残余范围：拖放通过构造 FileDrop 调 MainForm 事件验证，未做真实鼠标从资源管理器拖拽的人工体验；过期输入由核心单测覆盖，未单独人工制造 GUI 过期输入；未在第二台干净机或断网复测、无代码签名。避免把“已测”说成“全部人工走通”。

## 8. 目录/隐私边界速记

- 本仓库是公开仓库，只放源码、合成测试、脱敏文档。`release/` 的 exe 本地可用但不跟踪。
- 私有验收资料在仓库外的维护者本地目录（真实样本参考、旧版参考、截图、日志、未脱敏原稿）——**绝不复制进公开仓库**。
- 早期草稿/分析区是独立本地工作区，也有指向本仓库的 AGENTS.md；不要把那里旧的 JSON 分析文档当成当前规则/实现。
