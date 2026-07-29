# LiquidGlass.WinUI3 架构说明

**简体中文** · [English](ARCHITECTURE.md)

本文说明生产渲染器实际执行的工作、组件为何采用当前边界，以及哪些光学能力仍处于
实验阶段。它是维护者使用的设计契约，不代表每个图形后端都具备相同效果。

## 问题与约束

WinUI 3 可以把普通 XAML 放在系统背景上方，但可复用液体玻璃控件还需要让圆角表面
跟随布局、在滚动祖先中正确裁剪、保留正常输入与辅助功能、处理 DPI 和窗口尺寸变化，
并以确定顺序释放原生资源。

LiquidGlass.WinUI3 因此把职责分成三层：

1. XAML 负责内容、布局、输入、自动化和文字渲染。
2. `LiquidGlassHost` 把可见 XAML 元素转换成表面快照。
3. 渲染器只负责位于 XAML 内容下方的视觉材质。

生产路径优先提供稳定、实时且可出现在普通截图中的 Windows Composition 结果。它
不会把桌面像素读回托管内存，也不会在失败后静默选择另一个后端。

## 生产数据流

```mermaid
flowchart TB
    DWM[DWM HostBackdrop] --> HB[CompositionBackdropBrush]
    HB --> GB[每个表面的 GaussianBlurEffect]
    GB --> CLIP[圆角几何与祖先裁剪]
    CLIP --> TINT[局部染色]
    TINT --> DEPTH[边缘高光、内部深度、外部阴影]
    DEPTH --> CONTENT[普通 XAML 内容]

    LAYOUT[XAML 布局 / 滚动 / DPI] --> SNAP[LiquidGlassSurfaceSnapshot]
    POINTER[指针状态] --> SNAP
    MATERIAL[材质与全局选项] --> SNAP
    SNAP --> RENDERER[CompositionBackdropRenderer]
    RENDERER --> GB
    RENDERER --> CLIP
    RENDERER --> DEPTH
```

窗口背景和所有注册表面的背景必须保持透明。不透明 XAML 画刷会在背景之后合成，
因此会按设计遮住玻璃。

## 模块职责

### 公开控件层

`Controls/LiquidGlassHost.cs`

- 只允许附加到一个顶层 `Window`，重复附加同一窗口是幂等操作；
- 拥有透明窗口背板和生产渲染器；
- 注册 `LiquidGlassSurface` 与使用附加属性的元素；
- 观察布局、指针、`XamlRoot`、DPI 和 `ScrollViewer` 变化；
- 以受限更新频率合并脏几何和指针状态；
- 在 UI 线程释放渲染器、背板、订阅和计时器。

`Controls/LiquidGlassSurface.cs`

- 包裹任意 XAML 内容；
- 解析预设或显式、不可变的 `LiquidGlassMaterial`；
- 在不替换 XAML 正常命中测试的前提下跟踪按压交互；
- 加载期间向最近的 `LiquidGlassHost` 注册。

`Controls/LiquidGlass.cs`

- 通过附加属性提供相同的注册模型；
- 让现有控件保留原始类型和自动化行为；
- 只拥有注册与交互状态，不拥有控件内容。

`Themes/Generic.xaml`

- 把私有 Composition 图层放在内容呈现器下方；
- 保持公开控件模板透明；
- 是定义必需模板部件的唯一位置。

### 生产 Composition 层

`Rendering/TransparentWindowBackdrop.cs`

- 为 HWND 启用 DWM Alpha 合成；
- 通过 `Compositor.CreateHostBackdropBrush` 创建公开的
  `CompositionBackdropBrush`；
- 把画刷设置为窗口系统背景；
- 释放时恢复窗口，并释放共享系统 DispatcherQueue 租约。

`Rendering/CompositionBackdropRenderer.cs`

- 为每个已注册表面创建一个 `SurfaceVisual` 图；
- 以直接 `CompositionBackdropBrush` 作为 Win2D
  `GaussianBlurEffect` 的输入；
- 应用圆角几何、视口内缩、局部染色、边缘渐变、内部深度、投影和交互缩放；
- 按索引复用表面 Visual，只更新发生变化的属性；
- 从不把背景像素复制到 CPU。

`Rendering/SystemCompositionDispatcherQueueLease.cs`

- 对进程级系统 Composition DispatcherQueue 进行引用计数；
- 串行化获取与关闭；
- 确保最后一个所有者执行异步队列清理。

### 实验图形层

`Rendering/LiquidGlassRenderer.cs` 与 `Shaders/LiquidGlass.hlsl` 包含实验性
D3D11/DXGI 渲染器。这条路径包括 Desktop Duplication、可分离模糊目标、圆角有
符号距离场、位移和 RGB 采样代码，目前作为工程试验平台保留。

`LiquidGlassHost` **不会**实例化这个渲染器。因此：

- `RefractionAmount` 在生产后端中不会位移背景采样；
- `ChromaticAberration` 在生产后端中不会独立偏移 RGB 采样；
- `RefractionHeight` 当前控制边缘厚度、深度和阴影造型；
- HLSL 成功编译不代表运行中的 `LiquidGlassSurface` 正在使用它。

若要把实验渲染器提升为正式后端，需要独立评审后端契约、捕获循环测试、截图行为
验证、设备丢失恢复和明确的用户可见选择策略。不得通过未记录的 fallback 接入。

## 表面注册与坐标空间

所有公开尺寸都使用设备无关像素（DIP）。每次脏更新时，宿主会：

1. 把元素原点转换到宿主坐标；
2. 记录实际宽度和高度；
3. 与每个祖先 `ScrollViewer` 的视口求交；
4. 解析圆角、材质和交互状态；
5. 向渲染器发送不可变的 `LiquidGlassSurfaceSnapshot`。

Composition Visual 位于宿主逻辑坐标空间。`XamlRoot.RasterizationScale` 变化会
使全部快照失效，从而在 DPI 变化后保持对齐。有效视口之外的表面会被省略，而不会
绘制在已裁剪内容后方。

该模型假定注册元素是同一个 `LiquidGlassHost` 的后代。跨窗口表面以及需要任意
非轴对齐裁剪的变换不在当前契约内。

## 更新策略与性能

渲染器由事件驱动。布局、滚动、选项变化或交互会标记几何或指针状态为脏。
`DispatcherQueueTimer` 合并这些更新，并在没有待处理工作时停止。

- `MaximumFrameRate` 会规范到每秒 15–120 次更新。
- `EnergySaver` 把视觉更新限制为每秒 30 次。
- 只有指针变化时不会重建表面几何；
- 材质未变化时不会重建模糊或形状资源；
- 表面 Visual 会复用，活动表面数量减少时只隐藏多余实例。

当前后端不运行持续桌面复制循环。DWM 与 Windows Composition 独立更新
HostBackdrop，组件只更新自己的材质几何和交互状态。应用仍应避免在
`LayoutUpdated`、诊断回调和指针处理程序中执行昂贵工作。

## 线程与所有权

`AttachAsync` 必须在所属 WinUI UI 线程调用。表面注册、快照生成和 Composition
Visual 修改也都留在该线程。

`DisposeAsync` 可以从其他线程调用：它会通过宿主 `DispatcherQueue` 调度清理。
清理会遍历全部可达资源；如果一个或多个释放步骤失败，则报告
`AggregateException`。局部失败不会有意跳过后续资源清理。

可选诊断接收器是进程级的，可能被并发调用。它必须快速返回；如果需要修改 XAML，
必须自行调度到 UI 线程。

## 失败与可用性模型

公开状态通过 `CaptureStatus` 和 `CaptureStatusChanged` 报告：

```text
Detached → Starting → Active
                    ↘ Unavailable
                    ↘ Faulted
Active / Unavailable / Faulted → Disposed
```

高对比度模式报告 `Unavailable`，以保留系统配色。远程桌面也报告
`Unavailable`，因为可靠的窗口后方采样不属于当前契约。Composition 初始化失败
报告 `Faulted`。

组件没有隐藏的 Acrylic、Mica、静态图片或模拟渐变 fallback。应用可以检查状态，
自行选择适合其辅助功能要求的呈现方式。

类型名 `LiquidGlassCaptureStatus` 为保持 API 稳定而保留。在生产后端中，它描述
渲染器/背景生命周期，并不表示组件会捕获或存储桌面帧。

## 隐私与截图行为

生产渲染器在合成器内部采样 HostBackdrop。它不会把像素读回应用内存、保存截图、
检查 XAML 内容或创建日志文件。

诊断需要显式开启。组件会在交付前移除已知用户路径、来自环境的机器标识、进程/
线程标签和换行。应用要对自己的诊断接收器所做的任何持久化负责。

在实测 Windows 环境中，普通桌面截图保留了实时材质。这是实验观察，而非平台级
保证。不同 Windows build、捕获 API、显卡驱动、远程策略和受保护内容都可能产生
不同结果。

## 材质映射

| 公开请求 | 生产机制 | 边界 |
| --- | --- | --- |
| `BlurRadius` | 每个表面的 Win2D `GaussianBlurEffect` | 规范到 0–32 DIP |
| `TintOpacity` | 局部 `CompositionColorBrush` | 组合染色有上限 |
| `HighlightOpacity` | 以指针为中心的渐变边缘 | 属于造型，不是光谱 Fresnel |
| `ShadowOpacity` | 投影与可选内部深度 | 不模拟物理光传输 |
| `RefractionHeight` | 边缘宽度及深度/阴影参数 | 不位移采样 |
| `RefractionAmount` | 保留在材质契约中 | 生产后端未使用 |
| `ChromaticAberration` | 保留在材质契约中 | 生产后端未使用 |
| `DepthEffect` | 径向内部边界处理 | Composition 近似 |

## 证据与验证边界

仓库验证以下内容：

- 材质规范化和预设值；
- 无需真实窗口即可测试的 Composition 光学计算；
- 隐私过滤和诊断接收器行为；
- HLSL 作为实验资产能够编译；
- x64 单元测试；
- x64 与 ARM64 构建；
- RID 专属包内容、PE 架构、WinUI 资源、SourceLink 路径和干净的包消费构建。

发布机器实际运行了 x64 Gallery 与普通截图检查。ARM64 在 x64 Windows 上完成
交叉构建和包检查，尚未在真实 ARM64 硬件上启动。项目没有声称在所有显卡驱动或
捕获程序上行为完全一致。

## 扩展规则

修改应保持以下边界：

1. 公开 XAML 内容必须位于材质上方，并与材质实现解耦；
2. 后端必须报告真实能力，不得静默模拟不支持的光学效果；
3. 新增原生资源必须具备明确所有权和确定性释放流程；
4. 布局输入使用 DIP，并在记录清楚的边界转换；
5. 公开 API 变化必须更新分析器基线和两种语言文档；
6. 任何后端默认都不得持久化像素、XAML 内容或本地标识；
7. 新后端必须显式选择并独立验证。
