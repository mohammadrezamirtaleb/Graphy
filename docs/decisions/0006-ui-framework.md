# ADR 0006: UI Framework Confirmation (WPF on .NET 10 LTS)

## Context
Task P0-06 requires evaluating the UI framework choices between WPF (.NET 10) and WinUI 3 (Windows App SDK) for an OriginPro-class scientific application characterized by dense multi-window docking, custom virtualized grids, hardware-accelerated plot canvases, and deep keyboard navigation.

## Evaluation & Findings

| Feature | WPF on .NET 10 LTS | WinUI 3 (Windows App SDK 2.x) |
|---|---|---|
| **Docking / Floating Panels** | **Production-Ready** (AvalonDock: floating windows, multi-monitor tearing, auto-hide, XML layout serialization) | Immature / limited open-source docking solutions; multi-window management is complex and brittle |
| **Custom Control Rendering** | **Excellent** (SkiaSharp `SKElement`, `DrawingVisual`, direct hardware acceleration) | Moderate; SwapChainPanel requires complex interop; thin third-party ecosystem |
| **High DPI Support** | Full Per-Monitor DPI v2 support in .NET 10 | Native |
| **Styling & Theming** | Fluent-style themes, dark/light system sync, high-contrast mode | Fluent native |
| **Decoupling from Core** | Clean separation; UI is a strict client of `Pf.Api` | Clean separation |
| **Stability & Ecosystem** | 20+ years of mature controls, analyzers, and tools | Fast-evolving; lack of visual designer support |

## Decision
Plotforge adopts **WPF on .NET 10 LTS** for the application shell (`Pf.App`).
The UI layer remains strictly a presentation facade over `Pf.Api` (MVVM architecture). All core calculations, graphics scene generation, data structures, and file formats live in platform-independent assemblies (`Pf.Core`, `Pf.Data`, `Pf.Plot`, `Pf.Render`, `Pf.IO`).

## Status
Accepted. Confirmed WPF for the desktop shell.
