# Contributing to LiquidGlass.WinUI3

[简体中文](CONTRIBUTING.zh-CN.md) · **English**

Contributions are welcome when they preserve the component's explicit
rendering, accessibility, privacy, and lifecycle contracts. Start with
[the architecture document](docs/ARCHITECTURE.md) and use
[the usage and development guide](docs/DEVELOPMENT.md) for the validation
workflow.

## Before changing code

- Open or reference an issue for behavior changes that affect public API,
  backend selection, capture behavior, packaging, or platform support.
- Keep normal XAML responsible for content, input, text, and automation.
- Do not introduce a silent Acrylic, Mica, static-image, or simulated-gradient
  fallback.
- Treat the D3D11/HLSL renderer as experimental until an explicit backend
  contract and runtime integration are reviewed.
- Use only public APIs and dependencies whose licenses permit redistribution.

## Code requirements

- Follow the nearest `AGENTS.md` and existing repository conventions.
- Add the required repository-relative header to every new handwritten C#,
  HLSL, test, or script file.
- Give every public API XML documentation.
- Make native-resource ownership, thread affinity, cancellation, and disposal
  explicit.
- Keep user content and pixels out of diagnostics and persistent storage.
- Never commit local paths, usernames, machine identifiers, tokens, real logs,
  or unreviewed desktop screenshots.
- Do not ignore build warnings.

## Validation

At minimum, run the locked restore, x64 Release build, and x64 tests documented
in the development guide. Renderer, template, material, or interaction changes
also require a real Gallery inspection.

Run the ARM64 build for changes that can affect compilation, resources,
packaging, native interop, or public API. A cross-build must be described as a
cross-build unless the result was launched on physical ARM64 hardware.

Before a release or packaging change, run:

```powershell
.\scripts\Pack-NuGet.ps1
```

The package gate must pass without skipping privacy, symbol, architecture, or
consumer checks.

## Public API and documentation

Intentional public API changes must update
`src/LiquidGlass.WinUI3/PublicAPI.Unshipped.txt`. Keep the English and Chinese
README, architecture document, and development guide synchronized when a
capability or boundary changes.

Write claims at the level of evidence:

- a compiled shader is not an integrated renderer;
- a successful ARM64 build is not an ARM64 runtime test;
- one screenshot test is not a guarantee for every capture API;
- a visual approximation must not be called per-pixel refraction.

## Pull requests

A focused pull request should contain:

- the problem and intended behavior;
- the mechanism and affected ownership boundaries;
- tests and real-window checks performed;
- screenshots for visual changes, with private information removed;
- known limitations and unverified environments;
- any public API, dependency, package, or bilingual documentation update.

By contributing, you agree that your contribution is licensed under the
repository's [MIT License](LICENSE).
