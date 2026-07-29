# LiquidGlass.WinUI3 architecture

[简体中文](ARCHITECTURE.zh-CN.md) · **English**

This document explains what the production renderer does, why the component is
split at its current boundaries, and which optical features remain
experimental. It is a design contract for maintainers, not a promise that every
graphics backend exposes identical effects.

## Problem and constraints

WinUI 3 can place ordinary XAML over a system backdrop, but a reusable
liquid-glass control also has to keep rounded surfaces aligned with layout,
clip them through scrolling ancestors, preserve normal input and accessibility,
survive DPI and window-size changes, and release native resources in a
deterministic order.

LiquidGlass.WinUI3 therefore separates three responsibilities:

1. XAML owns content, layout, input, automation, and text rendering.
2. `LiquidGlassHost` translates visible XAML elements into surface snapshots.
3. a renderer owns only the visual material below that XAML content.

The production path prioritizes a stable, live, screenshot-visible Windows
Composition result. It does not read desktop pixels into managed memory and
does not silently select another backend after a failure.

## Production data flow

```mermaid
flowchart TB
    DWM[DWM HostBackdrop] --> HB[CompositionBackdropBrush]
    HB --> GB[Per-surface GaussianBlurEffect]
    GB --> CLIP[Rounded geometry and ancestor clip]
    CLIP --> TINT[Local tint]
    TINT --> DEPTH[Rim highlight, inner depth, outer shadow]
    DEPTH --> CONTENT[Normal XAML content]

    LAYOUT[XAML layout / scroll / DPI] --> SNAP[LiquidGlassSurfaceSnapshot]
    POINTER[Pointer state] --> SNAP
    MATERIAL[Material and options] --> SNAP
    SNAP --> RENDERER[CompositionBackdropRenderer]
    RENDERER --> GB
    RENDERER --> CLIP
    RENDERER --> DEPTH
```

The window background and all registered surface backgrounds must remain
transparent. An opaque XAML brush is composited after the backdrop and will
hide it by design.

## Module responsibilities

### Public control layer

`Controls/LiquidGlassHost.cs`

- attaches exactly once to one top-level `Window`;
- owns the transparent window backdrop and production renderer;
- registers `LiquidGlassSurface` instances and attached-property elements;
- observes layout, pointer, `XamlRoot`, DPI, and `ScrollViewer` changes;
- batches dirty geometry and pointer state at a bounded update rate;
- disposes renderer, backdrop, subscriptions, and timers on the UI thread.

`Controls/LiquidGlassSurface.cs`

- wraps arbitrary XAML content;
- resolves a preset or explicit immutable `LiquidGlassMaterial`;
- tracks pressed interaction without replacing normal XAML hit testing;
- registers with the nearest `LiquidGlassHost` while loaded.

`Controls/LiquidGlass.cs`

- exposes the same registration model through attached properties;
- lets existing controls retain their original type and automation behavior;
- owns only registration and interaction state, not the control content.

`Themes/Generic.xaml`

- places the private Composition layer below the content presenter;
- keeps the public control templates transparent;
- remains the only location that should define the required template part.

### Production Composition layer

`Rendering/TransparentWindowBackdrop.cs`

- enables DWM alpha composition for the HWND;
- creates a public `CompositionBackdropBrush` through
  `Compositor.CreateHostBackdropBrush`;
- assigns the brush as the window system backdrop;
- restores the window and releases the shared system dispatcher queue lease
  during disposal.

`Rendering/CompositionBackdropRenderer.cs`

- creates one `SurfaceVisual` graph for each registered surface;
- uses a direct `CompositionBackdropBrush` as the input to a Win2D
  `GaussianBlurEffect`;
- applies rounded geometry, viewport insets, local tint, rim gradient, inner
  depth, drop shadow, and interaction scale;
- reuses surface visuals by index and updates only changed properties;
- never copies backdrop pixels to the CPU.

`Rendering/SystemCompositionDispatcherQueueLease.cs`

- reference-counts the process-wide system Composition dispatcher queue;
- serializes acquisition and shutdown;
- ensures the last owner performs asynchronous queue teardown.

### Experimental graphics layer

`Rendering/LiquidGlassRenderer.cs` and `Shaders/LiquidGlass.hlsl` contain an
experimental D3D11/DXGI renderer. That path includes Desktop Duplication,
separable blur targets, a rounded signed-distance field, displacement, and RGB
sampling code. It is retained as an engineering test bed.

`LiquidGlassHost` does **not** instantiate this renderer. Consequently:

- `RefractionAmount` does not displace backdrop samples in the production
  backend;
- `ChromaticAberration` does not independently offset RGB samples in the
  production backend;
- `RefractionHeight` currently controls rim thickness, depth, and shadow
  styling;
- the presence or successful compilation of the HLSL shader is not evidence
  that a running `LiquidGlassSurface` uses it.

Promoting the experimental renderer requires a separately reviewed backend
contract, capture-loop tests, screenshot behavior verification, device-loss
recovery, and an explicit user-visible selection policy. It must not be
connected through an undocumented fallback.

## Surface registration and coordinate spaces

All public sizes are device-independent pixels (DIPs). On each dirty update,
the host:

1. transforms the element origin into host coordinates;
2. records actual width and height;
3. intersects the surface with each ancestor `ScrollViewer` viewport;
4. resolves corner radii, material, and interaction state;
5. sends an immutable `LiquidGlassSurfaceSnapshot` to the renderer.

The Composition visual is positioned in the host's logical coordinate space.
`XamlRoot.RasterizationScale` changes invalidate all snapshots so the renderer
can stay aligned after DPI changes. Surfaces outside their effective viewport
are omitted rather than rendered behind clipped content.

This model assumes registered elements are descendants of the same
`LiquidGlassHost`. Cross-window surfaces and transforms that require arbitrary
non-axis-aligned clipping are outside the current contract.

## Update policy and performance

The renderer is event-driven. Layout, scrolling, option changes, or interaction
mark either geometry or pointer state dirty. A `DispatcherQueueTimer` coalesces
those updates and stops when no work remains.

- `MaximumFrameRate` is normalized to 15–120 updates per second.
- `EnergySaver` caps visual updates at 30 per second.
- pointer-only changes do not rebuild surface geometry;
- unchanged materials do not recreate blur or shape resources;
- surface visuals are reused and hidden when the active surface count shrinks.

The current backend does not run a continuous desktop-copy loop. DWM and
Windows Composition update HostBackdrop independently, while the component
updates only its own material geometry and interaction state. Application code
must still avoid expensive work in `LayoutUpdated`, diagnostics callbacks, and
pointer handlers.

## Threading and ownership

`AttachAsync` must run on the owning WinUI UI thread. Surface registration,
snapshot generation, and Composition visual mutation also remain on that
thread.

`DisposeAsync` is safe to call from another thread: it marshals cleanup through
the host's `DispatcherQueue`. Cleanup proceeds through all reachable resources
and reports an `AggregateException` if one or more releases fail. A partial
failure does not intentionally skip later cleanup.

The optional diagnostic sink is process-wide and may be called concurrently.
It must return quickly and must not mutate XAML directly without dispatching to
the UI thread.

## Failure and availability model

The public state sequence is reported through `CaptureStatus` and
`CaptureStatusChanged`:

```text
Detached → Starting → Active
                    ↘ Unavailable
                    ↘ Faulted
Active / Unavailable / Faulted → Disposed
```

High-contrast mode reports `Unavailable` to preserve system colors. Remote
Desktop also reports `Unavailable` because reliable window-behind sampling is
not part of the current contract. Composition initialization failures report
`Faulted`.

There is no hidden Acrylic, Mica, static-image, or simulated-gradient fallback.
The application can inspect the state and choose its own accessible
presentation.

The type name `LiquidGlassCaptureStatus` is retained for API stability. In the
production backend it describes renderer/backdrop lifecycle; it does not imply
that the component captures or stores desktop frames.

## Privacy and capture behavior

The production renderer samples HostBackdrop inside the compositor. It does not
read pixels into application memory, save screenshots, inspect XAML content, or
create log files.

Diagnostics are opt-in. Before delivery, the component removes known user
paths, environment-derived machine identifiers, process/thread labels, and
line breaks. The application owns any persistence performed by its diagnostic
sink.

Ordinary desktop screenshots preserved the live material during validation on
the measured Windows environment. That result is empirical. Different Windows
builds, capture APIs, graphics drivers, remote policies, and protected content
can produce different results.

## Material mapping

| Public request | Production mechanism | Boundary |
| --- | --- | --- |
| `BlurRadius` | Win2D `GaussianBlurEffect` per surface | normalized to 0–32 DIP |
| `TintOpacity` | local `CompositionColorBrush` | combined tint is capped |
| `HighlightOpacity` | pointer-centered gradient rim | stylistic, not spectral Fresnel |
| `ShadowOpacity` | drop shadow and optional inner depth | no physical light transport |
| `RefractionHeight` | rim width and depth/shadow parameters | no sample displacement |
| `RefractionAmount` | retained in material contract | unused by production backend |
| `ChromaticAberration` | retained in material contract | unused by production backend |
| `DepthEffect` | radial inner boundary treatment | composition approximation |

## Evidence and validation boundaries

The repository validates:

- material normalization and preset values;
- Composition optics calculations that can be tested without a live window;
- privacy filtering and diagnostic sink behavior;
- HLSL compilation as an experimental asset;
- x64 unit tests;
- x64 and ARM64 builds;
- RID-specific package contents, PE architecture, WinUI resources, SourceLink
  paths, and clean package-consumer builds.

The release machine executed the x64 Gallery and ordinary screenshot checks.
ARM64 was cross-built and package-inspected on x64 Windows; it was not launched
on physical ARM64 hardware. There is no automated claim of identical behavior
across every graphics driver or capture program.

## Extension rules

Changes should preserve these boundaries:

1. public XAML content must stay above and independent from the material;
2. a backend must report its real capability instead of silently simulating
   unsupported optics;
3. new native resources need explicit ownership and deterministic release;
4. layout input is expressed in DIPs and converted at a documented boundary;
5. public API changes update the analyzer baseline and both language docs;
6. no backend may persist pixels, XAML content, or local identifiers by
   default;
7. a new backend must be selected explicitly and validated independently.
