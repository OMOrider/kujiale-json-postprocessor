# HANDOFF — 新 Agent 接手启动卡

> 最后整理：2026-12-26（v1.6.0 材质文本修正）　代码基线：**v1.6.0**　已验证代码提交：`03c956f38373bf526c508e5589a8a41b85492d43`。之后若有只改文档/交接材料的提交，当前 HEAD 用 `git log -1` 查。
> 本文是接手入口；完整约束仍以 [AGENTS.md](AGENTS.md) 为准。用户的新要求 > 仓库内现行规则/测试/代码 > 历史文档。若不同来源矛盾，先停下向用户报告，不要凭印象猜。

## 0. 先记住这 9 条

- 产品：Windows x64、C# / .NET 8 WinForms、自包含单 exe「酷家乐JSON后处理」；公开仓库 <https://github.com/OMOrider/kujiale-json-postprocessor>，MIT。
- 当前行为：载入 JSON →「修改门板名称」→“筛选报告 — 待确认修改”（取消/确认修改）→“修改报告 — 已完成，尚未导出” →「退出」→「导出后处理文件」。**确认修改只在内存；导出是唯一写盘步骤**；可重复导出同一结果；覆盖已有目标先 Yes/No 且默认否。
- **v1.6 独立文本模式**：主窗链接“粘贴 JSON：修正材质字段 →”打开独立文本窗；只把数组内连续 `[旧基材, 品牌_花色, ""]` 改成 `[品牌/花色, 品牌, 花色]`（按第一个 `_` 拆、两个非空段、仅长度不修剪；重复属性名的每个出现值都算），其他原文不动。纯内存不写文件，只有“复制结果”写剪贴板；KMFX 文件流程与原状态机不变。
- 主窗只有两个操作按钮（修改门板名称、导出后处理文件）和退出；**导出按钮在右下紧邻退出**（v1.4 视觉，v1.5 只把两张报告表的 KMFX 位置列 174→220）。不要恢复早期独立“筛选门板”按钮。
- 匹配父：主 paramModel 树递归，`prodCatId == 498` 且主 `parameters[].simpleName == "KMFX"`。只取其直接 subModels。
- 子件主命中：`parameters[].name == "KMFX"` 或 `ignoreParameters[].name == "KMFX"`（`ignored` 无关），先排除 `modelName` 含“中间件”，0/1/2/3/4→左/右/上/下开门板/平板门。
- **v1.5 窄回退**：只有两种 name==KMFX 都为 0 时，才扫直接子件 active `parameters[]` 的 `name=="openDirection"` 且 `displayName=="开门方向"`；只要有任何 KMFX 主命中，openDirection 完全不参与。来源标 `parameters[i].openDirection`。
- 输入只读；只 patch 命中目标 `modelName` 的原始 UTF-8 字节区间（禁止整份重序列化）；临时写入→写透→回读→复核→原子移动。v1.5.1 Prepare 从同一句柄捕获原文件卷序列号+文件索引并随结果保存，Export 同时防保存原身份及当前输入路径的别名；UI 未经确认的目标以 `allowOverwrite:false` 原子 Move，不能检查后新出现就覆盖。清理失败会给出临时路径，提交异常标未知状态，不给绝对无残留保证。
- 真实方案、参考输出、截图、本机路径都只在仓库外的私有资料；公开仓库只有源码、合成测试、脱敏文档和 `assets/readme/` 下可公开的纯 SVG 展示资产。绝不把私有 JSON 或截图复制/链接进仓库。

## 1. 接手的前 10 分钟（先不要改代码）

在仓库根目录执行只读/可复核步骤：

```powershell
git status --short --branch
git log -3 --oneline
Get-Content -Raw -Encoding UTF8 .\handoff-baseline.json
pwsh -NoProfile -File .\scripts\handoff-check.ps1
```

`handoff-check.ps1` 默认会：检查必需文件、版本、Markdown 本地链接、Git 状态、可选 release exe、再跑公开测试（预期 `RESULT: passed=35 failed=0 skipped=4`）。新克隆没有被忽略的 release exe 是正常情况；有该 exe 时可加 `-RequireRelease -RequireClean` 严格验收。没有 `dotnet` 在 PATH 时用 `-Dotnet <完整dotnet路径>`。本机维护者可运行本地工作区的 `交接启动检查.ps1`（自动配便携 SDK/私有基线路径）。v1.6 真实材质样本用 `scripts/verify-material-sample.ps1 -Dotnet <dotnet> -Before <仓库外before> -After <仓库外after>`，只输出脱敏计数。

若脚本报 `[FAIL]`：停下，把失败项原样告诉用户；不要用删文件、改期望值或跳过测试让结果变绿。若仅 `[WARN]`（例如工作树已有未提交修改/干净克隆无 release exe），说明这是正常差异，不要顺手 reset。

然后按下面顺序读。**读完后先向用户做 4 句接管复述**：①产品与版本；②当前正确流程；③三条最易破坏的不变量；④哪些已验证、哪些没验证。未得到新的修改要求前不要动手。

## 2. 复读顺序（别从最旧文档开始）

| 顺序 | 位置 | 为什么读 / 注意 |
|---:|---|---|
| 1 | [AGENTS.md](AGENTS.md) | **最高优先级操作约束**：规则、v1.3 状态机、v1.4 布局、v1.5.1 安全、v1.6 纯文本材质模式、命令、隐私、当前哈希。先完整读完。 |
| 2 | [handoff-baseline.json](handoff-baseline.json) | 机器可读基线：版本、测试数、release SHA、私有基线哈希。被脚本直接读取。 |
| 3 | [docs/10_v1.6_粘贴JSON材质字段修正.md](docs/10_v1.6_粘贴JSON材质字段修正.md) | **v1.6 当前增量**：材质三元组精确合同、重复属性/严格失败/显式复制状态、35/4 公开回归、真实样本回放、v1.6.0 发布与未验证项。 |
| 4 | [docs/09_v1.5.1_安全与发布加固.md](docs/09_v1.5.1_安全与发布加固.md) | **v1.5.1 文件流程安全基线**：原文件身份、精确数值、原子不覆盖、清理反馈；26/4 为当时历史。 |
| 5 | [README.md](README.md) | 精简对外首页：定位、文件流程、材质粘贴模式、运行/构建与少量文档入口；验证基线/接手细节见正式文档。 |
| 6 | [docs/08_v1.5_openDirection回退兼容.md](docs/08_v1.5_openDirection回退兼容.md) | 业务规则增量：新格式为何0筛选、窄回退、4目标基线、最后实测。 |
| 7 | [docs/07_v1.4_界面重排与美化.md](docs/07_v1.4_界面重排与美化.md) | UI 主题与布局；其中旧计数/旧哈希只是 v1.4 当时值。 |
| 8 | [docs/06_v1.3_确认不落盘与重复导出.md](docs/06_v1.3_确认不落盘与重复导出.md) | 交互和 API 契约核心：Prepare→Export、取消、重复导出、失败保护（v1.5.1覆盖见 docs/09，v1.6文本覆盖见 docs/10）。 |
| 9 | [docs/01_需求规格.md](docs/01_需求规格.md)、[docs/02_界面流程与原型.md](docs/02_界面流程与原型.md)、[docs/03_验收用例.md](docs/03_验收用例.md)、[docs/04_实现与验收记录.md](docs/04_实现与验收记录.md) | 需求/用例/验收总表。它们有历史章节：认顶部“当前/覆盖条款”、§10–§12 与状态标注；不要把旧计数、旧按钮、旧哈希当当前。 |
| 10 | [docs/05_v1.2_两阶段筛选与拖放.md](docs/05_v1.2_两阶段筛选与拖放.md) | **仅历史**：早先“筛选门板/修改”两按钮已废弃，拖放入口与 v1.1 双位置 KMFX 规则仍延续。 |

README 的两张展示资产为 [assets/readme/hero.svg](assets/readme/hero.svg)（KMFX 0–4 → modelName）与 [assets/readme/workflow.svg](assets/readme/workflow.svg)（前四步不写盘、导出唯一写盘）。它们是确定性静态 SVG，不依赖脚本、外部字体或真实截图；维护约束与预览方法见 AGENTS §4.5。

仓库外的早期分析稿/清单/CSV 是 v0 草稿，不是现行规则；真实样本/截图/参考只用于本地回归，绝不进公开库。

### 源码阅读路线

1. `tests/KujialeJsonPostProcessor.Tests/Program.cs`：自写 console harness；先看 Main 的测试名清单，再看 `TestOpenDirectionFallback`、`TestPrepareInMemoryAndRepeatedExport`、`TestPrepareGuardAndExportFailures` 等断言，最快知道边界。
2. `src/KujialeJsonPostProcessor.Core/PostProcessor.cs`：`ScreenFile`（只读）→ `PrepareModification`（纯内存，先按 Screening input SHA 守卫）→ `ExportPrepared`（唯一落盘，路径守卫/复核/原子写）；匹配入口 `FindKmfMatches` 在 v1.5 加零主命中 openDirection 回退，`ValidateTargetKmf` 仍共用。`RawJson.cs` 负责严格解析+原始字节区间；`Models.cs` 是结果/报告模型。`ProcessFile` 只是旧兼容包装，v1.3+ UI 不再调用它。
3. `src/KujialeJsonPostProcessor.App/MainForm.cs`：拖放/选择、`_prepared`/`_lastExportPath`/`BusyAction`、`ModifyNamesAsync`、`ExportAsync`、按钮启用与焦点；`ScreeningReportForm.cs`（筛选确认）、`ReportForm.cs`（未导出报告）、`ErrorDialog.cs`（fail-closed 错误）、`UiTheme.cs`（当前主题/圆角）。
4. v1.6 材质文本：`MaterialTextProcessor.Process`（独立纯内存规则/补丁/复核）→ `TextBatchForm`（输入/输出/状态/显式复制）；`MainForm.OpenTextBatch` 只是入口，且 `RawJsonObject.AllProperties` 供重复属性名全量扫描。核心回归在 `MaterialTextTests.cs`、UI 状态在 `TextBatchFormTests.cs`、真实样本在 `MaterialSampleVerification.cs`。

## 3. 最容易被后来者踩坏的约束

- **不要重排成“确认即写盘”**：确认修改后只显示“已完成，尚未导出 / 已写入文件：否”；退出报告只关窗，不自动导出；只有 SaveFileDialog 确认后的 `ExportPrepared` 才写。成功后待导出结果保留，可反复导出。
- **不要改回全量 JSON 序列化**：`RawJson` 原始字节 patch 是字节保真的关键（BOM、空白、转义、1190.0 等原写法必须保留）。临时文件同目录 GUID、Flush(true)、回读比较+规则复核、原子移动、失败清理。
- **不要弄反 v1.5 优先级**：`name==KMFX` 任一处存在就完全不用 active openDirection；不可用 `simpleName==KMFX` 替子件命中；中间件先排除；只改目标 modelName；不改父/ID/其他字段。
- **不要恢复 v1.2 的独立筛选按钮**；v1.3/v1.4 的最终 UI 与状态机见 AGENTS §4.3/4.4。界面文案不能把“确认修改”说成已写入。
- 改 UI 要真实截图（初始/载入/筛选确认/未导出/退出后/导出成功/错误/最小宽度）；视觉证据只存私有。改规则/计数要同步测试、README/docs/AGENTS/**handoff-baseline.json**。改动前确认用户新要求；完成后重新 publish、更新版本与哈希，commit + push。
- **v1.6 文本窗必须纯内存独立**：`MaterialTextProcessor` 只按连续三元组/原字节区间 patch，不按名称/ID/索引；严格 UTF-8/JSON 失败、无命中 0 组、二次处理幂等。复制只有显式按钮才写剪贴板；忙碌时禁止重入/编辑/复制/关闭，输入变化/失败清旧结果并恢复提示，不能把过期结果显示成当前输入。详见 docs/10 §2–§3 与 AGENTS §4.6。
- **README 视觉资产不等于产品 UI**：只改 README 或 `assets/readme/` 不需要重发 exe，也不要借机改 App 版本、业务规则或测试期望。但 SVG 中的方向映射、流程和写盘边界必须与现行代码一致；变更后用 GitHub 内容宽度做 light/dark 与 360px 窄屏预览，并检查图片引用和 SVG 基础安全。

## 4. 已验证基线（2026-12-26，v1.6.0）

| 项 | 值 |
|---|---|
| 最终 release exe（被 .gitignore 忽略，本地 `release\酷家乐JSON后处理.exe`） | v1.6.0：66,385,194 字节；SHA-256 `37c2c9e6389bc5d7f05c5c0d7c8b7d27091554c0b275b8fc3398159841d94011`；FileVersion 1.6.0.0 / ProductVersion 1.6.0。v1.5.1 历史：66,374,856 字节 / SHA `eeb067ff…f0cc`。 |
| 公开无参测试（纯合成，不需私有） | 35 passed / 0 failed / 4 skipped（新增 5 核心 + 4 UI 材质文本回归，含重复属性名、转义代理项、stale+failure）；完整两参逻辑注册 39。 |
| v1.6 真实材质样本独立回放（仓库外，不入库） | `MATERIAL SAMPLE PASS: groups=7 strings=21`：21 个 internal 补丁独立重建一致；三份结构一致；21 个目标输出与参考同值且符合规则；其余 token 原文保持（after 的 307 个 numeric 差异忽略）；二次处理 0 组且逐字节一致。 |
| 私有完整回归（本地真实样本+归档参考；公开脚本可选传入） | v1.5.0 历史记录 25/0/0；v1.6 完整模式逻辑注册 39，但当前无旧 KMFX 私有 fixture 未重跑，不能声称通过。 |
| v1.5.0 历史新格式真实样本私有回归（不在公开库） | 86/4/8/8/4/4/4/0（扫描/父/直接子/命中/排除/目标/改名/已符合）；4目标：斜切平板门→左开门板、J型拉手门板-另加工→右开门板、平板门→左开门板、平板门→右开门板；v1.5.1 未重跑 |
| v1.5.0 历史新格式私有参考输出 | 1,499,818 字节；SHA-256 `64c653f7cfb8c7fcf236f3a5ea1eab4b9d4c144b01041a746bd422342c5c121a`（与当时真实 GUI 导出字节一致）；v1.5.1 未重跑 |
| 旧 v1.1 金标准参考 | 5,719,061 字节；SHA-256 `0eb23d447781e1cebd3afe30639907679b46d4fb32fdf20bf877b4038d6889ca` |

2026-12-19 的 README 视觉重设计（历史）只改对外文档并新增上述两张公开 SVG；当时 v1.5.0 代码、release 哈希与 21/25 测试基线未改变。随后同日把 README 精简为对外首页（保留两张图、映射一句、使用流程、运行/构建、简短文档入口），规则细节、验证基线、FAQ、接手索引、仓库范围移到对应正式文档；该精简仍为 docs-only，无版本/哈希/测试改动。v1.5.1 安全修复更新版本/哈希/计数，详见 docs/09 与 handoff-baseline.json。

v1.5.1 验证补充：Release build/publish 成功，发布目录仅单 exe，元数据匹配上表。尝试把发布 exe 以隔离 bundle 缓存启动时，Windows SmartScreen 扫描进程启动但未出现应用主窗口或解压缓存；随后已终止该扫描进程且无应用残留。因此不将 v1.5.1 发布 exe 的 GUI 启动列为已验证项；`.github/workflows/build-and-test.yml` 已加入仓库但未观察到远端 Actions 实跑结果。

确知未覆盖：v1.5.1 私有完整金标准（无私有 fixture 未重跑）、v1.5.1 发布 exe 的真实 GUI 启动（SmartScreen 扫描拦住冒烟）、真实鼠标从资源管理器拖拽、第二台干净机/断网、代码签名、GUI 手工过期输入（过期输入由单测覆盖）。不要把这些说成已通过。

v1.6.0 验证补充：Release build/publish 成功，发布目录仅单 exe，版本/大小/SHA 与上表及 docs/10 一致。公开 35/0/4 通过、真实样本 7/21 通过；独立 Kimi 只读复核指出的四项（重复属性名漏扫、仅空白品牌被过度拒绝、stale+failure 状态残留、转义孤立代理项异常类型）均已修复并补回归后重跑通过。实际构建/测试/回放/publish 因本工作站仓库目录 ACL 不能写 obj，全部用同步到工作区外的可写构建镜像执行；未改 ACL。

v1.6.0 确知未覆盖：真实窗口截图/系统剪贴板冒烟因桌面自动化对应用访问的审批请求超时、未获授权而未做（没有启动发布 exe，无截图）；STA 单测不等同于真实 GUI。旧 KMFX 私有完整金标准未重跑，第二台干净机/断网、代码签名、GitHub Actions 云端实跑仍未验证；v1.5.1 SmartScreen 发布 exe 阻断历史见 docs/09。

## 5. 需要变动时的最短闭环

1. 复述需求/约束并确认；保留 v1.3 交互、v1.4 布局、v1.5 规则优先级、v1.5.1 文件流程安全与 v1.6 材质文本精确合同。
2. 改最小范围；先补合成测试（不依赖私有样本）。
3. 跑公开测试；如有维护者私有资料，另跑完整回归/GUI 验证；不要修改原始输入或既有默认输出文件。
4. 行为/产品 UI 变化时更新 App csproj Version/FileVersion、相关 docs/AGENTS/HANDOFF、**handoff-baseline.json**（README 只在影响用户上手时精简同步），出版后更新 exe 大小/SHA；纯文档或 README 资产更新不写新版本、不改发布哈希，但仍需同步交接说明与必需文件清单。
5. `git diff --check`；检查新增文档无真实路径/客户名；commit + push。推送代理不通时仅对单次命令覆盖，不改全局配置。

```powershell
dotnet build src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release
dotnet publish src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release -r win-x64 --self-contained true -o release
pwsh -NoProfile -File scripts\verify-material-sample.ps1 -Dotnet <dotnet> -Before "<repo-external-before.json>" -After "<repo-external-after.json>"
# 分发只保留 release\酷家乐JSON后处理.exe（SDK 可能多给未用 WPF DLL）；release 不入 Git。材质样本回放只输出计数，不打印值/路径。
```

默认抓取远端前，先读本机工作区的本地 AGENTS（若有）了解便携 SDK/环境/私有路径；不要把那些本机路径粘贴进公开仓库。
