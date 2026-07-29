# LiquidGlass.WinUI3

[简体中文](README.zh-CN.md) · **English**

LiquidGlass.WinUI3 is a reusable WinUI 3 component for rounded, live
backdrop-glass surfaces on Windows 11. It owns the DWM/Windows Composition
lifecycle while normal XAML remains responsible for content, input,
accessibility, and layout.

The repository contains the reusable library, an interactive Gallery, unit
tests, a package-consumer smoke application, and a RID-aware NuGet packaging
pipeline.

![LiquidGlass.WinUI3 Gallery over a live desktop](docs/images/gallery.png)

## Documentation

- [Architecture](docs/ARCHITECTURE.md) ·
  [架构说明](docs/ARCHITECTURE.zh-CN.md)
- [Usage and development guide](docs/DEVELOPMENT.md) ·
  [使用与开发指南](docs/DEVELOPMENT.zh-CN.md)
- [Contributing](CONTRIBUTING.md) ·
  [参与贡献](CONTRIBUTING.zh-CN.md)

## Rendering contract

The production backend uses public Windows Composition APIs:

```text
DWM HostBackdrop
  → CompositionBackdropBrush
  → per-surface GaussianBlurEffect
  → rounded clip
  → tint, rim highlight, inner/outer shadow, pointer response
  → XAML content
```

HostBackdrop and desktop pixels are not read into application memory. The
production Composition backend does not perform per-pixel HLSL displacement or
independent RGB-channel refraction. `RefractionAmount` and
`ChromaticAberration` remain backend-neutral material requests; the current
backend retains depth styling but does not apply those two sampling effects.
HLSL and Direct3D 11 code in the package is not selected automatically by
`LiquidGlassHost`.

On the Windows build used for release validation, ordinary desktop capture
preserved the complete live window without freezing or replacing its
material. This is observed behavior rather than a platform-wide guarantee:
capture results can depend on Windows, the graphics driver, remote-session
policy, and the capture application.

## Public controls

- `LiquidGlassHost` owns the window backdrop, renderer, registered surfaces,
  and cleanup.
- `LiquidGlassSurface` wraps arbitrary XAML content.
- `LiquidGlass` attached properties add the material to an existing
  `FrameworkElement`.
- `LiquidGlassMaterial` describes blur, tint, highlight, shadow, and
  backend-neutral optical requests.
- `LiquidGlassPresets.Card`, `Dense`, and `Pill` provide stable roles.
- `LiquidGlassOptions` controls quality, update rate, and host-level tint.
- `LiquidGlassCaptureStatus` reports lifecycle and renderer state.

## Add the component

Until version `0.1.0` is published to a NuGet feed, clone the repository and
use a project reference:

```xml
<ProjectReference
    Include="path\to\LiquidGlass.WinUI3\src\LiquidGlass.WinUI3\LiquidGlass.WinUI3.csproj" />
```

You can also build the validated local package and consume it from the
generated feed:

```powershell
.\scripts\Pack-NuGet.ps1

dotnet add package LiquidGlass.WinUI3 `
  --version 0.1.0 `
  --source .\artifacts\packages
```

Consumers must target Windows 11 build 22621 or later and select `x64` or
`ARM64`.

## Quick start

Place the complete window content inside one host:

```xml
<Window
    x:Class="Sample.MainWindow"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:lg="using:LiquidGlass.WinUI3">
    <lg:LiquidGlassHost
        x:Name="GlassHost"
        Background="Transparent">
        <Grid>
            <lg:LiquidGlassSurface
                Background="Transparent"
                CornerRadius="24"
                IsInteractive="True"
                Preset="Card">
                <TextBlock Text="Live backdrop glass" />
            </lg:LiquidGlassSurface>
        </Grid>
    </lg:LiquidGlassHost>
</Window>
```

Attach after the host has loaded:

```csharp
private async void OnRootLoaded(object sender, RoutedEventArgs args)
{
    await GlassHost.AttachAsync(this);
}
```

Existing controls can register through attached properties:

```xml
<Button
    Content="Continue"
    lg:LiquidGlass.CornerRadius="18"
    lg:LiquidGlass.IsEnabled="True"
    lg:LiquidGlass.IsInteractive="True"
    lg:LiquidGlass.Preset="Pill" />
```

`LiquidGlassHost` observes the window `Closed` event. If an application ends
the renderer earlier, it should explicitly call:

```csharp
await GlassHost.DisposeAsync();
```

Keep the host, window root, and registered surface backgrounds transparent.
An opaque XAML brush is intentionally composited above the glass and will hide
the live backdrop.

## Material semantics

| Property | Current Composition behavior |
| --- | --- |
| `BlurRadius` | Gaussian blur amount for the local backdrop |
| `TintOpacity` | Per-surface tint contribution |
| `HighlightOpacity` | Rim and pointer-glint strength |
| `ShadowOpacity` | Optical elevation and optional inner depth |
| `RefractionHeight` | Rim thickness, shadow depth, and optical styling |
| `RefractionAmount` | Reserved request; no pixel displacement in this backend |
| `ChromaticAberration` | Reserved request; no RGB sample separation in this backend |
| `DepthEffect` | Enables the inner depth treatment |

Material instances are immutable records. The renderer normalizes non-finite
or out-of-range values before applying them.

## Runtime and accessibility

- High-contrast mode preserves system colors and reports live glass as
  unavailable.
- Remote Desktop reports the renderer as unavailable because reliable
  window-behind sampling is not provided.
- ScrollViewer ancestors are tracked so registered surfaces are clipped and
  repositioned with their viewport.
- DPI and XAML-root changes update the renderer without reattaching the host.
- Diagnostics are off by default. The component creates no log file and stores
  no captured pixels or XAML content.

Applications can opt into privacy-filtered diagnostic events:

```csharp
LiquidGlassDiagnostics.Configure(
    LiquidGlassDiagnosticLevel.Information,
    item => Debug.WriteLine($"[{item.Area}] {item.Message}"));
```

Callbacks can arrive concurrently and should return quickly. Call
`LiquidGlassDiagnostics.Disable()` to release the sink.

## Requirements

- Windows 11 22H2, build 22621 or later
- WinUI 3 / Windows App SDK 2.3.1
- .NET 8 or later for consuming applications
- .NET SDK 10 for repository development
- x64 or ARM64

## Build and validate

```powershell
dotnet restore .\LiquidGlass.WinUI3.slnx --locked-mode

dotnet build .\LiquidGlass.WinUI3.slnx `
  -c Release `
  -p:Platform=x64 `
  --no-restore

dotnet test .\tests\LiquidGlass.WinUI3.Tests\LiquidGlass.WinUI3.Tests.csproj `
  -c Release `
  -p:Platform=x64 `
  -p:RuntimeIdentifier=win-x64 `
  --no-restore

dotnet build .\LiquidGlass.WinUI3.slnx `
  -c Release `
  -p:Platform=ARM64 `
  -p:RuntimeIdentifier=win-arm64 `
  --no-restore

.\scripts\Pack-NuGet.ps1
```

`Pack-NuGet.ps1` creates:

- an AnyCPU reference contract under `ref/`;
- real x64 and ARM64 implementations under `runtimes/`;
- WinUI PRI/XAML/XBF resources;
- deterministic portable symbols with anonymous source paths;
- clean `PackageReference` smoke builds for both architectures.

The release validation passed 55 component tests and both package-consumer
builds. ARM64 was built and inspected on x64 Windows, but not launched on a
physical ARM64 device.

## License

LiquidGlass.WinUI3 is available under the [MIT License](LICENSE). Third-party
packages retain their own terms; see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
