# LiquidGlass.WinUI3 开发指南

**简体中文** · [English](DEVELOPMENT.md)

本文给出修改组件、验证真实运行行为和生成双架构 NuGet 包的可复现流程。修改渲染器
或公开材质属性前，请先阅读[架构契约](ARCHITECTURE.zh-CN.md)。

## 前置条件

- Windows 11 build 22621 或更高版本
- Visual Studio 2022/2026 工具链，并安装 .NET 桌面开发、C++、Windows App
  SDK/WinUI 组件
- .NET SDK 10
- Git 与 PowerShell 7 或 Windows PowerShell 5.1
- 用于默认测试和 Gallery 流程的 x64 机器

类库面向 `net8.0-windows10.0.22621.0`，因此 .NET 8 或更高版本应用可以引用。
仓库使用 C# 14 构建，所以开发需要 .NET 10 SDK。

报告发布结果前先检查实际工具链：

```powershell
dotnet --info
dotnet --list-sdks
```

## 仓库布局

```text
src/LiquidGlass.WinUI3/              公开控件与渲染器
samples/LiquidGlass.WinUI3.Gallery/  x64/ARM64 交互式 WinUI 应用
tests/LiquidGlass.WinUI3.Tests/      单元测试与着色器编译测试
tests/LiquidGlass.WinUI3.PackageConsumer/
                                     干净的 PackageReference 冒烟应用
pack/LiquidGlass.WinUI3.Package/     按 RID 组装 NuGet 的项目
buildTransitive/                     WinUI 资源选择 targets
scripts/Pack-NuGet.ps1               发布包与消费门禁
docs/                                架构和开发文档
```

生成文件应位于 `bin/`、`obj/`、`TestResults/` 或 `artifacts/`，并保持忽略。不得
提交会暴露私人数据的真实桌面截图。仓库中的 Gallery 图片必须经过人工检查并移除
元数据。

## 还原、构建与测试

按锁定依赖图还原：

```powershell
dotnet restore .\LiquidGlass.WinUI3.slnx --locked-mode
```

构建并测试 x64：

```powershell
dotnet build .\LiquidGlass.WinUI3.slnx `
  -t:Rebuild `
  -c Release `
  -p:Platform=x64 `
  -p:RuntimeIdentifier=win-x64 `
  --no-restore

dotnet test .\tests\LiquidGlass.WinUI3.Tests\LiquidGlass.WinUI3.Tests.csproj `
  -c Release `
  -p:Platform=x64 `
  -p:RuntimeIdentifier=win-x64 `
  --no-restore
```

交叉构建 ARM64：

```powershell
dotnet build .\LiquidGlass.WinUI3.slnx `
  -t:Rebuild `
  -c Release `
  -p:Platform=ARM64 `
  -p:RuntimeIdentifier=win-arm64 `
  --no-restore
```

ARM64 构建成功不等于 ARM64 运行测试。请明确记录是否真的使用了 ARM64 设备。

警告视为缺陷。类库还会把 XML 文档缺失和公开 API 分析器问题提升为错误。

## 运行 Gallery

构建并启动免打包 x64 Gallery：

```powershell
dotnet build .\samples\LiquidGlass.WinUI3.Gallery\LiquidGlass.WinUI3.Gallery.csproj `
  -c Debug `
  -p:Platform=x64 `
  -p:RuntimeIdentifier=win-x64

.\samples\LiquidGlass.WinUI3.Gallery\bin\x64\Debug\net8.0-windows10.0.22621.0\win-x64\LiquidGlass.WinUI3.Gallery.exe
```

如果覆盖了 MSBuild 属性，实际输出目录可能多一层发布或配置路径。应查找构建出的
可执行文件，不要在缺少 WinUI 依赖的情况下只复制一个 exe。

每次视觉修改都必须检查真实运行窗口：

- 把窗口移动到明亮、黑暗、高饱和、细节密集和平坦背景上；
- 调整每个材质滑块，确认已支持参数确实生效；
- 从每条边和每个角连续调整窗口大小；
- 最大化、还原、跨显示器移动并改变 DPI；
- 把注册表面部分或完全滚出视口；
- 检查指针悬停、按压、键盘焦点以及可用时的触摸；
- 检查浅色、深色、高对比度和远程会话状态；
- 使用普通截图，检查标题栏和正文是否完整。

不得仅凭构建成功或着色器单元测试推断视觉正确。

## 常见修改流程

### 修改公开 API 或材质

1. 给每个公开成员添加 XML 文档；
2. 规范化有限值，并定义明确范围；
3. 新增或更新单元测试；
4. 构建一次以获得 PublicApiAnalyzers 诊断；
5. 把预期签名加入 `PublicAPI.Unshipped.txt`；
6. 更新两份 README 和两份架构文档中的材质表与后端边界；
7. 确认 Gallery 展示新行为，但不宣称后端尚未支持的能力。

除非生命周期需求确实要求可变状态，否则公开 record 应保持不可变。

### 修改 Composition 后端

XAML 内容必须留在效果图之外。只修改内容呈现器下方的私有 Visual，并验证：

- 效果源是 `CompositionBackdropBrush`；
- 每个注册表面拥有独立模糊量和圆角裁剪；
- 滚动内缩不能为负，也不能反转表面；
- 指针移动期间复用资源，不重新创建资源；
- 每个新增 Composition 对象都有释放路径；
- 初始化失败报告 `Faulted`，不切换后端。

只有局部表面需要模糊时，不应创建整窗效果图；不要把像素读回 CPU。

### 修改实验 HLSL

`Shaders/LiquidGlass.hlsl` 是嵌入的实验资产。其常量缓冲区布局必须与
`Rendering/LiquidGlassRenderer.cs` 中对应 C# 结构同步。

修改 HLSL 后：

1. 运行着色器编译测试；
2. 核对测试要求的入口点和 Shader Model；
3. 检查坐标、Alpha、色彩空间和纹理边缘行为；
4. 如果手动运行实验渲染器，测试设备丢失和 Desktop Duplication 重置；
5. 在 `LiquidGlassHost` 明确选择经过评审的后端之前，不得把效果写成生产行为。

着色器编译只能证明语法和布局兼容，不能证明视觉集成完成。

### 修改 XAML 模板

`LiquidGlassHost` 模板必须保留位于内容呈现器下方的
`PART_CompositionLayer`。模板和默认背景必须保持透明。需保留自动化名称、键盘
焦点、高对比度以及正常内容命中测试。

## 诊断

诊断默认关闭，组件不写文件。开发应用可以显式订阅：

```csharp
LiquidGlassDiagnostics.Configure(
    LiquidGlassDiagnosticLevel.Information,
    item =>
    {
        Debug.WriteLine(
            $"{item.Timestamp:O} [{item.Level}] [{item.Area}] {item.Message}");
    });
```

接收器可能并发调用。不要阻塞它，不要直接从中调用 XAML，也不要在缺少宿主应用
隐私和保留策略的情况下持久化事件。

也可以通过以下状态观察运行过程：

```csharp
GlassHost.CaptureStatusChanged += (_, status) =>
{
    Debug.WriteLine($"{status.State}: {status.Message}");
};
```

状态类型名称是历史遗留。生产后端报告 Composition 生命周期，并不存储捕获帧。

## 测试设计

单元测试应覆盖确定性逻辑：

- 材质规范化、非有限输入和预设；
- 圆角光学与裁剪计算；
- 诊断脱敏和接收器失败隔离；
- HLSL 编译及常量缓冲区契约；
- 公开 API 形状。

真实 DWM/Composition 行为需要集成测试或 Gallery 检查。测试不得因为 fallback
或不透明 XAML 层遮住失败材质而通过。

测试夹具必须使用虚构路径和标识。不得把真实日志、截图、用户名或机器信息复制到
测试输出。

## 打包

打包前先提交需要发布的确切源码状态。包会把 `HEAD` 写入仓库提交元数据：

```powershell
.\scripts\Pack-NuGet.ps1
```

只有锁定依赖已在本机缓存时才使用 `-Offline`：

```powershell
.\scripts\Pack-NuGet.ps1 -Offline
```

脚本执行以下门禁：

1. 锁定还原；
2. 中立引用程序集构建；
3. x64 与 ARM64 实现构建；
4. x64 测试；
5. NuGet 和符号包生成；
6. 包条目与 PE 架构检查；
7. portable PDB 路径/隐私检查；
8. 两个 RID 的隔离 `PackageReference` 还原、构建和发布。

输出位于 `artifacts/packages/`，预期文件为：

```text
LiquidGlass.WinUI3.0.1.0.nupkg
LiquidGlass.WinUI3.0.1.0.snupkg
```

实现 DLL 按 RID 分发。中立 `ref/` 程序集只用于编译，不能成为运行时 fallback。

## 发布检查清单

- [ ] 工作树只包含有意的源码和文档修改；
- [ ] 中英文文档描述相同契约；
- [ ] 不含私人路径、日志、令牌或无关项目名称；
- [ ] 锁定还原成功；
- [ ] x64 Release 构建和全部测试零警告通过；
- [ ] 已在真实窗口中检查 Gallery；
- [ ] 已检查普通截图行为，并说明其环境边界；
- [ ] ARM64 构建成功，且如实说明真实设备验证状态；
- [ ] `Pack-NuGet.ps1` 通过包、符号、隐私和消费门禁；
- [ ] 已检查包内容和版本；
- [ ] 包内提交哈希与预期发布提交一致；
- [ ] 发布说明区分已验证行为与已知限制。
