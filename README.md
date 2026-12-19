<p align="center">
  <img src="./assets/readme/hero.svg" width="100%" alt="酷家乐JSON后处理：按 KMFX 开门方向规则化重命名门板。KMFX 0 至 4 依次对应左开门板、右开门板、上开门板、下开门板、平板门；输入只读，确认只在内存，导出才写盘。">
</p>

## 把开门方向，写回门板名称

**酷家乐JSON后处理**读取酷家乐对接 JSON，找到合格父模型下的直接子门板，把 KMFX 开门方向按规则写进 `modelName`，再导出为 `<输入目录>\后处理-<原文件名>.json`。Windows x64 本地桌面工具，单文件 exe。

- **只改该改的。** 只有命中的门板子件会改 `modelName`，父模型和其他内容保持原样。
- **确认与写盘分开。** 筛选和确认只在内存中处理；“退出”修改报告后再点“导出后处理文件”才写盘，同一结果可以重复导出。
- **改的是目标字节。** 原文定点替换，不重排整份 JSON；BOM、空白、转义、数字写法（如 `1190.0`）全部保留。

## 从输入到导出

<p align="center">
  <img src="./assets/readme/workflow.svg" width="100%" alt="流程：选择 JSON → 修改门板名称 → 确认修改 → 退出报告 → 导出后处理文件。前四步不写磁盘，只有最后的导出会写盘，而且可以重复导出。">
</p>

1. **选择或拖入**单个 `.json`。非 JSON、多个文件或文件夹会被拒绝，当前选择保留。载入后只有“修改门板名称”可用。
2. **修改门板名称** → 弹出 **筛选报告 — 待确认修改**：看看目标门板和排除项，再决定取消或确认。
3. **确认修改** → 校验筛选时的输入 SHA-256，在内存里生成并复核修改结果。弹出的 **修改报告 — 已完成，尚未导出** 会明确显示“已写入文件：否”；点“退出”只关闭报告。
4. **导出后处理文件**（右下角，紧邻“退出”）→ 选择保存位置。同名目标先确认，默认不覆盖。导出成功后待导出结果仍保留，可以继续导出到同一或不同路径。

> [!IMPORTANT]
> **确认修改不会写盘。** 必须退出修改报告，再点“导出后处理文件”；导出才是唯一写入副本的步骤。

导出采用“同目录 GUID 临时文件 → 写透 → 回读比较 → 重新解析/规则复核 → 原子移动”。提交前会核对原输入与输出目标的真实文件身份，识别设备路径、硬链接及确认后的改名/替换；未经确认的目标用原子不覆盖移动保护。失败会说明阶段、原因、文件和对象；若临时文件也清理失败，会明确列出残留路径，不再保证绝对无残留。

## 开始使用

- **直接运行**：启动本地 `release\酷家乐JSON后处理.exe`（被 `.gitignore` 忽略，不入 Git）。需要 Windows 10/11 x64；它是自包含 .NET 8 的单 exe。exe 未签名，可能会出现 SmartScreen 提示，请自行核对哈希。
- **从源码构建**：需要 .NET 8 SDK。在仓库根的 PowerShell 中执行：

```powershell
$proj = "src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj"
dotnet publish $proj -c Release -r win-x64 --self-contained true -o release
```

发布后只需要分发 `release\酷家乐JSON后处理.exe`。v1.5.1 已把原生库包含进单文件，本次发布目录仅输出 exe；首次运行由 .NET 单文件宿主解压原生库到缓存目录。无需安装 .NET 运行时，也不用联网。

## 规则速览

- **扫描。** 从主 `paramModel` 树沿 `subModels` 递归找父模型；不处理 `boolInterferenceModels` / `customAuxiliaries` 等。
- **父模型。** `prodCatId == 498` 且主 `parameters[]` 中有 `simpleName == "KMFX"`；只取它的**直接子件**。
- **子件主命中。** `parameters[].name == "KMFX"` 或 `ignoreParameters[].name == "KMFX"`；`ignored` 不参与判定。
- **v1.5 回退。** 仅当上面两种 `name == "KMFX"` 都完全未命中时，才接受 active `parameters[]` 中 `name == "openDirection"` 且 `displayName == "开门方向"` 的项；来源显示为 `parameters[i].openDirection`。
- **排除。** 先排除 `modelName` 含“中间件”的子件；被排除的项不再参与目标校验。
- **值校验。** KMFX 值须精确等于整数 0–4（如 `"4.0"`、`"2e0"`、`"+3"`）；先舍入或下溢才等于整数的写法不接受。重复同值接受，冲突、无效或越界报错并停止，不猜方向。

映射：`0` → 左开门板 · `1` → 右开门板 · `2` → 上开门板 · `3` → 下开门板 · `4` → 平板门。只要有主命中 `name == "KMFX"`，`openDirection` 就完全不参与，不会改变旧结果的来源或冲突判定。统计全部动态计算，不写死样本数量、路径或 ID。

规则细节与边界：[docs/08 v1.5 openDirection 回退](docs/08_v1.5_openDirection回退兼容.md) · [docs/01 需求规格](docs/01_需求规格.md)。

## 验证基线

- **Release v1.5.1** — FileVersion 1.5.1.0 / ProductVersion 1.5.1；66,374,856 字节；SHA-256 `eeb067ff18ff2034b7af02dede025c4b07c115ebb61457e6a66827ead017f0cc`。
- **公开测试** — 26 passed / 0 failed / 4 skipped（合成数据，无私有样本也能跑；新增安全与 UI 回归）。
- **完整模式计数** — 30 项；需要维护者本地真实样本与归档旧参考，v1.5.1 本次公开发布环境未重跑私有样本。
- **历史新格式快照（v1.5.0）** — 86 扫描 / 4 父 / 8 直接子 / 8 命中 / 4 排除 / 4 最终目标 / 4 改名 / 0 已符合；私有参考输出 1,499,818 字节，SHA-256 `64c653f7cfb8c7fcf236f3a5ea1eab4b9d4c144b01041a746bd422342c5c121a`。

公开可复现的测试命令（.NET 8 SDK）：

```powershell
$tests = "tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj"
dotnet run --project $tests -c Release
```

基线是 v1.5.1 安全修复发布验证快照，不是对后续活动输入的实时承诺。机器可读记录见 [handoff-baseline.json](handoff-baseline.json)；本次修复与未验证项见 [docs/09](docs/09_v1.5.1_安全与发布加固.md)，验证方法见 [docs/04](docs/04_实现与验收记录.md) 与 [docs/03](docs/03_验收用例.md)。

## 常见问题

- **点了“确认修改”，为什么没有输出文件？** 因为还没导出。确认修改只生成并复核内存结果；退出修改报告后仍需点“导出后处理文件”，看到导出成功才落盘。
- **为什么筛选到 0 个门板？** 检查父模型是否为 `prodCatId == 498` 且主参数 `simpleName == "KMFX"`、目标是否直接子件且 `modelName` 不含“中间件”。子件先认 `name == "KMFX"`；若完全没有，v1.5 才认 active 参数里 `name == "openDirection"` + `displayName == "开门方向"`。子件的 `simpleName == "KMFX"` 单独不算命中。
- **能重复导出吗？** 能。同一内存结果可以重复导出到同一或不同路径；重新选择文件或确认新修改会替换待导出结果。确认时若输入 SHA-256 与筛选时不一致，会拒绝并提示重新筛选，不写文件。
- **导出失败或取消会破坏已有文件吗？** 输入一直只读；导出先校验身份，再写临时文件并复核，成功才原子移动。提交前失败时原目标保持不动并清理临时文件；极端情况下清理也失败，会显式给出临时路径，若已进入提交阶段则同时提示核对目标。错误窗不会在无法确认提交状态时绝对保证无残留。
- **一次能处理多个 JSON 吗？** 单次只接受一个文件；不可拖入文件夹或多个文件。处理完可继续选择下一个。

## 文档与接手

| 文档 | 用途 |
|---|---|
| [HANDOFF.md](HANDOFF.md) · [AGENTS.md](AGENTS.md) · [handoff-baseline.json](handoff-baseline.json) | 新 Agent / 开发者的接手入口、约束和机器基线 |
| [docs/09 — v1.5.1 安全与发布加固](docs/09_v1.5.1_安全与发布加固.md) | **当前**：原输入文件身份、精确数值、原子不覆盖、清理反馈与公开回归 |
| [docs/08 — v1.5 openDirection 回退](docs/08_v1.5_openDirection回退兼容.md) | 当前规则增量、根因与边界 |
| [docs/07 — v1.4 界面重排与美化](docs/07_v1.4_界面重排与美化.md) · [docs/06 — 不落盘与重复导出](docs/06_v1.3_确认不落盘与重复导出.md) | 当前 UI、交互/状态机基线 |
| [docs/01 需求](docs/01_需求规格.md) · [docs/02 界面流程](docs/02_界面流程与原型.md) · [docs/03 验收用例](docs/03_验收用例.md) · [docs/04 实现与验收](docs/04_实现与验收记录.md) | 完整规格与证据；注意顶部当前覆盖条款与 §10–§12 |
| [docs/05 — v1.2 两阶段筛选与拖放](docs/05_v1.2_两阶段筛选与拖放.md) | **仅历史**：独立“筛选门板”按钮已废弃 |

新 Agent 在本机请先读 [HANDOFF.md](HANDOFF.md) → [AGENTS.md](AGENTS.md) → [handoff-baseline.json](handoff-baseline.json)，再运行 `pwsh -NoProfile -File scripts\handoff-check.ps1` 自检。

## 仓库范围

本仓库只含可公开源码、合成测试、脱敏文档，以及 `assets/readme/` 下的公开纯 SVG 展示资产。真实客户方案 JSON、完整参考文件、界面验收截图、本机路径和未脱敏原稿**不入库**；`release/` 和二进制文件也不入 Git。

<sub>v1.5.1 原输入保护与发布加固 · v1.5.0 openDirection 回退 · v1.4.0 界面重排 · v1.3.0 确认不落盘与重复导出 · v1.2.0 拖放与两阶段流程 · v1.1.0 KMFX 规则与字节保真 · [MIT License](LICENSE)</sub>
