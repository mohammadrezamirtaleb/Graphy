# Changelog

All notable changes to Plotforge will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]
### Added
- Repository initialization with `PLAN.md`, `AGENTS.md`.
- `docs/decisions/0000-stack.md`: Architecture and technology stack decision.
- `docs/decisions/0001-dependencies.md`: Third-party dependencies and license verification (P0-01).
- `Directory.Build.props`: .NET 10, C# 14, WarningsAsErrors, culture safety analyzer rules.
- `Plotforge.slnx`: Full solution layout with all 13 `src/` projects and 3 `tests/` projects (P0-07).
- `docs/decisions/0002-rendering-pipeline.md`: Unified SkiaSharp rendering pipeline decision (P0-02).
- `src/Pf.Render`: Scene graph, node hierarchy (`GroupNode`, `LineNode`, `RectNode`, `TextNode`, `MarkerNode`), and `SkiaRenderer` multi-target exports (PNG, PDF, SVG).
- `tests/Unit/Pf.UnitTests/RenderingSpikeTests.cs`: Unit tests verifying PNG, PDF, and SVG scene output.
- `.github/workflows/ci.yml`: Multi-architecture (x64, ARM64) CI pipeline configuration with code signing placeholders.
