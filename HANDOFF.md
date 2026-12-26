# HANDOFF — 新 Agent 接手启动卡

> 最后整理：2026-12-26（v2.1.0 桌面视觉与产品文案升级）　代码基线：**v2.1.0**　已验证代码提交：`0675dbe7f5cf4a5eca087c365e9caa3ef65e3909`（应用/界面代码仍为 `91134df28a1ea0e108e62f590e4569b49c98443d`；`0675dbe` 只修 CI 环境敏感的窗口断言）。之后若有只改文档/交接材料的提交，当前 HEAD 用 `git log -1` 查。
> 本文是接手入口；完整约束仍以 [AGENTS.md](AGENTS.md) 为准。用户的新要求 > 仓库内现行规则/测试/代码 > 历史文档。若不同来源矛盾，先停下向用户报告，不要凭印象猜。

## 0. 先记住这 9 条

- 产品：Windows x64、C# / .NET 8 WinForms、自包含单 exe「**拆单JSON后处理**」；v2.0.0 起由旧名「酷家乐JSON后处理」更名。公开仓库 <https://github.com/OMOrider/kujiale-json-postprocessor>，MIT。
- **单窗口顶部双导航（v2.0.0 起；v2.1.0 为当前视觉）**：默认「修改门板名称」，同级标签「修正材质字段」；两个常驻工作区切换保留双方现场，任一忙碌时禁止切换/退出、拖放只属于门板页。当前入口/视觉见 [docs/12](docs/12_v2.1.0_桌面视觉与文案升级.md)，结构基线见 [docs/11](docs/11_v2.0.0_改名与顶部双导航.md)。旧 v1.6 的主窗链接 + 模态文本窗已删除，不要恢复 footer 布局中的退出或旧链接。
- 「修改门板名称」仍沿用 v1.3 状态机：载入 JSON →「修改门板名称」→“筛选报告 — 待确认修改”（取消/确认修改）→“修改报告 — 尚未导出”（标题“修改完成，尚未导出”）→「关闭报告」→右下「导出后处理文件」。**确认只在内存；导出是唯一写盘步骤**；可重复导出；覆盖已有目标先 Yes/No 默认否。
- 材质合同（docs/10 仍现行，入口/窗封装由 docs/11 覆盖）：只把数组内连续 `[旧基材, 品牌_花色, ""]` 改成 `[品牌/花色, 品牌, 花色]`（按第一个 `_` 拆、两个非空段、仅长度不修剪；重复属性名的每个出现值都算）；原文其他内容不动；纯内存不写文件，只有「复制结果」写剪贴板。
- 匹配父：主 paramModel 树递归，`prodCatId == 498` 且主 `parameters[].simpleName == "KMFX"`；只取其直接 subModels。
- 子件主命中：`parameters[].name == "KMFX"` 或 `ignoreParameters[].name == "KMFX"`（`ignored` 无关），先排除 `modelName` 含“中间件”，0/1/2/3/4→左/右/上/下开门板/平板门。
- **v1.5 窄回退**：只有两种 name==KMFX 都为 0 时，才扫直接子件 active `parameters[]` 的 `name=="openDirection"` 且 `displayName=="开门方向"`；只要有任何 KMFX 主命中，openDirection 完全不参与。
- 输入只读；只 patch 命中目标 `modelName` 的原始 UTF-8 字节区间（禁止整份重序列化）；临时写入→写透→回读→复核→原子移动。v1.5.1 身份/精确数值/不覆盖加固仍在（见 docs/09）。v1.6 材质严格 UTF-8/JSON、原文区间 patch、失败清结果、过期输入丢弃、显式复制仍必须保持。
- 当前 UI（v2.1.0）：84px 品牌头/60px 顶部导航，紧凑居中的门板任务卡，UiButton 主题与 DialogHeader/SummaryStrip 统一对话框；已删除旧 badge「两个独立工作区」与 idle hint「切换时各自现场保留」。`MainForm` 仅外壳；`DoorRenameWorkspace` 是文件流程，`MaterialTextWorkspace` 是材质工作区。Window ClientSize1100×780，MinimumSize **900×760**（620会把顶部导航下的门板默认导出框挤没，勿降）；顶栏按钮 Name `btnNavDoorRename`/`btnNavMaterialText`/`btnExit`；全局退出只在顶部。真实方案、参考输出、截图、本机路径只在仓库外，绝不入库。

## 1. 接手的前 10 分钟（先不要改代码）

在仓库根目录执行只读/可复核步骤：

```powershell
git status --short --branch
git log -3 --oneline
Get-Content -Raw -Encoding UTF8 .\handoff-baseline.json
pwsh -NoProfile -File .\scripts\handoff-check.ps1
```

`handoff-check.ps1` 默认会：检查必需文件、版本、Markdown 本地链接、Git 状态、可选 release exe、再跑公开测试（预期 `RESULT: passed=37 failed=0 skipped=4`）。新克隆没有忽略的 release exe 正常；有该 exe 时可加 `-RequireRelease -RequireClean` 严格验收。没有 `dotnet` 在 PATH 时用 `-Dotnet <完整dotnet路径>`。本机维护者可在本地工作区用便携 SDK；当前机器仓库目录 ACL 不能写 obj，实际构建/测试/publish 用仓库外镜像（未改 ACL）。v2 真实材质样本用 `scripts/verify-material-sample.ps1 -Dotnet <dotnet> -Before <仓库外before> -After <仓库外after>`，只输出脱敏计数。

若脚本报 `[FAIL]`：停下，把失败项原样告诉用户；不要用删文件、改期望值或跳过测试让结果变绿。若仅 `[WARN]`（例如工作树已有未提交修改/干净克隆无 release exe），说明这是正常差异，不要顺手 reset。

然后按下面顺序读。**读完后先向用户做 4 句接管复述**：①产品与版本；②当前正确流程（顶部双工作区）；③三条最易破坏的不变量；④哪些已验证、哪些没验证。未得到新的修改要求前不要动手。

## 2. 复读顺序（别从最旧文档开始）

| 顺序 | 位置 | 为什么读 / 注意 |
|---:|---|---|
| 1 | [AGENTS.md](AGENTS.md) | **最高优先级操作约束**：规则、v1.3 状态机、v2.1.0 当前视觉/文案、顶部双工作区结构、busy/隔离、v1.5.1 安全、v1.6 材质合同、命令、隐私、当前哈希。先完整读完。 |
| 2 | [handoff-baseline.json](handoff-baseline.json) | 机器可读基线：版本、测试数、release SHA、私有基线哈希。被脚本直接读取。 |
| 3 | [docs/12_v2.1.0_桌面视觉与文案升级.md](docs/12_v2.1.0_桌面视觉与文案升级.md) | **v2.1.0 当前呈现层增量（入口）**：全 App 视觉/文案改版、主题 tokens、UiButton、DialogHeader/SummaryStrip、紧凑门板任务卡、hint 只 busy 显示、37/4 公开回归、最终 v2.1.0 发布事实与未验证项。 |
| 4 | [docs/11_v2.0.0_改名与顶部双导航.md](docs/11_v2.0.0_改名与顶部双导航.md) | **v2.0.0 双导航结构基线（仍现行）**：新品牌/顶部双导航/两常驻工作区、busy 守卫、最小 900×760、旧视觉/旧文案与 v2.0.0 哈希为当时事实（现由 docs/12 覆盖）。 |
| 5 | [docs/10_v1.6_粘贴JSON材质字段修正.md](docs/10_v1.6_粘贴JSON材质字段修正.md) | **v1.6 材质合同（仍现行）**：精确三元组、重复属性/严格失败/显式复制状态、真实样本回放；35/4 与 TextBatchForm/链接为当时历史（已由 docs/11 覆盖）。 |
| 6 | [docs/09_v1.5.1_安全与发布加固.md](docs/09_v1.5.1_安全与发布加固.md) | **v1.5.1 文件流程安全基线**：原文件身份、精确数值、原子不覆盖、清理反馈；26/4 为历史。 |
| 7 | [README.md](README.md) | 对外首页（v2.1.0）：新 hero + 两张合成数据真实 UI 截图，按修改门板名称/修正材质字段两条路径给步骤与写盘边界，再给运行/构建与少量文档入口；验证基线/接手细节见正式文档。 |
| 8 | [docs/08_v1.5_openDirection回退兼容.md](docs/08_v1.5_openDirection回退兼容.md) | 业务规则增量：新格式为何0筛选、窄回退、4目标基线；测试数/exe是当时历史。 |
| 9 | [docs/07_v1.4_界面重排与美化.md](docs/07_v1.4_界面重排与美化.md) | v1.4 历史 UI 主题/对话框；其 footer 位置/尺寸/品牌/视觉已被 v2.0.0 顶部双导航与 v2.1.0 当前视觉替代，旧计数只是当时值。 |
| 10 | [docs/06_v1.3_确认不落盘与重复导出.md](docs/06_v1.3_确认不落盘与重复导出.md) | 交互/API 契约核心：Prepare→Export、取消、重复导出、失败保护（v1.5.1 覆盖见 docs/09，文本见 docs/10，外壳见 docs/11，视觉见 docs/12）。 |
| 11 | [docs/01_需求规格.md](docs/01_需求规格.md)、[docs/02_界面流程与原型.md](docs/02_界面流程与原型.md)、[docs/03_验收用例.md](docs/03_验收用例.md)、[docs/04_实现与验收记录.md](docs/04_实现与验收记录.md) | 需求/用例/验收总表。顶部有现行覆盖声明；旧计数/旧按钮/旧哈希只作历史。 |
| 12 | [docs/05_v1.2_两阶段筛选与拖放.md](docs/05_v1.2_两阶段筛选与拖放.md) | **仅历史**：早先“筛选门板/修改”两按钮已废弃，拖放入口与 v1.1 双位置 KMFX 规则仍延续。 |

README 首页已按 beautify-github-readme 做 README-mode 优化：hero（[hero](assets/readme/hero.svg)）是「拆」徽章/v2.1.0 tokens/两项处理示例，配两张公开合成截图 [preview-door](assets/readme/preview-door.png)、[preview-material](assets/readme/preview-material.png)；「修正材质字段」另有用户要求加入的两张晨丰前后对比（仅遮罩右上账号名）：[处理前 material-before](assets/readme/material-before.png) 与说明在开头，然后“处理界面”截图/步骤，最后是 [粘贴回晨丰后的结构 material-after](assets/readme/material-after.png)；[workflow](assets/readme/workflow.svg) 是修改门板名称五步/关闭报告/唯一写盘边界，色值对齐 v2.1。`audit_readme.py` PASS；GitHub Markdown API GFM 的 980px/360px 本地预览六图加载、无页面横向溢出（仅 pre 内长代码可横滚）。未在远端 GitHub 实机复查；维护约束见 AGENTS §4.5。

### 源码阅读路线

1. `tests/KujialeJsonPostProcessor.Tests/Program.cs`：自写 console harness；先看 Main 的测试名清单，再看素材/主流程断言。v2 shell 回归在 `TextBatchFormTests.cs`：`TestMainFormTopNavigationAndInitialState`、`TestMainFormWorkspaceIsolationPreservesState`、`TestMainFormDoorBusyBlocksNavigationAndClose`（含真实 `ModifyNamesAsync` 门控）。
2. `src/KujialeJsonPostProcessor.Core/PostProcessor.cs`：`ScreenFile`（只读）→ `PrepareModification`（纯内存）→ `ExportPrepared`（唯一落盘）；匹配入口 `FindKmfMatches` 的 v1.5 窄回退、`ValidateTargetKmf` 共用。`RawJson.cs` 严格解析+原始字节区间；`Models.cs` 结果/报告模型。
3. `src/KujialeJsonPostProcessor.App/MainForm.cs` 是 v2 外壳（顶部双导航、两常驻工作区 visible 切换、busy 守卫、FormClosing、AcceptButton）。`DoorRenameWorkspace.cs` 保存原文件流程（`_prepared/_lastExportPath/BusyAction`，默认导出优先），`MaterialTextWorkspace.cs` 是材质工作区（严格 stale/busy/显式复制）；`ScreeningReportForm.cs`、`ReportForm.cs`、`ErrorDialog.cs` 是对话框，`UiTheme.cs` 主题。
4. 材质核心 `MaterialTextProcessor.Process`（纯内存规则/补丁/复核，RawJsonObject.AllProperties 扫同名重复属性）→ `MaterialTextWorkspace`；测试 `MaterialTextTests.cs`、`TextBatchFormTests.cs`、真实样本 `MaterialSampleVerification.cs`。

## 3. 最容易被后来者踩坏的约束

- **不要重排成“确认即写盘”**：确认只显示“修改完成，尚未导出 / 已写入文件：否”；关闭报告只关窗，不自动导出；只有 SaveFileDialog 确认后的 `ExportPrepared` 才写。成功后待导出结果保留，可反复导出。
- **不要改回全量 JSON 序列化**：`RawJson` 原始字节 patch 是字节保真的关键（BOM、空白、转义、`1190.0` 等原写法必须保留）。临时文件同目录 GUID、Flush(true)、回读比较+规则复核、原子移动、失败清理。
- **不要弄反 v1.5 优先级**：`name==KMFX` 任一处存在就完全不用 active openDirection；不可用 `simpleName==KMFX` 替子件命中；中间件先排除；只改目标 modelName；不改父/ID/其他字段。
- **不要回退当前外壳与视觉**：顶部两个同高同级 tab 常驻（结构自 v2.0.0），默认门板页、切换保留现场；任一 busy 禁切页/退出/关窗；active busy tab 保持选中态，`AcceptButton=null`。v2.1.0 的 84/60px 头、自绘 UiButton、DialogHeader/SummaryStrip、紧凑居中门板卡与短产品文案是当前视觉；不要恢复旧 badge「两个独立工作区」/idle hint「切换时各自现场保留」、v1.4 footer 的退出/旧 v1.6 linkTextBatchMode/TextBatchForm，也不要把最小改回900×620。门板页 `FocusInitial` 应去默认主操作（prepared→export），空材质输入不回禁用的 process 默认。
- 界面文案不能把“确认修改”说成已写入；修改报告必须显示“已写入文件：否”。改 UI 要真实消息循环截图/渲染检查（合成输入、仓库外）；改规则/计数要同步测试、README/docs/AGENTS/**handoff-baseline.json**，完成后重新 publish、更新版本与哈希，commit + push。
- **v2 材质工作区必须纯内存独立**：`MaterialTextProcessor` 只按连续三元组/原字节区间 patch，不按名称/ID/索引；严格 UTF-8/JSON 失败、无命中 0 组、二次处理幂等。复制只有显式按钮才写剪贴板；忙时禁止重入/编辑/复制/切页，输入变化/失败清旧结果并恢复提示，不能把过期结果显示成当前输入。内部测试注入 only `ScreenFileOverride/ConfirmScreeningOverride` 默认 null，生产仍真实 ScreenFile/筛选窗口。
- **README 展示资产不等于产品 UI**：SVG 中的方向映射、流程和写盘边界必须与现行代码一致；hero/workflow 文字已按 v2.1.0 同步，但未重新做远端 GitHub 预览。别把验证基线塞回 README。

## 4. 已验证基线（2026-12-26，v2.1.0）

| 项 | 值 |
|---|---|
| 最终 release exe（被 .gitignore 忽略，本地 `release/拆单JSON后处理.exe`） | v2.1.0：**66,388,789 字节**；SHA-256 `7b737877a93e2f6a5b33d3f187ed672667a753b73480815d3a77f6834cb8125d`；FileVersion 2.1.0.0 / ProductVersion 2.1.0；ProductName/FileDescription「拆单JSON后处理」。旧 v2.0.0 exe 已备份到仓库外，release 目录只此一个 exe。 |
| 公开无参测试（纯合成，不需私有） | **37 passed / 0 failed / 4 skipped**；完整两参逻辑注册 **41**，无旧 KMFX 私有 fixture 未重跑。 |
| v2.1.0 真实窗口渲染（仓库外临时 WinForms 预览） | `Application.Run` 真消息循环 + DrawToBitmap（合成输入）13 张：默认空态、材质输入/成功/错误、已载入、prepared（导出聚焦）、900×760 最小两页、材质忙碌、筛选报告默认/最小 980×640、修改报告、错误窗。顶部去 meta copy、紧凑居中门板卡、按钮主次、统一对话框逐项看过；最小报告八格 heading 断行已缩短标签后复拍。非手工真实点击，截图未入库。 |
| 发布 exe 启动冒烟 | Start-Process 后主窗口句柄非零、标题「拆单JSON后处理」、Responding=True；CloseMainWindow 后正常退出（ExitCode 0）。无文件操作；未做手工两页点击/系统剪贴板端到端。 |
| 真实材质样本独立回放（仓库外，不入库） | `MATERIAL SAMPLE PASS: groups=7 strings=21`：21个内部补丁独立重建一致；三份结构一致；21目标输出符合规则；其他 token 原文保持（忽略 after numeric307差异）；二次处理0组逐字节一致。 |
| 私有完整回归（旧样本/归档参考） | v1.5.0 历史 25/0/0；v2.1.0 41 逻辑注册未重跑（无旧 KMFX 私有 fixture），不得声称通过。 |
| 历史 v2.0.0 exe | 66,387,276 字节；SHA-256 `93a3ba076237017930da4b51547424487c304c9e7734b04fe17ea5740e52ea34`；FileVersion 2.0.0.0 / ProductVersion 2.0.0；代码提交 `89b658080e279ad1d9c2a4aff95cec7b5f027fda`；旧视觉/旧文案已由 docs/12 覆盖。 |
| 历史 v1.6.0 exe | 66,385,194 字节；SHA-256 `37c2c9e6389bc5d7f05c5c0d7c8b7d27091554c0b275b8fc3398159841d94011`；FileVersion 1.6.0.0 / ProductVersion 1.6.0。公开 35/0/4、完整注册 39 未重跑；旧窗口/剪贴板手动冒烟因审批超时未做。 |

v2.1.0 验证补充：干净工作区镜像 Release build 0 warnings/0 errors；公开 37/0/4、真实样本 7/21 在最终代码后重跑通过。预览为仓库外 Application.Run 真实消息循环 + DrawToBitmap 的合成数据渲染；发布 exe 做了真实启动/响应/正常关闭冒烟。因本工作站仓库目录 ACL 不能写 obj，实际构建/测试/回放/publish 全在工作区外可写镜像执行；未改 ACL。详见 docs/12。 README 首页随后按 skill 做 docs-only 重排/配图：官方 audit PASS，GitHub API GFM 本地 980/360 预览通过；不改 App 版本/exe/测试。 GitHub Actions windows-latest 整套 workflow 已实际通过（2026-12-26 run 51924174714，commit `0675dbe7f5cf4a5eca087c365e9caa3ef65e3909`）：build/public suite/publish/handoff 全 success；首跑发现 1024×768 runner 将窗口最小高度夹为 900×718，测试改为实际最小窗口下检查门板两个路径框可见，仅改测试。

确知未覆盖：v2.1.0 私有完整金标准（41注册）未重跑；无真实手工逐页点击、逐项 hover 或系统剪贴板端到端（仅发布 exe 启动/响应/关闭冒烟与仓库外 Application.Run 预览）；125%/150% 高 DPI 实机、第二台干净机/断网、代码签名、真实鼠标从 Explorer 拖拽未验。旧 v1.5.1/v1.6.0 的验证状态不是当前。v1.5.1 SmartScreen 发布 exe 阻断历史见 docs/09。

## 5. 需要变动时的最短闭环

1. 复述需求/约束并确认；保留 v1.3 状态机、v1.5 规则优先级、v1.5.1 文件流程安全、v1.6 材质合同、v2.0.0 顶部双导航/隔离与 v2.1.0 当前视觉/文案（docs/12）。
2. 改最小范围；先补合成测试（不依赖私有样本）。主 shell 三回归+真实 async 门控是 v2 的必跑。
3. 跑公开测试；如有维护者私有资料，另跑完整回归/GUI 验证；不要修改原始输入或既有默认输出文件。
4. 行为/产品 UI 变化时更新 App csproj Version/FileVersion、相关 docs/AGENTS/HANDOFF、**handoff-baseline.json**（README只在影响上手指南时精简同步），publish 后更新 exe 大小/SHA；纯文档/README 资产更新不改版本/哈希，但仍同步交接说明与必需文件清单。
5. `git diff --check`；检查新增文档无真实路径/客户名；commit + push。推送代理不通时仅对单次命令覆盖，不改全局配置。

```powershell
dotnet build src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release
dotnet publish src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release -r win-x64 --self-contained true -o release
pwsh -NoProfile -File scripts\verify-material-sample.ps1 -Dotnet <dotnet> -Before "<repo-external-before.json>" -After "<repo-external-after.json>"
# 分发只保留 release\拆单JSON后处理.exe；release 不入 Git。材质样本回放只输出计数，不打印值/路径。
```

默认抓取远端前，先读本机工作区的本地 AGENTS（若有）了解便携 SDK/环境/私有路径；不要把那些本机路径粘贴进公开仓库。
