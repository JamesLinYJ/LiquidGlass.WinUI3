# LiquidGlass.WinUI3 development guide

[简体中文](DEVELOPMENT.zh-CN.md) · **English**

This guide describes the reproducible workflow for changing the component,
validating its runtime behavior, and producing the dual-architecture NuGet
package. Read [the architecture contract](ARCHITECTURE.md) before modifying a
renderer or public material property.

## Prerequisites

- Windows 11 build 22621 or later
- Visual Studio 2022/2026 tooling with Desktop development with .NET, C++, and
  the Windows App SDK/WinUI components
- .NET SDK 10
- Git and PowerShell 7 or Windows PowerShell 5.1
- an x64 machine for the default test and Gallery workflow

The library targets `net8.0-windows10.0.22621.0`, so applications can consume
it from .NET 8 or later. Repository builds use C# 14 and therefore require the
.NET 10 SDK.

Check the active toolchain before reporting a release result:

```powershell
dotnet --info
dotnet --list-sdks
```

## Repository layout

```text
src/LiquidGlass.WinUI3/              Public controls and renderers
samples/LiquidGlass.WinUI3.Gallery/  Interactive x64/ARM64 WinUI application
tests/LiquidGlass.WinUI3.Tests/      Unit and shader compilation tests
tests/LiquidGlass.WinUI3.PackageConsumer/
                                     Clean PackageReference smoke application
pack/LiquidGlass.WinUI3.Package/     RID-aware NuGet assembly project
buildTransitive/                     WinUI resource selection targets
scripts/Pack-NuGet.ps1               Release package and consumer gate
docs/                                Architecture and development documentation
```

Generated files belong under `bin/`, `obj/`, `TestResults/`, or `artifacts/`
and are ignored. Do not commit real desktop captures that reveal private data.
The checked-in Gallery image must be deliberately reviewed and stripped of
metadata.

## Restore, build, and test

Restore the locked dependency graph:

```powershell
dotnet restore .\LiquidGlass.WinUI3.slnx --locked-mode
```

Build and test x64:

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

Cross-build ARM64:

```powershell
dotnet build .\LiquidGlass.WinUI3.slnx `
  -t:Rebuild `
  -c Release `
  -p:Platform=ARM64 `
  -p:RuntimeIdentifier=win-arm64 `
  --no-restore
```

A successful ARM64 build is not an ARM64 runtime test. Record whether a
physical ARM64 device was actually used.

Warnings are treated as defects. The library additionally turns missing XML
documentation and public API analyzer findings into errors.

## Run the Gallery

Build and launch the unpackaged x64 Gallery:

```powershell
dotnet build .\samples\LiquidGlass.WinUI3.Gallery\LiquidGlass.WinUI3.Gallery.csproj `
  -c Debug `
  -p:Platform=x64 `
  -p:RuntimeIdentifier=win-x64

.\samples\LiquidGlass.WinUI3.Gallery\bin\x64\Debug\net8.0-windows10.0.22621.0\win-x64\LiquidGlass.WinUI3.Gallery.exe
```

The exact output folder can include an additional publish or configuration
segment if MSBuild properties are overridden. Locate the built executable
rather than copying it to another folder without its WinUI dependencies.

For every visual change, check a real running window:

- move it over light, dark, saturated, detailed, and flat backgrounds;
- change every material slider and verify that supported parameters react;
- resize continuously from each edge and corner;
- maximize, restore, move between monitors, and change DPI;
- scroll registered surfaces partially and fully out of view;
- exercise pointer hover, press, keyboard focus, and touch where available;
- inspect light, dark, high-contrast, and remote-session state;
- take an ordinary screenshot and inspect both title bar and content.

Do not infer visual correctness from a successful build or a shader unit test.

## Change recipes

### Public API or material change

1. Add XML documentation to every public member.
2. Normalize finite values and define explicit ranges.
3. Add or update unit tests.
4. Build once to obtain the PublicApiAnalyzers diagnostic.
5. move the intended signature into `PublicAPI.Unshipped.txt`;
6. update the material table and backend boundary in both READMEs and both
   architecture documents;
7. verify the Gallery exposes the new behavior without claiming unsupported
   backend capabilities.

Public records should remain immutable unless a lifecycle requirement makes
mutation necessary.

### Composition backend change

Keep XAML content outside the effect graph. Modify the private visuals below
the content presenter, then verify:

- the effect source is `CompositionBackdropBrush`;
- each registered surface has its own blur amount and rounded clip;
- scroll insets cannot become negative or invert a surface;
- resources are reused rather than recreated during pointer movement;
- every newly owned Composition object is disposed;
- an initialization failure reports `Faulted` instead of changing backend.

Avoid full-window effect graphs when only local surfaces need blur. Avoid
reading pixels to the CPU.

### Experimental HLSL change

`Shaders/LiquidGlass.hlsl` is an embedded experimental asset. Its constant
buffer layout must remain synchronized with the matching C# structs in
`Rendering/LiquidGlassRenderer.cs`.

After changing HLSL:

1. run the shader compilation tests;
2. verify the compiled entry points and Shader Model expected by the tests;
3. inspect coordinate, alpha, color-space, and texture-edge behavior;
4. test device loss and Desktop Duplication reset if the experimental renderer
   is exercised manually;
5. do not describe the effect as production behavior until
   `LiquidGlassHost` explicitly selects a reviewed backend.

Shader compilation proves syntax and layout compatibility, not visual
integration.

### XAML template change

The `LiquidGlassHost` template must retain `PART_CompositionLayer` below the
content presenter. Templates and default backgrounds must remain transparent.
Preserve automation names, keyboard focus, high contrast, and normal content
hit testing.

## Diagnostics

Diagnostics are disabled by default and the component writes no file. A
development application can subscribe explicitly:

```csharp
LiquidGlassDiagnostics.Configure(
    LiquidGlassDiagnosticLevel.Information,
    item =>
    {
        Debug.WriteLine(
            $"{item.Timestamp:O} [{item.Level}] [{item.Area}] {item.Message}");
    });
```

The sink can be invoked concurrently. Do not block it, call XAML directly from
it, or persist events without applying the host application's own privacy and
retention policy.

Useful state is also available through:

```csharp
GlassHost.CaptureStatusChanged += (_, status) =>
{
    Debug.WriteLine($"{status.State}: {status.Message}");
};
```

The status name is historical. The production backend reports Composition
lifecycle and does not store captured frames.

## Test design

Unit tests should cover deterministic logic:

- material normalization, non-finite inputs, and presets;
- rounded optics and clipping calculations;
- diagnostic redaction and sink failure isolation;
- HLSL compilation and constant-buffer contracts;
- public API shape.

Live DWM/Composition behavior requires an integration or Gallery check. Tests
must not pass merely because a fallback or opaque XAML layer hid the failed
material.

Use fictional paths and identifiers in fixtures. Never copy real logs,
screenshots, usernames, or machine information into test output.

## Packaging

Commit the exact source state before packaging. The package records `HEAD` as
its repository commit:

```powershell
.\scripts\Pack-NuGet.ps1
```

Use `-Offline` only when the locked dependencies are already present:

```powershell
.\scripts\Pack-NuGet.ps1 -Offline
```

The script performs these gates:

1. locked restore;
2. neutral reference-assembly build;
3. x64 and ARM64 implementation builds;
4. x64 tests;
5. NuGet and symbol package creation;
6. package entry and PE-machine inspection;
7. portable PDB path/privacy inspection;
8. isolated `PackageReference` restore, build, and publish for both RIDs.

Outputs are written to `artifacts/packages/`. The expected files are:

```text
LiquidGlass.WinUI3.0.1.0.nupkg
LiquidGlass.WinUI3.0.1.0.snupkg
```

The implementation DLLs are RID-specific. The neutral `ref/` assembly exists
only for compilation and must not become a runtime fallback.

## Release checklist

- [ ] working tree contains only intentional source and documentation changes;
- [ ] English and Chinese documents describe the same contract;
- [ ] no private paths, logs, tokens, or unrelated project names are present;
- [ ] locked restore succeeds;
- [ ] x64 Release build and all tests succeed with zero warnings;
- [ ] Gallery is visually inspected in a real window;
- [ ] ordinary screenshot behavior is checked and reported as environment
      specific;
- [ ] ARM64 build succeeds, with physical-device status stated honestly;
- [ ] `Pack-NuGet.ps1` passes package, symbols, privacy, and consumer gates;
- [ ] package contents and version are inspected;
- [ ] commit hash in the package matches the intended release commit;
- [ ] release notes separate verified behavior from known limits.
