# ADR 0000: Architecture and Technology Stack Selection

## Context
Plotforge is designed as a native Windows scientific graphing and data analysis application, built as a modern, high-performance alternative to OriginPro and GraphPad Prism. The software must deliver:
- Instant launch and native Windows look and feel (WPF, Fluent theme, Per-Monitor DPI v2).
- Zero-copy, high-performance columnar data store supporting 5M+ row datasets with no GC overhead.
- Unified scene graph rendering with 100% pixel-parity across screen display, PDF, SVG, and EMF+ clipboard export.
- Strict architecture layering, full undo/redo command streams, and reproducible audit logs.
- Extensible C# plugin and Roslyn scripting engine without requiring a bulky embedded Python runtime in core.

## Decision
1. **Language & Runtime:** C# 14 on .NET 10 LTS (x64 and ARM64).
2. **UI Framework:** WPF with Per-Monitor DPI v2, Fluent styling, and custom virtualized controls for grids and canvases.
3. **2D Graphics & Export:** SkiaSharp (+ HarfBuzzSharp for text shaping) driving screen, PDF (`SKDocument`), and SVG (`SKSvgCanvas`).
4. **Columnar Data:** Contiguous typed arrays (`Span<T>`, SIMD / `System.Numerics.Tensors`) and zero-copy Mirror Columns.
5. **Project Format:** `.pfp` ZIP archive containing structured JSON metadata and Apache Arrow IPC / Parquet data buffers, plus a folder mode `.pfp.d/` for Git friendliness.
6. **Command & Provenance Architecture:** Pure Command pattern (`ICommand`) where every state change generates an undo/redo entry, audit log hash, and scriptable action.
7. **License:** Apache-2.0 permissive open-source license.

## Consequences
- Clean separation between core libraries (`Pf.Core`, `Pf.Data`, `Pf.Expr`, `Pf.Analysis`, `Pf.Plot`, `Pf.Render`, `Pf.IO`, `Pf.Api`) and UI (`Pf.App`).
- Core libraries can run headless in CLI (`Pf.Cli`), COM automation (`Pf.Com`), and unit test runners across all platforms.
