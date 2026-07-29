# LiquidGlass.WinUI3 使用与开发指南

**简体中文** · [English](DEVELOPMENT.md)

本文面向两类读者：

- **应用开发者**可以按第 1–11 节，把 LiquidGlass.WinUI3 接入自己的 WinUI 3
  窗口；
- **组件贡献者**可以从第 12 节继续完成仓库构建、测试与打包。

渲染器的所有权和能力边界见[架构说明](ARCHITECTURE.zh-CN.md)。可运行的
[Gallery](../samples/LiquidGlass.WinUI3.Gallery/) 是权威视觉示例。

## 先选择需要的 API

| 目标 | API |
| --- | --- |
| 给新的内容区域添加玻璃背景 | `LiquidGlassSurface` |
| 给现有 `Button`、`Border` 或面板添加玻璃 | `LiquidGlass` 附加属性 |
| 设置整窗染色与更新策略 | `LiquidGlassHost.Options` |
| 选择预调好的表面角色 | `LiquidGlassPreset` |
| 覆盖模糊、染色、高光或深度 | `LiquidGlassMaterial` |
| 观察渲染器是否可用 | `CaptureStatus` 与 `CaptureStatusChanged` |
| 接收显式开启的诊断事件 | `LiquidGlassDiagnostics` |

每个窗口使用一个 `LiquidGlassHost` 作为材质宿主。所有注册表面必须是该宿主的
后代。

## 1. 要求与渲染契约

引用组件的应用需要：

- Windows 11 22H2（build 22621）或更高版本；
- 使用 Windows App SDK 2.3.1 的 WinUI 3 桌面应用；
- .NET 8 或更高版本；
- 明确选择 `x64` 或 `ARM64`。

生产后端为：

```text
DWM HostBackdrop
  → CompositionBackdropBrush
  → 每个表面的 GaussianBlurEffect
  → 圆角裁剪
  → 染色、边缘高光、内外阴影和指针响应
  → 普通 XAML 内容
```

材质绘制在普通 XAML 下方。文字、输入、键盘导航和 UI Automation 继续使用标准
WinUI 行为。

生产后端不执行 HLSL 采样位移，也不进行独立 RGB 通道分离。
`RefractionAmount` 和 `ChromaticAberration` 是为未来后端保留的跨后端请求；
修改它们不会改变当前 Composition 结果。

## 2. 引用类库

### 使用项目引用

在 `0.1.0` 发布到 NuGet 源之前，可以把本仓库克隆到应用旁边，然后引用类库项目：

```xml
<ItemGroup>
  <ProjectReference
    Include="..\LiquidGlass.WinUI3\src\LiquidGlass.WinUI3\LiquidGlass.WinUI3.csproj" />
</ItemGroup>
```

WinUI 应用应面向具体架构：

```xml
<PropertyGroup>
  <TargetFramework>net8.0-windows10.0.22621.0</TargetFramework>
  <TargetPlatformMinVersion>10.0.22621.0</TargetPlatformMinVersion>
  <Platforms>x64;ARM64</Platforms>
  <RuntimeIdentifiers>win-x64;win-arm64</RuntimeIdentifiers>
  <UseWinUI>true</UseWinUI>
</PropertyGroup>
```

包中包含中立的编译期引用程序集，但实际实现和 WinUI 资源按 RID 分发。不得以
`AnyCPU` 运行应用。

### 使用本地 NuGet 包

在组件仓库中执行：

```powershell
.\scripts\Pack-NuGet.ps1
```

然后把生成的包添加到应用：

```powershell
dotnet add package LiquidGlass.WinUI3 `
  --version 0.1.0 `
  --source path\to\LiquidGlass.WinUI3\artifacts\packages
```

打包脚本会在生成本地包源前验证 x64 和 ARM64 运行时资产。

## 3. 创建一个完整的最小窗口

最小集成包含四个必需步骤：

1. 声明 `LiquidGlass.WinUI3` XAML 命名空间；
2. 把窗口内容放入一个透明的 `LiquidGlassHost`；
3. 根元素加载后调用 `AttachAsync`；
4. 窗口关闭时调用 `DisposeAsync`。

### `MainWindow.xaml`

```xml
<Window
    x:Class="GlassSample.MainWindow"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:lg="using:LiquidGlass.WinUI3">

    <Grid
        x:Name="Root"
        Background="Transparent"
        Loaded="OnRootLoaded">
        <lg:LiquidGlassHost
            x:Name="GlassHost"
            Background="Transparent">
            <Border
                Padding="32"
                Background="Transparent">
                <lg:LiquidGlassSurface
                    x:Name="WelcomeCard"
                    Width="420"
                    Padding="24"
                    HorizontalAlignment="Center"
                    VerticalAlignment="Center"
                    Background="Transparent"
                    CornerRadius="24"
                    IsInteractive="True"
                    Preset="Card">
                    <StackPanel Spacing="8">
                        <TextBlock
                            Text="实时液体玻璃"
                            Style="{ThemeResource TitleTextBlockStyle}"
                            Foreground="{ThemeResource TextFillColorPrimaryBrush}" />
                        <TextBlock
                            Text="这里的内容仍是普通、可访问的 XAML。"
                            TextWrapping="Wrap"
                            Foreground="{ThemeResource TextFillColorSecondaryBrush}" />
                        <TextBlock
                            x:Name="StatusText"
                            Text="正在等待渲染器…"
                            Foreground="{ThemeResource TextFillColorSecondaryBrush}" />
                    </StackPanel>
                </lg:LiquidGlassSurface>
            </Border>
        </lg:LiquidGlassHost>
    </Grid>
</Window>
```

### `MainWindow.xaml.cs`

```csharp
using System;
using LiquidGlass.WinUI3;
using Microsoft.UI.Xaml;

namespace GlassSample;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Title = "液体玻璃示例";
        GlassHost.CaptureStatusChanged += OnCaptureStatusChanged;
        Closed += OnClosed;
    }

    private async void OnRootLoaded(
        object sender,
        RoutedEventArgs args)
    {
        Root.Loaded -= OnRootLoaded;

        try
        {
            await GlassHost.AttachAsync(this);
        }
        catch (Exception exception)
        {
            StatusText.Text = $"渲染器附加失败：{exception.Message}";
        }
    }

    private void OnCaptureStatusChanged(
        object? sender,
        LiquidGlassCaptureStatus status)
    {
        void Update() =>
            StatusText.Text = string.IsNullOrWhiteSpace(status.Message)
                ? status.State.ToString()
                : $"{status.State}：{status.Message}";

        if (DispatcherQueue.HasThreadAccess)
        {
            Update();
        }
        else
        {
            DispatcherQueue.TryEnqueue(Update);
        }
    }

    private async void OnClosed(
        object sender,
        WindowEventArgs args)
    {
        Closed -= OnClosed;
        GlassHost.CaptureStatusChanged -= OnCaptureStatusChanged;
        await GlassHost.DisposeAsync();
    }
}
```

同一个宿主和窗口重复调用 `AttachAsync` 是幂等的，但宿主不能转移到另一个窗口。
应只附加一次，不要在每次导航或尺寸变化时重新附加。

`LiquidGlassHost` 自身也会观察窗口 `Closed` 事件。如果应用明确拥有生命周期，
仍建议显式释放，这样可以观察清理失败。

## 4. 添加玻璃表面

### 用 `LiquidGlassSurface` 包裹新内容

当玻璃区域本身就是内容容器时使用 `LiquidGlassSurface`：

```xml
<lg:LiquidGlassSurface
    Padding="20"
    Background="Transparent"
    CornerRadius="20"
    IsInteractive="True"
    Preset="Dense">
    <Grid>
        <!-- 任意普通 XAML 内容 -->
    </Grid>
</lg:LiquidGlassSurface>
```

表面在加载时注册，在卸载时取消注册。它的内容继续绘制在 Composition 材质上方。

### 给现有元素添加玻璃

如果不方便替换控件类型，可以使用附加属性：

```xml
<Button
    Padding="20,10"
    Background="Transparent"
    Content="继续"
    lg:LiquidGlass.IsEnabled="True"
    lg:LiquidGlass.IsInteractive="True"
    lg:LiquidGlass.CornerRadius="18"
    lg:LiquidGlass.Preset="Pill" />
```

附加属性方式必须设置 `LiquidGlass.IsEnabled="True"`，并且元素必须已经位于
`LiquidGlassHost` 内。

现有控件模板可能在玻璃上方绘制自己的背景。如果希望完整显示材质，应把背景设为
透明；如果应用有意保留额外的交互状态，也可以使用半透明状态画刷。

## 5. 选择预设或自定义材质

内置表面角色为：

| 预设 | 适用场景 |
| --- | --- |
| `Card` | 平衡的卡片和仪表盘区域 |
| `Dense` | 需要更强模糊的数据密集面板 |
| `Pill` | 紧凑控件、导航选中项和按钮 |

在 XAML 中选择预设：

```xml
<lg:LiquidGlassSurface Preset="Card" />
```

也可以在 C# 中从不可变预设派生自定义材质：

```csharp
WelcomeCard.Material = LiquidGlassPresets.Card with
{
    BlurRadius = 14d,
    TintOpacity = 0.04d,
    HighlightOpacity = 0.82d,
    ShadowOpacity = 0.22d,
    DepthEffect = true
};
```

设置 `Material` 后，它会覆盖 `Preset`；把 `Material` 重新设为 `null` 才会恢复
预设。

### 生产材质行为

| 属性 | 接受范围 | 当前 Composition 行为 |
| --- | ---: | --- |
| `BlurRadius` | 0–32 DIP | 每个表面的高斯模糊 |
| `TintOpacity` | 0–0.65 | 局部颜色贡献 |
| `HighlightOpacity` | 0–1 | 边缘和指针光泽强度 |
| `ShadowOpacity` | 0–1 | 外阴影与可选内部深度 |
| `RefractionHeight` | 0–48 DIP | 边缘厚度和深度/阴影造型 |
| `DepthEffect` | 布尔值 | 启用内部深度处理 |
| `RefractionAmount` | 0–64 DIP | 保留请求；生产后端不位移采样 |
| `ChromaticAberration` | 0–4 | 保留请求；生产后端不分离 RGB |

非有限值和越界值会在到达 Composition 前规范化。材质 record 不可变，因此推荐
使用 `with` 表达式派生变体。

## 6. 配置窗口宿主

`LiquidGlassOptions` 控制宿主级染色和更新策略：

```csharp
GlassHost.Options = LiquidGlassBackdropPresets.Balanced with
{
    Quality = LiquidGlassQuality.High,
    MaximumFrameRate = 60
};
```

可用宿主预设：

| 预设 | 行为 |
| --- | --- |
| `Clear` | 不添加宿主级染色 |
| `Balanced` | 轻微冷色染色 |
| `Immersive` | 更强的深蓝染色 |

`BackdropTintOpacity` 会与每个材质的 `TintOpacity` 相加，但只应用在已注册表面
内部，不会给整个窗口铺一层不透明颜色。

`MaximumFrameRate` 会规范到每秒 15–120 次更新。它限制组件布局和指针更新，不
限制 DWM 自身的 HostBackdrop 刷新。`EnergySaver` 会把这些更新限制在每秒
30 次。

## 7. 处理渲染器状态

可以读取 `GlassHost.CaptureStatus`，也可以订阅 `CaptureStatusChanged`。

| 状态 | 含义 |
| --- | --- |
| `Detached` | 宿主尚未附加 |
| `Starting` | 正在创建 Composition 资源 |
| `Active` | 生产材质正在运行 |
| `Unavailable` | 当前环境被明确判定为不支持 |
| `Faulted` | 初始化或渲染失败 |
| `Disposed` | 原生和 Composition 资源已释放 |

高对比度与远程桌面会报告 `Unavailable`。组件不会静默改用 Acrylic、Mica、静态
图片或模拟渐变。重要内容应始终保留为普通 XAML；实时玻璃不可用时，由应用选择
符合其辅助功能要求的呈现方式。

`LiquidGlassCaptureStatus` 是历史公开名称。对于生产 Composition 后端，它报告
渲染器和背景生命周期，并不表示组件会存储桌面帧。

## 8. 开启诊断

诊断默认关闭，组件不会自行创建日志文件。

```csharp
using System.Diagnostics;

LiquidGlassDiagnostics.Configure(
    LiquidGlassDiagnosticLevel.Information,
    item =>
    {
        Debug.WriteLine(
            $"{item.Timestamp:O} [{item.Level}] " +
            $"[{item.Area}] {item.Message}");
    });
```

回调可能并发到达，必须快速返回；修改 XAML 前需要自行调度。组件会在调用接收器
前移除已知本地路径和机器标识，但任何持久化和保留策略仍由应用负责。

关闭诊断并释放接收器：

```csharp
LiquidGlassDiagnostics.Disable();
```

## 9. 布局、标题栏与辅助功能

- 窗口根元素、`LiquidGlassHost`、已注册表面和中间的全尺寸面板都应保持透明。
- 文字使用正常主题资源，不要降低整棵内容树的透明度。
- 每个注册表面必须位于同一宿主的可视树中。
- 表面需要具有非零测量尺寸。
- 组件会自动跟踪 `ScrollViewer` 祖先，并把材质限制在可见视口。
- DPI 与 `XamlRoot` 变化会自动使表面几何失效并重新计算。
- 原生标题栏扩展和 caption button 颜色仍由应用负责；Gallery 提供了一个实现。
- 屏幕阅读器、键盘焦点和控件语义来自普通 XAML 内容，而不是 Composition 材质。
- 高对比度下应保留系统配色，不应强制开启材质。

每个窗口使用一个宿主，可以获得独立的 Composition 生命周期。跨窗口表面和任意
非轴对齐裁剪不在当前契约内。

## 10. 保持调整窗口和交互流畅

生产后端不会运行桌面复制循环。DWM 更新 HostBackdrop，组件只在布局、滚动、
选项或指针状态变脏时更新几何。

建议：

- 每个窗口创建一个宿主，而不是每张卡片一个宿主；
- 在该宿主下放置多个表面；
- 复用 `LiquidGlassMaterial`，只在设置真正变化时派生新对象；
- 不要在每个指针事件中重新赋值材质，内置交互已经会更新视觉状态；
- 只有局部区域需要模糊时，不要创建整窗玻璃表面；
- 避免在 `LayoutUpdated`、指针处理程序和诊断接收器中执行昂贵工作；
- 不需要高频交互时使用 `EnergySaver`；
- 在细节丰富的背景上连续拖动每条边和每个角进行测试。

宿主使用 `DispatcherQueueTimer` 合并脏快照，并在没有待处理工作时停止计时器。

## 11. 故障排查

| 现象 | 检查内容 |
| --- | --- |
| 窗口或卡片是实心白色 | 查找材质上方不透明的 `Background`、根画刷或控件模板填充。 |
| 表面透明但没有模糊 | 确认 `CaptureStatus.State == Active`，让窗口后方存在细节，并提高 `BlurRadius`。 |
| 表面没有出现 | 确认它已加载、可见、尺寸非零、位于宿主内；使用附加属性时还要设置 `LiquidGlass.IsEnabled="True"`。 |
| 修改 `RefractionAmount` 没反应 | 这是生产 Composition 后端的预期行为；像素位移属于实验渲染器。 |
| 修改 `ChromaticAberration` 没反应 | 这是生产 Composition 后端的预期行为；独立 RGB 采样尚未接入。 |
| 文字发白或不清晰 | 让文字保持普通不透明 XAML，使用 `TextFillColorPrimaryBrush` 或 `TextFillColorSecondaryBrush`；不要降低根元素透明度。 |
| 宿主报告 `Unavailable` | 检查高对比度和远程桌面会话。 |
| `AttachAsync` 报告已有系统背景 | 移除另一个 `SystemBackdrop`；一个窗口不能由两个系统背景所有者同时控制。 |
| 调整窗口大小卡顿 | 停止在布局回调中重建材质，减少过大的表面，并检查应用自身布局工作。 |
| 截图与实时窗口不同 | 在准确的 Windows build、驱动和捕获程序上验证；可截图是实测行为，不是所有环境的统一保证。 |

如果附加失败，可以开启诊断并记录经过隐私过滤的 `Area`、`Message`、异常类型和
错误码。不得报告私人路径或捕获到的桌面内容。

## 12. 运行 Gallery

Gallery 同时是视觉测试面板和源码示例，展示：

- 覆盖整窗的透明宿主；
- 自定义标题栏 caption button 颜色；
- `LiquidGlassSurface` 与附加属性注册；
- 实时宿主与材质更新；
- 渲染器状态；
- x64 与 ARM64 项目配置。

还原、构建并启动 x64：

```powershell
dotnet restore .\LiquidGlass.WinUI3.slnx --locked-mode

dotnet build .\samples\LiquidGlass.WinUI3.Gallery\LiquidGlass.WinUI3.Gallery.csproj `
  -c Debug `
  -p:Platform=x64 `
  -p:RuntimeIdentifier=win-x64 `
  --no-restore

.\samples\LiquidGlass.WinUI3.Gallery\bin\x64\Debug\net8.0-windows10.0.22621.0\win-x64\LiquidGlass.WinUI3.Gallery.exe
```

也可以在 Visual Studio 中打开 `LiquidGlass.WinUI3.slnx`，把
`LiquidGlass.WinUI3.Gallery` 设为启动项目，选择 x64 后运行。

每次视觉改动都要检查真实窗口。应把窗口放到明亮、黑暗、高饱和、细节丰富和平坦
背景上，连续调整尺寸，跨 DPI 移动，把表面滚过视口，测试指针与键盘输入，并使用
普通截图检查结果。

## 13. 开发组件

### 开发环境

- Windows 11 build 22621 或更高版本；
- Visual Studio 工具链，并安装 Windows 应用开发、.NET 桌面开发、C++ 和
  Windows App SDK/WinUI 组件；
- .NET SDK 10；
- Git 与 PowerShell。

类库面向 .NET 8；仓库使用 C# 14，因此开发需要 .NET 10 SDK。

报告发布结果前先检查实际工具链：

```powershell
dotnet --info
dotnet --list-sdks
```

### 仓库布局

```text
src/LiquidGlass.WinUI3/              公开控件与渲染器
samples/LiquidGlass.WinUI3.Gallery/  交互式 WinUI 应用
tests/LiquidGlass.WinUI3.Tests/      单元测试与着色器编译测试
tests/LiquidGlass.WinUI3.PackageConsumer/
                                     一次性 PackageReference 冒烟应用
pack/LiquidGlass.WinUI3.Package/     按 RID 组装 NuGet 的项目
buildTransitive/                     WinUI 资源选择 targets
scripts/Pack-NuGet.ps1               发布包与消费门禁
docs/                                使用、架构和开发文档
```

生成文件应位于 `bin/`、`obj/`、`TestResults/` 或 `artifacts/`，并保持忽略。

### 构建与测试

```powershell
dotnet restore .\LiquidGlass.WinUI3.slnx --locked-mode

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

dotnet build .\LiquidGlass.WinUI3.slnx `
  -t:Rebuild `
  -c Release `
  -p:Platform=ARM64 `
  -p:RuntimeIdentifier=win-arm64 `
  --no-restore
```

ARM64 交叉构建成功不等于 ARM64 运行测试。必须明确说明是否使用了 ARM64 实机。
警告视为缺陷；类库还会把 XML 文档缺失和公开 API 分析器问题提升为错误。

## 14. 修改渲染器或公开 API

### 公开 API 或材质变化

1. 给每个公开成员添加 XML 文档；
2. 规范化非有限值并定义明确范围；
3. 添加确定性测试；
4. 更新 `PublicAPI.Unshipped.txt`；
5. 更新中英文 README、架构说明和本指南；
6. 在 Gallery 中加入对应行为；
7. 检查真实运行结果，不得宣称后端尚未支持的能力。

### 生产 Composition 变化

XAML 内容必须留在效果图之外，并验证：

- 效果源仍为 `CompositionBackdropBrush`；
- 每个表面都有独立模糊量和圆角裁剪；
- 滚动内缩不能反转表面；
- 指针移动时复用资源；
- 每个新增 Composition 对象都有释放路径；
- 初始化失败报告 `Faulted`，而不是切换后端。

### 实验 HLSL 变化

`Shaders/LiquidGlass.hlsl` 是嵌入的实验资产。常量缓冲区布局必须与
`Rendering/LiquidGlassRenderer.cs` 中对应的 C# 结构同步。

修改后：

1. 运行着色器编译测试；
2. 核对入口点和 Shader Model；
3. 检查坐标、Alpha、色彩空间和纹理边缘；
4. 手动运行实验渲染器时测试设备丢失和 Desktop Duplication 重置；
5. 在 `LiquidGlassHost` 明确选择经过评审的后端之前，不得把结果写成生产行为。

着色器编译只能证明语法和布局兼容，不能证明运行时集成完成。

### XAML 模板变化

`LiquidGlassHost` 模板必须保留位于内容呈现器下方的
`PART_CompositionLayer`。模板和默认背景必须保持透明，并保留自动化名称、键盘
焦点、高对比度和内容命中测试。

## 15. 打包与发布

包会记录 `HEAD`，因此打包前先提交需要发布的准确源码状态：

```powershell
.\scripts\Pack-NuGet.ps1
```

只有锁定依赖已经缓存时才使用 `-Offline`：

```powershell
.\scripts\Pack-NuGet.ps1 -Offline
```

脚本执行：

1. 锁定还原；
2. 中立引用程序集构建；
3. x64 与 ARM64 实现构建；
4. x64 测试；
5. NuGet 与符号包生成；
6. 包条目与 PE 架构检查；
7. portable PDB 隐私/路径检查；
8. 两个 RID 的隔离 `PackageReference` 构建与发布。

预期输出：

```text
artifacts/packages/LiquidGlass.WinUI3.0.1.0.nupkg
artifacts/packages/LiquidGlass.WinUI3.0.1.0.snupkg
```

中立 `ref/` 程序集只用于编译，不能成为运行时 fallback。

### 发布检查清单

- [ ] 中英文使用步骤描述相同 API 契约。
- [ ] 最小示例能在干净消费应用中构建。
- [ ] 不含私人路径、日志、令牌或无关项目名称。
- [ ] 锁定还原成功。
- [ ] x64 Release 构建和全部测试零警告通过。
- [ ] 已在真实窗口中检查 Gallery。
- [ ] 截图结果说明了环境边界。
- [ ] ARM64 构建成功，并如实说明实机验证状态。
- [ ] `Pack-NuGet.ps1` 通过包、符号、隐私和消费门禁。
- [ ] 已检查包内容、版本和仓库提交。
- [ ] 发布说明区分已验证行为与已知限制。
