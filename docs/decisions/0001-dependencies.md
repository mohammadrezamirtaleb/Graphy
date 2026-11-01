# ADR 0001: Third-Party Dependencies and License Verification

## Context
Per Rule 8 and Phase 0 Task P0-01, all core third-party dependencies must be explicitly cataloged with exact pinned versions, licenses checked for permissiveness (MIT, Apache-2.0, BSD, MS-PL), and GPL/AGPL strictly forbidden in the main product.

## Verified Dependencies

| Package | Pinned Version | License | License Type | Notes |
|---|---|---|---|---|
| **.NET SDK** | 10.0.403 (Host 10.0.14) | MIT | Permissive | C# 14, .NET 10 LTS, WindowsDesktop.App runtime |
| **SkiaSharp** | 3.116.1 / 4.154.0 | MIT | Permissive | 2D vector & raster graphics across screen, PDF, SVG |
| **HarfBuzzSharp** | 8.3.0.1 / 14.2.1.400 | MIT | Permissive | Unicode text shaping & font metrics |
| **SkiaSharp.Views.WPF** | 3.116.1 / 4.154.0 | MIT | Permissive | Hardware-accelerated and software WPF canvas integration |
| **Dirkster.AvalonDock** | 5.0.1 | MS-PL / MIT | Permissive | Dockable floating panels and multi-monitor layouts |
| **Apache.Arrow** | 23.0.0 | Apache-2.0 | Permissive | Zero-copy columnar IPC, memory-mapped column storage |
| **Parquet.Net** | 6.1.0 | MIT | Permissive | High-efficiency columnar on-disk storage format |
| **PureHDF** | 2.2.0 | Apache-2.0 | Permissive | Pure C# HDF5 / NetCDF4 reader |
| **MathNet.Numerics** | 5.0.0 | MIT | Permissive | Numerical methods, special functions, linear algebra |
| **Vortice.Direct3D11** | 3.8.3 | MIT | Permissive | Windows DirectX 11/12 bindings for 3D surfaces |
| **NetArchTest.Rules** | 1.3.2 | MIT | Permissive | Architectural layering enforcement in CI |
| **xunit** | 2.9.3 | Apache-2.0 | Permissive | Unit & integration testing framework |
| **BenchmarkDotNet** | 0.14.0 | MIT | Permissive | Performance budgets and benchmark harness |

## License Compliance Audit
All evaluated dependencies use permissive licenses (MIT, Apache-2.0, MS-PL).
No GPL, LGPL, or AGPL libraries are referenced or linked.
A continuous build check (`THIRD_PARTY_NOTICES.md`) validates these constraints.

## Status
Accepted and verified on 2026-10-31 for .NET 10 LTS.
