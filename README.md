# 酷家乐JSON后处理

本仓库用于持续扩展酷家乐对接 JSON 的规则化后处理。**当前版本 v1.2.0 实现门板 KMFX 开门方向处理**：读取酷家乐对接 JSON，按门板子件上的 `KMFX`（开门方向）参数，把命中的子件 `modelName` 改为对应方向名称，并在同目录生成保留原始字节风格的 `后处理-<原文件名>` 副本。后续其他 JSON 字段处理功能可在同一工具和仓库中继续添加。

当前版本：**v1.2.0**（规则基线 v1.1；v1.2 新增拖放载入与“筛选门板 → 修改门板名称”两步交互）。语言：C# / .NET 8 WinForms。许可证：[MIT](LICENSE)。

## 功能

- 选择文件，或直接把单个 `.json` 文件拖到输入地址栏/主窗口。非 JSON、多文件或文件夹拖放会被拒绝，并保留当前选择。
- **两步处理**：先点“筛选门板”做只读筛选并弹出待确认预览；关闭预览后才启用“修改门板名称”写入副本。
- 第一步不写输入、输出或临时文件；8 项筛选汇总动态显示，目标门板/排除项可逐项查看和复制筛选报告。
- 第二步会验证“筛选时的输入 SHA-256”仍与当前输入一致；若筛选后输入被改动则报错停止并清除筛选结果，必须重新筛选，避免按过期预览写入。
- 只读输入原文件，同目录生成 `后处理-<原名>.json`；目标已存在时允许成功覆盖，失败则旧目标保持不动。
- 主树递归查找父模型（`prodCatId == 498` 且主 `parameters[].simpleName == "KMFX"`），只处理其直接子模型。
- 子件兼容新旧两处 KMFX：`parameters[].name == "KMFX"` 与 `ignoreParameters[].name == "KMFX"`；`ignored` 不影响判定。
- `modelName` 含“中间件”的子件先排除；映射：0 左开门板、1 右开门板、2 上开门板、3 下开门板、4 平板门。
- 只对变化的目标 `modelName` 做原文定点替换，无关 JSON 字节、空白、转义、BOM 和数字写法保留。
- 失败 fail-closed：结构/取值/写入/提交异常均报错停止，不产生半成品或临时残留；成功时自动弹出处理报告，可查看目标与排除明细并复制报告文本。
- 零目标门板：筛选显示 0 个，第二步仍可正常生成与输入字节相同的等价副本（沿用 v1.1 规则）。

## 目录

```text
├─ src/KujialeJsonPostProcessor.Core/        规则解析、只读筛选、原文 patch、复核、原子写入、报告模型
├─ src/KujialeJsonPostProcessor.App/         WinForms 主窗口、筛选预览、成功报告、错误弹窗、主题
├─ tests/KujialeJsonPostProcessor.Tests/     控制台回归测试（通用 18 项 + 可选私有金标准 4 项）
├─ docs/                            需求、界面原型、验收用例、实现记录与 v1.2 增量说明
├─ LICENSE
└─ README.md
```

## 构建与运行

要求：Windows 10/11 x64、.NET 8 SDK。

```powershell
dotnet build src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release
dotnet publish src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj -c Release -r win-x64 --self-contained true -o release
```

发布为 win-x64 自包含单文件；只需分发发布目录里的 `酷家乐JSON后处理.exe`。用 WinForms 时 SDK 可能额外输出几个 WPF 原生 DLL，本程序不依赖它们。发布 exe 未签名，Windows 首次运行可能有 SmartScreen 提示，请自行核对哈希。

双击 exe →“选择文件…”选择 JSON，或把单个 `.json` 文件拖入地址栏 → 点“筛选门板”查看只读预览（目标和计划新名）→ 关闭预览 → 点“修改门板名称”生成副本 → 成功后自动弹出处理报告。失败会弹出阻塞错误窗口。

## 测试

```powershell
# 公开默认：纯合成测试，不读取任何真实客户数据（预期 passed=18 failed=0 skipped=4）
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release

# 可选：本地有私有真实样本及其旧版归档参考时（预期 passed=22 failed=0 skipped=0）
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release -- `
  "<private-sample.json>" "<archived-v1.0-reference.json>"
```

四类金标准用例需要真实私有样本，缺省自动 `[SKIP]`：新版金标准端到端、覆盖与确定性、全已符合/双前缀、旧位置参考兼容。其余 18 项用代码内合成 fixture 独立运行，覆盖规则、异常、安全写入、字节保真、两份报告文本，以及 v1.2 的只读筛选和“筛选后输入变化必须重筛”守卫。

## 文档

- [需求规格](docs/01_需求规格.md)（v1.1 规则基线；v1.2 交互增量见下）
- [界面流程与原型](docs/02_界面流程与原型.md)
- [验收用例](docs/03_验收用例.md)
- [实现说明与验收记录](docs/04_实现与验收记录.md)
- [v1.2 两阶段筛选与拖放](docs/05_v1.2_两阶段筛选与拖放.md)
- [AGENTS.md](AGENTS.md)（给后续会话 / 其他 agent 的接手、开发与发布说明）

## 公开仓库范围

本仓库只包含可公开的源码、合成测试和脱敏文档。真实客户方案 JSON、生成的完整参考文件、界面验收截图、本机路径及历史私有文档不随公开仓库分发；它们保留在维护者仓库外的私有验收资料目录中。参考输出归档已按约改名为 `后处理-参考输出.json`，仅作私有保存。
