<p align="center">
  <img src="./assets/readme/hero.svg" width="100%" alt="酷家乐JSON后处理：按 KMFX 开门方向规则化重命名门板。KMFX 0 至 4 依次对应左开门板、右开门板、上开门板、下开门板、平板门；输入只读，确认只在内存，导出才写盘。">
</p>

## 把开门方向，写回门板名称

**酷家乐JSON后处理**读取酷家乐对接 JSON，按规则重命名门板 `modelName`，再导出为 `<输入目录>\后处理-<原文件名>.json`。Windows x64 本地桌面工具，自包含单文件 exe。

- **只改该改的。** 只修改命中的门板子件 `modelName`，父模型和其他内容保持原样。KMFX `0–4` 依次对应左开门板、右开门板、上开门板、下开门板、平板门。
- **确认与写盘分开。** 筛选和确认只在内存中处理；“退出”修改报告后再点“导出后处理文件”才写盘，同一结果可以重复导出。
- **改的是目标字节。** 原文定点替换，不重排整份 JSON；BOM、空白、转义、数字写法（如 `1190.0`）全部保留。

## 使用

<p align="center">
  <img src="./assets/readme/workflow.svg" width="100%" alt="流程：选择 JSON → 修改门板名称 → 确认修改 → 退出报告 → 导出后处理文件。前四步不写磁盘，只有最后的导出会写盘，而且可以重复导出。">
</p>

1. **选择或拖入**单个 `.json`。非 JSON、多个文件或文件夹会被拒绝，当前选择保留。
2. 点击 **修改门板名称**，在 **筛选报告 — 待确认修改** 中查看目标并确认。
3. 确认后只显示 **修改报告 — 已完成，尚未导出**；点“退出”回到主窗口。
4. 点击右下角 **导出后处理文件**，选择保存位置。同名目标先确认、默认不覆盖；成功后仍可继续导出到同一或不同路径。

> [!IMPORTANT]
> **确认修改不会写盘。** 只有“导出后处理文件”会创建或更新副本。

导出时先写临时文件，回读并复核后才提交；失败会显示原因，原输入不会被修改。若提交或清理状态无法确认，错误窗会明确提示核对。

## 运行与构建

程序需要 Windows 10/11 x64。仓库不提交可执行文件；本地生成后直接运行 `release\酷家乐JSON后处理.exe`，无需安装 .NET 运行时。exe 未签名，Windows 可能显示 SmartScreen 提示。

从源码构建需要 .NET 8 SDK：

```powershell
$proj = "src\KujialeJsonPostProcessor.App\KujialeJsonPostProcessor.App.csproj"
dotnet publish $proj -c Release -r win-x64 --self-contained true -o release
```

publish 生成单文件 exe `release\酷家乐JSON后处理.exe`；分发这一个文件即可。

## 更多文档

- 规则与边界：[openDirection 回退](docs/08_v1.5_openDirection回退兼容.md) · [需求规格](docs/01_需求规格.md) · [安全与发布加固](docs/09_v1.5.1_安全与发布加固.md)
- 交互与开发：[确认不落盘与重复导出](docs/06_v1.3_确认不落盘与重复导出.md) · [实现与验收](docs/04_实现与验收记录.md) · [HANDOFF](HANDOFF.md) · [AGENTS](AGENTS.md)

<sub>当前版本 v1.5.1 · [MIT License](LICENSE)</sub>
