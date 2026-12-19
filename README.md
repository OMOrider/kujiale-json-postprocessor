# 酷家乐JSON后处理

**当前版本 v1.5.0**：Windows x64 的 C# / .NET 8 WinForms 自包含单文件桌面工具，对酷家乐对接 JSON 做门板 KMFX 规则化后处理。规则基线沿用 v1.1，拖放与双位置 KMFX 兼容沿用 v1.2，v1.3 将交互改为 **确认修改只在内存、导出才落盘，并允许重复导出**；v1.4 重排/美化界面（导出按钮在右下角紧邻“退出”）；v1.5 为直接子门板增加 **openDirection 回退兼容**（见下）。许可证：[MIT](LICENSE)。

> 新接手的 Agent：先读 [HANDOFF.md](HANDOFF.md)，再按其中顺序读 [AGENTS.md](AGENTS.md) 与 [handoff-baseline.json](handoff-baseline.json)，运行 `pwsh -NoProfile -File scripts\handoff-check.ps1` 自检；文件和私有资料的验证基线以该清单为准。

## 功能

- 选择或把单个 `.json` 直接拖入输入地址栏/主窗口；非 JSON、多文件、文件夹被拒绝并保留当前选择。
- 主窗口只有两个操作按钮：左下 **修改门板名称**；右下 **导出后处理文件** 紧邻 **退出**（最终一步放右侧收尾）。初始都禁用；载入后只“修改门板名称”可用。
- 点“修改门板名称”后自动弹出蓝头**筛选报告 — 待确认修改**：8 项动态汇总、目标门板与排除项明细、可复制筛选报告；用户可**取消**（不改任何东西）或**确认修改**。
- **确认修改不落盘**：确认后读取当前输入、校验筛选时的 SHA-256，在内存生成完整修改字节并重新解析/规则复核；随后弹出绿头**修改报告 — 已完成，尚未导出**，明确“已写入文件：否”，目标明细展示最终新名称与状态，可复制纯文本报告。
- 点**退出**关闭修改报告后，回主窗点**导出后处理文件**：系统保存对话框可改目录/文件名，默认是 `<输入目录>\后处理-<原文件名>`；目标已存在时先询问，默认不覆盖。导出是唯一写盘步骤；成功后待导出结果仍保留，可**反复导出相同结果**到同一或不同路径（可确认覆盖）。
- 导出采用“同目录 GUID 临时文件 → 写透 → 回读比较 → 重新解析/规则复核 → 原子移动”；写入失败/被占用 fail-closed，旧目标保持不动并清理临时文件。
- v1.4.0 界面改版：渐变品牌头/“K”徽标/KMFX 圆角徽章、圆角主卡片与流程条、圆角只读路径框（保留拖放高亮）、统一状态胶囊/提示条；筛选确认、修改未导出、错误对话框同步渐变头部与圆角汇总卡。控件名/可访问名/状态机与业务行为不变，详见 [v1.4 界面重排与美化](docs/07_v1.4_界面重排与美化.md)。
- 输入始终只读；原文定点替换仅改命中目标 `modelName` 的字节区间，保留 BOM、空白、转义与数字原写法（例如 1190.0）。零命中仍可确认生成与输入字节等价的结果并导出。
- 匹配：仅主 `paramModel` 树递归父模型（`prodCatId == 498` 且主 `parameters[].simpleName == "KMFX"`），只取直接子件；子件先合并 `parameters[].name == "KMFX"` 与 `ignoreParameters[].name == "KMFX"`（`ignored` 不影响判定）。**v1.5 新格式回退**：仅当两种 `name == "KMFX"` 都完全未命中时，才检查该直接子件的 active `parameters[]` 中 `name == "openDirection"` 且 `displayName == "开门方向"` 的项；若已存在名称 KMFX，则 `openDirection` 不参与，不改变旧结果的计数、来源或冲突判定。先排除 `modelName` 含“中间件”的子件，剩余按 0/1/2/3/4 映射左/右/上/下开门板、平板门。详见 [v1.5 兼容说明](docs/08_v1.5_openDirection回退兼容.md)。
- 动态统计，不固定样本数量、路径或 ID；错误阻塞弹窗显示阶段/原因/文件/对象，不自动跳过或重试。

## 构建、运行与测试

要求 Windows 10/11 x64、.NET 8 SDK。

```powershell
dotnet build src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release
dotnet publish src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release -r win-x64 --self-contained true -o release

# 公开默认：纯合成测试（预期 passed=21 failed=0 skipped=4）
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release

# 可选私有完整模式：本地提供真实样本与旧版归档参考（预期 passed=25 failed=0 skipped=0）
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release -- `
  "<private-sample.json>" "<archived-v1.0-reference.json>"
```

发布为 win-x64 自包含单文件；只分发 `release\酷家乐JSON后处理.exe`。SDK 可能额外输出本程序不用的 WPF 原生 DLL，可忽略/删除。exe 未签名，Windows 首次运行可能有 SmartScreen 提示，请自行核对哈希。

默认公开 21 项通用测试覆盖规则、openDirection 回退兼容、异常、安全写入、字节保真、只读筛选、内存 Prepare、重复导出；4 个私有金标准（v1.1 端到端、覆盖/确定性、全已符合/双前缀、v1.0 旧位置参考）无私有样本时自动跳过。完整 25 项已在维护者私有样本上通过（见实现记录）。

## 文档

- [需求规格（规则基线 + v1.3 交互 + v1.4 UI）](docs/01_需求规格.md)
- [界面流程与原型（v1.3 行为；v1.4 UI 见 07）](docs/02_界面流程与原型.md)
- [验收用例与样本基线](docs/03_验收用例.md)
- [实现说明与验收记录](docs/04_实现与验收记录.md)
- [v1.5 openDirection 回退兼容（当前规则增量）](docs/08_v1.5_openDirection回退兼容.md)
- [v1.4 界面重排与美化（当前 UI）](docs/07_v1.4_界面重排与美化.md)
- [v1.3 确认不落盘与重复导出（行为基线）](docs/06_v1.3_确认不落盘与重复导出.md)
- [v1.2 两阶段筛选与拖放（历史）](docs/05_v1.2_两阶段筛选与拖放.md)
- [HANDOFF.md](HANDOFF.md)（新 Agent 10 分钟接手启动卡、阅读顺序）
- [handoff-baseline.json](handoff-baseline.json)（机器可读基线；`scripts/handoff-check.ps1` 读取）
- [AGENTS.md](AGENTS.md)（接手 / 开发 / 发布说明）

## 公开仓库范围

本仓库只含可公开源码、合成测试和脱敏文档。真实客户方案 JSON、完整参考文件、界面验收截图、本机路径及未脱敏原稿不入库；真实参考输出按要求归档为私有资料中的 `后处理-参考输出.json`（不公开）。`release/` 被忽略，仅本地分发。

**v1.5.0 最终发布 exe**（本地 `release\酷家乐JSON后处理.exe`，不入 Git）：62,644,847 字节，SHA-256 `4a7b1274e000b1f2dac4e9f58cdaf310685529fbf73ffefb3b440fe350478758`，FileVersion 1.5.0.0 / ProductVersion 1.5.0。v1.4.0 的 62,644,623 字节 / ae110230… 为上一版历史。
