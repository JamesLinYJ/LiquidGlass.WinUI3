# LiquidGlass.WinUI3 usage and development guide

[简体中文](DEVELOPMENT.zh-CN.md) · **English**

This guide serves two readers:

- **application developers** can follow Sections 1–11 to integrate
  LiquidGlass.WinUI3 into a WinUI 3 window;
- **component contributors** can continue from Section 12 to build, test, and
  package the repository.

For the renderer's ownership and capability contract, see
[Architecture](ARCHITECTURE.md). The runnable
[Gallery](../samples/LiquidGlass.WinUI3.Gallery/) is the authoritative visual
sample.

## Choose the API you need

| Goal | API |
| --- | --- |
| Give a new content region a glass background | `LiquidGlassSurface` |
| Add glass to an existing `Button`, `Border`, or panel | `LiquidGlass` attached properties |
| Set window-wide tint and update policy | `LiquidGlassHost.Options` |
| Select a ready-made surface role | `LiquidGlassPreset` |
| Override blur, tint, highlight, or depth | `LiquidGlassMaterial` |
| Observe renderer availability | `CaptureStatus` and `CaptureStatusChanged` |
| Receive opt-in diagnostic events | `LiquidGlassDiagnostics` |

Use one `LiquidGlassHost` as the root material host for each window. Every
registered surface must be a descendant of that host.

## 1. Requirements and rendering contract

Consuming applications need:

- Windows 11 22H2, build 22621 or later;
- a WinUI 3 desktop application using Windows App SDK 2.3.1;
- .NET 8 or later;
- an explicit `x64` or `ARM64` target.

The production backend is:

```text
DWM HostBackdrop
  → CompositionBackdropBrush
  → per-surface GaussianBlurEffect
  → rounded clip
  → tint, rim highlight, inner/outer shadow, pointer response
  → normal XAML content
```

The material is rendered below normal XAML. Text, input, keyboard navigation,
and UI Automation remain standard WinUI behavior.

The production backend does not perform HLSL sample displacement or independent
RGB-channel separation. `RefractionAmount` and `ChromaticAberration` are
backend-neutral requests retained for future renderers; changing them does not
change the current Composition result.

## 2. Add the library

### Use a project reference

Until `0.1.0` is published to a NuGet feed, clone the repository next to your
application and reference the library project:

```xml
<ItemGroup>
  <ProjectReference
    Include="..\LiquidGlass.WinUI3\src\LiquidGlass.WinUI3\LiquidGlass.WinUI3.csproj" />
</ItemGroup>
```

Your WinUI application should target a concrete architecture:

```xml
<PropertyGroup>
  <TargetFramework>net8.0-windows10.0.22621.0</TargetFramework>
  <TargetPlatformMinVersion>10.0.22621.0</TargetPlatformMinVersion>
  <Platforms>x64;ARM64</Platforms>
  <RuntimeIdentifiers>win-x64;win-arm64</RuntimeIdentifiers>
  <UseWinUI>true</UseWinUI>
</PropertyGroup>
```

The package contains a neutral compile-time reference assembly, but its
implementations and WinUI resources are RID-specific. Do not run the
application as `AnyCPU`.

### Use a locally built NuGet package

From the component repository:

```powershell
.\scripts\Pack-NuGet.ps1
```

Then add the generated package to the application:

```powershell
dotnet add package LiquidGlass.WinUI3 `
  --version 0.1.0 `
  --source path\to\LiquidGlass.WinUI3\artifacts\packages
```

The packaging script validates x64 and ARM64 runtime assets before producing
the local feed.

## 3. Build a complete minimal window

The minimal integration has four required parts:

1. declare the `LiquidGlass.WinUI3` XAML namespace;
2. place all window content inside one transparent `LiquidGlassHost`;
3. call `AttachAsync` after the root is loaded;
4. call `DisposeAsync` when the window closes.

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
                            Text="Live liquid glass"
                            Style="{ThemeResource TitleTextBlockStyle}"
                            Foreground="{ThemeResource TextFillColorPrimaryBrush}" />
                        <TextBlock
                            Text="This content remains normal accessible XAML."
                            TextWrapping="Wrap"
                            Foreground="{ThemeResource TextFillColorSecondaryBrush}" />
                        <TextBlock
                            x:Name="StatusText"
                            Text="Waiting for the renderer…"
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
        Title = "Liquid glass sample";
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
            StatusText.Text = $"Renderer failed: {exception.Message}";
        }
    }

    private void OnCaptureStatusChanged(
        object? sender,
        LiquidGlassCaptureStatus status)
    {
        void Update() =>
            StatusText.Text = string.IsNullOrWhiteSpace(status.Message)
                ? status.State.ToString()
                : $"{status.State}: {status.Message}";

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

`AttachAsync` is idempotent for the same host and window, but the host cannot
move to a different window. Attach it once rather than during every navigation
or size change.

`LiquidGlassHost` also observes the window's `Closed` event. Explicit disposal
is still recommended when the application owns the lifecycle because it makes
cleanup failures observable.

## 4. Add glass surfaces

### Wrap new content with `LiquidGlassSurface`

Use `LiquidGlassSurface` when the glass region is itself a content container:

```xml
<lg:LiquidGlassSurface
    Padding="20"
    Background="Transparent"
    CornerRadius="20"
    IsInteractive="True"
    Preset="Dense">
    <Grid>
        <!-- Any normal XAML content -->
    </Grid>
</lg:LiquidGlassSurface>
```

The surface registers when loaded and unregisters when unloaded. Its content
remains above the Composition material.

### Add glass to an existing element

Use attached properties when replacing the control type would be inconvenient:

```xml
<Button
    Padding="20,10"
    Background="Transparent"
    Content="Continue"
    lg:LiquidGlass.IsEnabled="True"
    lg:LiquidGlass.IsInteractive="True"
    lg:LiquidGlass.CornerRadius="18"
    lg:LiquidGlass.Preset="Pill" />
```

`LiquidGlass.IsEnabled="True"` is required for attached-property registration.
The element must already be inside a `LiquidGlassHost`.

An existing control template can draw its own background above the glass. Set
that background to transparent when the material should remain fully visible,
or keep a translucent state brush when the application intentionally wants an
additional visual state.

## 5. Choose a preset or custom material

The built-in surface roles are:

| Preset | Intended role |
| --- | --- |
| `Card` | balanced cards and dashboard regions |
| `Dense` | data-dense panels that need stronger blur |
| `Pill` | compact controls, navigation selections, and buttons |

Choose a preset in XAML:

```xml
<lg:LiquidGlassSurface Preset="Card" />
```

Or derive an immutable custom material in C#:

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

Setting `Material` overrides `Preset` until `Material` is set back to
`null`.

### Production material behavior

| Property | Accepted range | Current Composition behavior |
| --- | ---: | --- |
| `BlurRadius` | 0–32 DIP | per-surface Gaussian blur |
| `TintOpacity` | 0–0.65 | local color contribution |
| `HighlightOpacity` | 0–1 | rim and pointer-glint strength |
| `ShadowOpacity` | 0–1 | outer shadow and optional inner depth |
| `RefractionHeight` | 0–48 DIP | rim thickness and depth/shadow styling |
| `DepthEffect` | Boolean | enables the inner depth treatment |
| `RefractionAmount` | 0–64 DIP | retained request; no production displacement |
| `ChromaticAberration` | 0–4 | retained request; no production RGB separation |

Non-finite and out-of-range values are normalized before they reach
Composition. The material records are immutable, so a `with` expression is the
preferred way to derive variants.

## 6. Configure the window host

`LiquidGlassOptions` controls the host-level tint and update policy:

```csharp
GlassHost.Options = LiquidGlassBackdropPresets.Balanced with
{
    Quality = LiquidGlassQuality.High,
    MaximumFrameRate = 60
};
```

Ready-made host profiles are:

| Profile | Behavior |
| --- | --- |
| `Clear` | no host-level tint |
| `Balanced` | subtle cool tint |
| `Immersive` | stronger dark-blue tint |

`BackdropTintOpacity` is added to each material's `TintOpacity` and applied only
inside registered surfaces. It does not place an opaque color over the entire
window.

`MaximumFrameRate` is normalized to 15–120 updates per second. It limits
component layout and pointer updates, not DWM's own HostBackdrop refresh.
`EnergySaver` caps those updates at 30 per second.

## 7. React to renderer state

Read the latest value from `GlassHost.CaptureStatus` or subscribe to
`CaptureStatusChanged`.

| State | Meaning |
| --- | --- |
| `Detached` | the host has not attached |
| `Starting` | Composition resources are being created |
| `Active` | the production material is running |
| `Unavailable` | the environment is intentionally unsupported |
| `Faulted` | initialization or rendering failed |
| `Disposed` | native and Composition resources were released |

High-contrast mode and Remote Desktop report `Unavailable`. The component does
not silently replace live glass with Acrylic, Mica, an image, or a simulated
gradient. Keep important content as ordinary XAML and let the application
choose an accessible presentation when live glass is unavailable.

`LiquidGlassCaptureStatus` is a historical public name. For the production
Composition backend it reports renderer and backdrop lifecycle; it does not
mean that the component stores desktop frames.

## 8. Enable diagnostics

Diagnostics are disabled by default. The component creates no log file.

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

The callback can arrive concurrently and should return quickly. It must
dispatch before touching XAML. The component removes known local paths and
machine identifiers before invoking the sink, but the application remains
responsible for any persistence and retention policy.

Disable and release the sink with:

```csharp
LiquidGlassDiagnostics.Disable();
```

## 9. Layout, title bars, and accessibility

- Keep the window root, `LiquidGlassHost`, registered surfaces, and any
  intervening full-size panels transparent.
- Use normal theme resources for text instead of lowering the opacity of an
  entire content tree.
- Place each registered surface under the host in the same visual tree.
- Give the surface a non-zero measured size before expecting a material.
- `ScrollViewer` ancestors are tracked automatically; the material is
  intersected with the visible viewport.
- DPI and `XamlRoot` changes invalidate surface geometry automatically.
- Native title-bar extension and caption-button colors remain application
  responsibilities. The Gallery demonstrates one implementation.
- Screen readers, keyboard focus, and control semantics come from the normal
  XAML content, not the Composition material.
- In high contrast, preserve system colors instead of trying to force the
  material active.

One host per window gives each window an independent Composition lifecycle.
Cross-window surfaces and arbitrary non-axis-aligned clipping are outside the
current contract.

## 10. Keep resizing and interaction smooth

The production backend does not run a desktop-copy loop. DWM updates
HostBackdrop, while the component updates geometry only when layout, scrolling,
options, or pointer state becomes dirty.

For predictable performance:

- create one host per window rather than one host per card;
- use many surfaces under that host;
- reuse `LiquidGlassMaterial` instances or derive them only when settings
  actually change;
- do not assign a new material on every pointer event—the built-in interactive
  behavior already updates its visual state;
- avoid full-window glass surfaces when only a small region needs blur;
- avoid expensive application work in `LayoutUpdated`, pointer handlers, and
  diagnostic sinks;
- use `EnergySaver` when high-frequency interaction is unnecessary;
- test continuous edge and corner resizing over detailed backgrounds.

The host coalesces dirty snapshots with a `DispatcherQueueTimer` and stops the
timer when no work remains.

## 11. Troubleshooting

| Symptom | Check |
| --- | --- |
| The window or card is solid white | Find an opaque `Background`, root brush, or control-template fill above the material. |
| The surface is transparent but not blurred | Confirm `CaptureStatus.State == Active`, place detailed content behind the window, and raise `BlurRadius`. |
| A surface does not appear | Confirm it is loaded, visible, has non-zero size, is inside the host, and uses `LiquidGlass.IsEnabled="True"` when attached properties are used. |
| Changing `RefractionAmount` does nothing | Expected in the production Composition backend; pixel displacement belongs to the experimental renderer. |
| Changing `ChromaticAberration` does nothing | Expected in the production Composition backend; independent RGB sampling is not connected. |
| Text is pale or washed out | Keep text as normal opaque XAML and use `TextFillColorPrimaryBrush` or `TextFillColorSecondaryBrush`; do not reduce root opacity. |
| The host reports `Unavailable` | Check high-contrast mode and whether the app is running through Remote Desktop. |
| `AttachAsync` reports an existing system backdrop | Remove the other `SystemBackdrop`; one window cannot have two owners. |
| Resizing stutters | Stop recreating materials in layout callbacks, reduce oversized surfaces, and check application-side layout work. |
| A screenshot differs from the live window | Test the exact Windows build, driver, and capture program; screenshot visibility is observed behavior, not a universal platform guarantee. |

If attachment fails, enable diagnostics and record the privacy-filtered
`Area`, `Message`, exception type, and error code. Do not report private paths
or captured desktop content.

## 12. Run the Gallery

The Gallery is both a visual test surface and a source example for:

- a full-window transparent host;
- custom title-bar caption colors;
- `LiquidGlassSurface` and attached-property registration;
- live host and material updates;
- renderer status;
- x64 and ARM64 project configuration.

Restore, build, and launch x64:

```powershell
dotnet restore .\LiquidGlass.WinUI3.slnx --locked-mode

dotnet build .\samples\LiquidGlass.WinUI3.Gallery\LiquidGlass.WinUI3.Gallery.csproj `
  -c Debug `
  -p:Platform=x64 `
  -p:RuntimeIdentifier=win-x64 `
  --no-restore

.\samples\LiquidGlass.WinUI3.Gallery\bin\x64\Debug\net8.0-windows10.0.22621.0\win-x64\LiquidGlass.WinUI3.Gallery.exe
```

You can also open `LiquidGlass.WinUI3.slnx` in Visual Studio, select
`LiquidGlass.WinUI3.Gallery` as the startup project, choose x64, and run it.

For every visual change, inspect a real window over light, dark, saturated,
detailed, and flat backgrounds. Resize it continuously, move it across DPI
boundaries, scroll surfaces through viewports, test pointer and keyboard input,
and take an ordinary screenshot.

## 13. Develop the component

### Development prerequisites

- Windows 11 build 22621 or later;
- Visual Studio tooling with Windows application development, .NET desktop
  development, C++, and Windows App SDK/WinUI components;
- .NET SDK 10;
- Git and PowerShell.

The library targets .NET 8, while repository development uses C# 14 and
therefore requires the .NET 10 SDK.

Check the measured toolchain before reporting release results:

```powershell
dotnet --info
dotnet --list-sdks
```

### Repository layout

```text
src/LiquidGlass.WinUI3/              Public controls and renderers
samples/LiquidGlass.WinUI3.Gallery/  Interactive WinUI application
tests/LiquidGlass.WinUI3.Tests/      Unit and shader compilation tests
tests/LiquidGlass.WinUI3.PackageConsumer/
                                     Disposable PackageReference smoke app
pack/LiquidGlass.WinUI3.Package/     RID-aware NuGet assembly project
buildTransitive/                     WinUI resource selection targets
scripts/Pack-NuGet.ps1               Release package and consumer gate
docs/                                Usage, architecture, and development docs
```

Generated output belongs under `bin/`, `obj/`, `TestResults/`, or `artifacts/`
and is ignored.

### Build and test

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

A successful ARM64 cross-build is not an ARM64 runtime test. State explicitly
whether physical ARM64 hardware was used. Warnings are defects; the library
also treats missing XML documentation and public API analyzer findings as
errors.

## 14. Change a renderer or public API

### Public API or material changes

1. Add XML documentation to every public member.
2. Normalize non-finite values and define explicit ranges.
3. Add deterministic tests.
4. Update `PublicAPI.Unshipped.txt`.
5. Update the English and Chinese README, architecture document, and this
   guide.
6. Add the behavior to the Gallery.
7. verify the real running result without claiming unsupported backend
   capabilities.

### Production Composition changes

Keep XAML content outside the effect graph. Verify that:

- the effect source remains `CompositionBackdropBrush`;
- every surface has its own blur amount and rounded clip;
- scroll insets cannot invert a surface;
- pointer movement reuses resources;
- every newly owned Composition object is disposed;
- initialization failure reports `Faulted` rather than changing backend.

### Experimental HLSL changes

`Shaders/LiquidGlass.hlsl` is an embedded experimental asset. Keep its constant
buffer layout synchronized with the C# structs in
`Rendering/LiquidGlassRenderer.cs`.

After changing it:

1. run shader compilation tests;
2. verify entry points and Shader Model;
3. inspect coordinates, alpha, color space, and texture edges;
4. test device loss and Desktop Duplication reset when exercising the
   experimental renderer;
5. do not describe the result as production behavior until
   `LiquidGlassHost` explicitly selects a reviewed backend.

Shader compilation proves syntax and layout compatibility, not runtime
integration.

### XAML template changes

The `LiquidGlassHost` template must retain `PART_CompositionLayer` below the
content presenter. Templates and default backgrounds must stay transparent.
Preserve automation names, keyboard focus, high contrast, and content hit
testing.

## 15. Package and release

Commit the exact source state before packaging because the package records
`HEAD`:

```powershell
.\scripts\Pack-NuGet.ps1
```

Use `-Offline` only when locked dependencies are already cached:

```powershell
.\scripts\Pack-NuGet.ps1 -Offline
```

The script performs:

1. locked restore;
2. neutral reference-assembly build;
3. x64 and ARM64 implementation builds;
4. x64 tests;
5. NuGet and symbol package creation;
6. package entry and PE-machine inspection;
7. portable PDB privacy/path inspection;
8. isolated `PackageReference` build and publish for both RIDs.

Expected output:

```text
artifacts/packages/LiquidGlass.WinUI3.0.1.0.nupkg
artifacts/packages/LiquidGlass.WinUI3.0.1.0.snupkg
```

The neutral `ref/` assembly exists only for compilation and must not become a
runtime fallback.

### Release checklist

- [ ] English and Chinese usage steps describe the same API contract.
- [ ] The minimal sample builds in a clean consuming application.
- [ ] No private paths, logs, tokens, or unrelated project names are present.
- [ ] Locked restore succeeds.
- [ ] x64 Release build and all tests pass with zero warnings.
- [ ] The Gallery is inspected in a real window.
- [ ] Screenshot results are reported with their environment boundary.
- [ ] ARM64 build succeeds and physical-device status is stated honestly.
- [ ] `Pack-NuGet.ps1` passes package, symbols, privacy, and consumer gates.
- [ ] Package contents, version, and repository commit are inspected.
- [ ] Release notes separate verified behavior from known limits.
