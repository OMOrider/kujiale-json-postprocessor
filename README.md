# 酷家乐JSON后处理

<sub>Windows x64 · C# / .NET 8 · WinForms · 自包含单文件 exe · [MIT License](LICENSE)</sub>

一个本地桌面工具：对酷家乐对接 JSON 中符合条件的门板子件，按 KMFX 开门方向规则化修改 `modelName`，然后导出为同目录副本。**输入只读；确认修改只在内存中完成，只有导出处才写盘。**

**当前版本：v1.5.0**，本版增加了直接子门板的 `openDirection` 回退兼容（见[规则速览](#规则速览)）。

> **新 Agent / 接手开发者**：先读 [HANDOFF.md](HANDOFF.md) → [AGENTS.md](AGENTS.md) → [handoff-baseline.json](handoff-baseline.json)，然后运行 `pwsh -NoProfile -File scripts\handoff-check.ps1`。完整阅读顺序与不可破坏约束见 HANDOFF/AGENTS。

## 流程一览

```text
选择 / 拖入单个 JSON
        ↓
修改门板名称 → 筛选报告（待确认修改）─ 取消：不修改、不写盘
        ↓ 确认修改
修改报告（已完成，尚未导出）→ 退出
        ↓
导出后处理文件 → 成功（结果保留，可重复导出）
```

1. **选择或拖入**单个 `.json`；非 JSON、多文件、文件夹会被拒绝并保留当前选择。
2. 载入后，左下 **修改门板名称** 可用，右侧 **导出后处理文件** 仍禁用。点修改，弹出 **筛选报告 — 待确认修改**：显示动态汇总、逐个目标门板、排除项和可复制的筛选报告。
3. 点 **确认修改**：校验筛选时输入文件的 SHA-256，在内存中生成修改后的完整字节并重新解析、按规则复核，然后弹出 **修改报告 — 已完成，尚未导出**（明确显示“已写入文件：否”）。点 **退出** 只关闭报告，不会自动写盘。
4. 回到主窗，右下 **导出后处理文件**（紧邻 **退出**）已可用：在保存对话框选择路径，默认 `<输入目录>\后处理-<原文件名>`。目标已存在时先询问，默认不覆盖。导出成功后可把同一内存结果再次导出到同一或其他路径；重新选择文件或确认下一次修改才会替换待导出结果。

导出是唯一写盘步骤，采用“同目录 GUID 临时文件 → 写透 → 回读比较 → 重新解析/规则复核 → 原子移动”。失败会明确报告阶段/原因/文件/对象，旧目标文件保持不动并清理临时文件。界面的状态与视觉说明见[界面流程文档](docs/02_界面流程与原型.md)与[v1.4 界面说明](docs/07_v1.4_界面重排与美化.md)。

## 规则速览

| 环节 | 当前规则 |
|---|---|
| 扫描范围 | 只递归主 `paramModel` 树的 `subModels`；不处理 `boolInterferenceModels` / `customAuxiliaries` 等。 |
| 合格父模型 | `prodCatId == 498`，且主 `parameters[]` 中有 `simpleName == "KMFX"`（父级按 simpleName）。只取它的**直接子件**。 |
| 子件主命中 | 合并 `parameters[].name == "KMFX"` 与 `ignoreParameters[].name == "KMFX"`；`ignored` 不参与判定。 |
| v1.5 新格式回退 | **仅当两种 name == "KMFX" 都完全未命中**时，才在直接子件的 active `parameters[]` 中接受 `name == "openDirection"` 且 `displayName == "开门方向"` 的项。存在任何主命中时，`openDirection` 完全不参与，不改变原冲突判定。来源标为 `parameters[i].openDirection`。 |
| 排除与映射 | 先排除 `modelName` 含“中间件”的子件；剩余目标按 KMFX 整数值 `0 / 1 / 2 / 3 / 4` → `左开门板 / 右开门板 / 上开门板 / 下开门板 / 平板门`。 |
| 数值校验 | 值接受整数 0–4（包括 `"4.0"`、`"2e0"`、`"+3"`、`"-0.0"`）；重复同值接受，重复冲突、无效或越界报错并停止，不猜方向。 |

**只修改命中目标的 `modelName`**；父模型和其他字段不动。输入始终只读；原文定点替换目标 `modelName` 的原始 UTF-8 字节区间，不整份重序列化，保留 BOM、空白、转义和数字原写法（例如 `1190.0`）。零命中仍然是正常的可导出结果，生成的字节与输入完全等价。统计全部动态计算，不写死样本数量、路径或 ID。

详见 [v1.5 openDirection 回退兼容](docs/08_v1.5_openDirection回退兼容.md) 与[需求规格](docs/01_需求规格.md)。

## 使用与构建

**直接使用**：从本地 `release\酷家乐JSON后处理.exe` 启动（该 exe 被 `.gitignore` 忽略，不进 Git；由维护者本地发布）。它是 win-x64、自包含 .NET 的单 exe；需要 Windows 10/11 x64。exe 未签名，Windows 首次运行可能出现 SmartScreen 提示，请自行核对哈希。

**从源码构建 / 测试**需要 .NET 8 SDK，在仓库根目录的 PowerShell 中执行：

```powershell
dotnet build src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release
dotnet publish src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release -r win-x64 --self-contained true -o release

# 公开默认：纯合成测试（预期 passed=21 failed=0 skipped=4）
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release

# 可选私有完整模式：本地提供真实样本 + 归档旧参考（预期 passed=25 failed=0 skipped=0）
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release -- "<private-sample.json>" "<archived-v1.0-reference.json>"
```

- 发布为 win-x64 自包含单文件；**只分发 `release\酷家乐JSON后处理.exe`**。`dotnet publish` 可能额外输出本程序不用的 WPF 原生 DLL，可忽略/删除；`release/` 不入 Git。
- 公开的 21 项通用测试不需要真实样本，覆盖规则、openDirection 回退、异常与失败安全、字节保真、只读筛选、内存 Prepare、重复导出；4 个私有金标准在无参数运行时自动 skip（v1.1 端到端、覆盖/确定性、全已符合/双前缀、v1.0 旧位置参考）。维护者本地的 25 项完整回归已全部通过，记录见 [docs/04](docs/04_实现与验收记录.md)。
- 交接自检：`pwsh -NoProfile -File scripts\handoff-check.ps1` 会核对必需文件、版本、文档本地链接、Git、可选 release 哈希，并运行公开测试；`-Dotnet <路径>` 可指定 SDK，`-RequireClean -RequireRelease` 做严格验收。

### 当前已验证基线

| 项目 | 结果 |
|---|---|
| v1.5.0 release exe（git-ignored） | 62,644,847 字节；SHA-256 `4a7b1274e000b1f2dac4e9f58cdaf310685529fbf73ffefb3b440fe350478758`；FileVersion 1.5.0.0 / ProductVersion 1.5.0 |
| 公开通用测试 | 21 passed / 0 failed / 4 skipped |
| 私有完整回归（本地真实样本 + 归档参考） | 25 passed / 0 failed / 0 skipped |
| v1.5 新格式真实样本 | 86 扫描 / 4 父 / 8 直接子 / 8 命中 / 4 排除 / 4 最终目标 / 4 改名 / 0 已符合 |
| v1.5 新格式私有参考输出 | 1,499,818 字节；SHA-256 `64c653f7cfb8c7fcf236f3a5ea1eab4b9d4c144b01041a746bd422342c5c121a` |

机器可读的基线（含历史快照与测试期望）见 [handoff-baseline.json](handoff-baseline.json)。

## 常见问题

- **点了“确认修改”，为什么没看到输出文件？** 正常。确认修改只在内存中完成，修改报告写“已写入文件：否”。退出报告后仍需点 **导出后处理文件**；导出成功才落盘。
- **为什么筛选到 0 个门板？** 检查父模型是否 `prodCatId == 498` 且主 `parameters[].simpleName == "KMFX"`，并且目标必须是它的直接子件、modelName 不含“中间件”。子件先认 `name == "KMFX"`；若完全没有，v1.5 才认 active 参数中 `name == "openDirection"` 且 `displayName == "开门方向"`。`simpleName == "KMFX"` 不能单独让子件命中。
- **确认出来后还能修改输入或重复导出吗？** 可重复导出同一内存结果；重新选择文件或确认新修改会替换待导出结果。确认时 input SHA-256 与筛选时不一致会拒绝并提示重新筛选，不写任何文件。
- **导出失败或取消会不会破坏已有文件？** 取消不改变任何文件；导出先校验路径/输入/结果，再临时写入、复核、原子移动。失败时原输入与原目标不被修改，临时文件清理；待导出结果保留可重试。
- **一次能处理多个 JSON 吗？** 单次只接受一个文件；拖入多个、文件夹或非 JSON 会被拒绝并保留当前选择。处理完一个后可继续选择下一个。

## 文档与接手入口

| 文档 | 用途 |
|---|---|
| [HANDOFF.md](HANDOFF.md) | **新 Agent 第一入口**：10 分钟接手、阅读顺序、红线 |
| [AGENTS.md](AGENTS.md) | 现行约束、架构、状态机、测试/发布流程 |
| [handoff-baseline.json](handoff-baseline.json) | 机器可读基线；自检脚本读取 |
| [docs/08 — v1.5 openDirection 回退兼容](docs/08_v1.5_openDirection回退兼容.md) | 当前规则增量、根因、基线与实测 |
| [docs/07 — v1.4 界面重排与美化](docs/07_v1.4_界面重排与美化.md) | 当前 UI 布局、主题与视觉验收 |
| [docs/06 — v1.3 确认不落盘与重复导出](docs/06_v1.3_确认不落盘与重复导出.md) | 当前交互/状态机/API 行为基线 |
| [docs/01 — 需求规格](docs/01_需求规格.md) · [docs/02 — 界面流程](docs/02_界面流程与原型.md) · [docs/03 — 验收用例](docs/03_验收用例.md) · [docs/04 — 实现与验收记录](docs/04_实现与验收记录.md) | 完整需求、原型、AC 与实现证据；有历史章节，认顶部当前覆盖条款与 §10–§12 |
| [docs/05 — v1.2 两阶段筛选与拖放](docs/05_v1.2_两阶段筛选与拖放.md) | **仅历史**：旧独立“筛选门板”按钮已废弃；拖放入口与 v1.1 规则仍延续 |

旧文档中的历史计数、旧按钮和旧 exe 哈希不代表当前；当前以用户最新要求、HANDOFF/AGENTS、v1.5.0 源码与测试为准。

## 仓库范围

本仓库只含可公开源码、合成测试和脱敏文档。真实客户方案 JSON、完整参考文件、界面验收截图、本机路径及未脱敏原稿**不入库**；真实参考输出只归档于私有资料，按约定命名 `后处理-参考输出.json`。`release/` 被忽略，二进制不入库。

## 版本演进（简）

- **v1.5.0**：新增子件 active parameters 的 `openDirection` + `开门方向` 零主命中回退；KMFX 位置列加宽；测试 21/25。
- **v1.4.0**：重排/美化界面，导出移至右下紧邻退出。
- **v1.3.0**：确认修改只进内存、退出后显式导出、允许重复导出；前代独立筛选按钮取消。
- **v1.2.0**：拖入 JSON、两阶段流程、显式筛选确认。
- **v1.1.0**：KMFX 规则与字节保真、fail-closed、双位置兼容等规则基线。
