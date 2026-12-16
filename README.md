# 酷家乐JSON后处理

本仓库用于持续扩展酷家乐对接 JSON 的规则化后处理。**当前版本 v1.1.0 实现门板 KMFX 开门方向处理**：读取酷家乐对接 JSON，按门板子件上的 `KMFX`（开门方向）参数，把命中的子件 `modelName` 改为对应方向名称，并在同目录生成保留原始字节风格的 `后处理-<原文件名>` 副本。后续其他 JSON 字段处理功能可在同一工具和仓库中继续添加。

当前版本：**v1.1.0**（规则基线 v1.1）。语言：C# / .NET 8 WinForms。许可证：[MIT](LICENSE)。

## 功能

- 只读输入原文件，同目录生成 `后处理-<原名>.json`；目标已存在时允许成功覆盖，失败则旧目标保持不动。
- 主树递归查找父模型（`prodCatId == 498` 且主 `parameters[].simpleName == "KMFX"`），只处理其直接子模型。
- 子件兼容新旧两处 KMFX：`parameters[].name == "KMFX"` 与 `ignoreParameters[].name == "KMFX"`；`ignored` 不影响判定。
- `modelName` 含“中间件”的子件先排除；映射：0 左开门板、1 右开门板、2 上开门板、3 下开门板、4 平板门。
- 只对变化的目标 `modelName` 做原文定点替换，无关 JSON 字节、空白、转义、BOM 和数字写法保留。
- 失败 fail-closed：结构/取值/写入/提交异常均报错停止，不产生半成品或临时残留；成功时自动弹出处理报告，可查看目标与排除明细并复制报告文本。

## 目录

```text
├─ src/KujialeJsonPostProcessor.Core/        规则解析、原文 patch、复核、原子写入、报告模型
├─ src/KujialeJsonPostProcessor.App/         WinForms 主窗口、成功报告、错误弹窗、主题
├─ tests/KujialeJsonPostProcessor.Tests/     控制台回归测试（通用 16 项 + 可选私有金标准 4 项）
├─ docs/                            需求、界面原型、验收用例、实现与验收记录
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

双击 exe →“选择文件…”选择 JSON → 界面自动显示同目录输出与覆盖提示 →“开始处理”。成功弹出处理报告，失败弹出阻塞错误窗口。

## 测试

```powershell
# 公开默认：纯合成测试，不读取任何真实客户数据（预期 passed=16 failed=0 skipped=4）
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release

# 可选：本地有私有真实样本及其旧版归档参考时（预期 passed=20 failed=0 skipped=0）
dotnet run --project tests\KujialeJsonPostProcessor.Tests\KujialeJsonPostProcessor.Tests.csproj -c Release -- `
  "<private-sample.json>" "<archived-v1.0-reference.json>"
```

四类金标准用例需要真实私有样本，缺省自动 `[SKIP]`：新版金标准端到端、覆盖与确定性、全已符合/双前缀、旧位置参考兼容。其余 16 项用代码内合成 fixture 独立运行，覆盖规则、异常、安全写入、字节保真和报告文本。

## 文档

- [需求规格](docs/01_需求规格.md)
- [界面流程与原型](docs/02_界面流程与原型.md)
- [验收用例](docs/03_验收用例.md)
- [实现说明与验收记录](docs/04_实现与验收记录.md)

## 公开仓库范围

本仓库只包含可公开的源码、合成测试和脱敏文档。真实客户方案 JSON、生成的完整参考文件、界面验收截图、本机路径及历史私有文档不随公开仓库分发；它们保留在维护者仓库外的私有验收资料目录中。参考输出归档已按约改名为 `后处理-参考输出.json`，仅作私有保存。
