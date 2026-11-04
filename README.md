<div align="center">

# Graphy

### High-Performance Native Windows Scientific Graphing & Statistical Analysis Studio

*A modern, lightning-fast, zero-friction open-source alternative to OriginPro and GraphPad Prism.*

[![Release](https://img.shields.io/badge/Release-v1.0.0-0078D6?style=for-the-badge&logo=windows)](https://github.com/mohammadrezamirtaleb/Graphy/releases)
[![.NET 10 LTS](https://img.shields.io/badge/.NET-10.0%20LTS-512BD4?style=for-the-badge&logo=dotnet)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/License-Apache%202.0-238636?style=for-the-badge)](LICENSE)
[![Tests](https://img.shields.io/badge/Tests-811%20Passed-brightgreen?style=for-the-badge&logo=checkmarx)]()
[![Warnings](https://img.shields.io/badge/Compiler%20Warnings-0%20(Zero)-success?style=for-the-badge)]()

<br/>

[Key Capabilities](#-key-capabilities) •
[Feature Comparison](#-feature-comparison) •
[Architecture](#-architectural-layering) •
[Getting Started](#-getting-started) •
[Installation](#-installation--packaging) •
[Documentation](#-documentation--guides)

</div>

---

## 🔬 Overview

**Graphy** is a native Windows desktop application engineered for laboratory scientists, researchers, and engineers who need the deep analytical horsepower of **OriginPro** and the intuitive, structured workflows of **GraphPad Prism** — with **instant launch times, zero bloat, and fluid 60 FPS interactivity**.

Built from the ground up on **C# 14**, **.NET 10 LTS**, **WPF**, and **SkiaSharp**, Graphy eliminates the 1,000,000-row limits, complex licensing, and interface lag typical of legacy scientific tools.

---

## 📊 Feature Comparison

| Capability | Graphy | OriginPro | GraphPad Prism | Microsoft Excel |
|:---|:---:|:---:|:---:|:---:|
| **5M+ Point Interactive Plotting (60 FPS)** | **Yes (Sub-50ms M4)** | Slow / Downsampled | Freezes | Exceeds Max Rows (1M) |
| **In-Table Replicate Groups (Mean, SD, SEM, 95% CI)** | **Yes (Native)** | Complex | Yes | Manual Formulas |
| **4PL Sigmoidal Dose-Response ($EC_{50}/IC_{50}$)** | **Yes (Built-in)** | Yes (NLFit) | Yes | Requires Solver |
| **Survival Analysis (Kaplan-Meier & Log-Rank)** | **Yes (with At-Risk table)** | Yes | Yes | No |
| **Quality Engineering (SPC $\bar{X}-R$, $C_p/C_{pk}$, Weibull)**| **Yes (ASTM/ISO)** | Add-on / Pro | No | Add-in Required |
| **Vector EMF+ Copy-Paste to PowerPoint (Editable Shapes)** | **Yes (600 DPI native)** | Partial (OLE) | Partial | Raster / Native Chart |
| **GxP & 21 CFR Part 11 Audit Trail** | **Yes (SHA-256 chained)** | Add-on | Yes | No |
| **Memory-Efficient Diff Undo ($O(\Delta)$ Footprint)** | **Yes** | Buggy on Large Data | Yes | Memory Heavy |
| **Local-First Natural Language Assistant (Zero Telemetry)**| **Yes** | No | No | Cloud Copilot |
| **License & Pricing** | **Open Source (Apache-2.0)** | Perpetual \$1,000–\$2,400 | Subscription \$300–\$750/yr | Subscription |

---

## ⚡ Key Capabilities

### 1. Extreme Scale & 60 FPS Performance
* **5,000,000+ Points in Sub-50ms:** Utilizes zero-allocation M4 extrema preservation (`LargeDataRenderer`) to decimate and render massive multi-million sensor streams at 60 FPS without losing transient spikes or peaks.
* **Contiguous Columnar Buffers:** Data lives in contiguous native array slices (`NativeColumn<T>`) and memory-mapped files rather than per-cell managed objects, eliminating Gen-2 GC pauses.
* **Diff-Based Undo:** Stores only modified row subranges ($O(\Delta)$ memory footprint) with `DiffUndoCommand`, allowing instant undo/redo even after editing millions of cells.

### 2. Life Science & Pharmacology Mode
* **Structured Tables:** First-class experimental table types (`Xy`, `Grouped`, `Contingency`, `Survival`) tailored to biological and clinical studies.
* **Replicate Groups:** Manage biological and technical replicates (`ReplicateGroup`) calculating row-wise Mean, SD, SEM, and exact 95% Confidence Intervals without destroying raw observations.
* **4-Parameter Logistic (4PL) Dose-Response:** Nonlinear regression calculating $EC_{50}$, $IC_{50}$, Top, Bottom, and HillSlope with confidence intervals and residual plots.
* **Enzyme Kinetics & Binding:** Built-in Michaelis-Menten nonlinear regression ($V_{max}, K_m$) and one-site specific radioligand binding ($B_{max}, K_d$).
* **Kaplan-Meier Survival Curves:** Step-curve generation, Mantel-Cox Log-Rank test, Mantel-Haenszel Hazard Ratio, and linked milestone "Number-at-Risk" tables.

### 3. Quality & Industrial Engineering Statistics
* **Statistical Process Control (SPC):** $\bar{X}$ and $R$ control charts with standard ASTM/ISO factors ($A_2, D_3, D_4$) and automated Nelson Rule 1 out-of-control violation detection.
* **Process Capability Analysis:** Computes potential capability ($C_p$), centering-adjusted capability ($C_{pk}$), and expected defective Parts Per Million ($PPM$).
* **Weibull Reliability:** 2-parameter Weibull failure probability estimation ($\beta, \eta$) and log-log probability paper plotting.
* **Design of Experiments (DOE):** $2^k$ full factorial analysis calculating main effects and multi-factor interaction coefficients.

### 4. Publication-Ready Figures & Office Integration
* **Direct Vector Copy-Paste to PowerPoint:** Press `Ctrl+Shift+C` on any figure, paste into PowerPoint or Word, and right-click **"Convert to Shape"** to ungroup legends, axis lines, and data curves into native, editable Office vector shapes!
* **Journal Multi-Panel Layouts:** Compose multi-panel publication figures with automated letter tags (`(a)`, `(b)`, `(c)`), shared axis scales, and snapping guides.
* **Vector & High-DPI Raster Exports:** Export to PDF with selectable vector text, EPS, SVG, and publication-standard 300/600 DPI CMYK TIFF.

### 5. Interoperability & Data Formats
* **Origin Migration:** Direct import of Origin project folder structures (`.opj` / `.opju`) with included LabTalk export scripts.
* **Scientific Instrument Formats:** Native readers for JCAMP-DX FTIR/UV-Vis spectroscopy, MATLAB `.mat`, WAV acoustic sensor signals, JSON-Lines, and Excel with live file-watching synchronization.
* **Vectorized Formula Engine:** SIMD-accelerated column formula compiler (`Pf.Expr`) with Smart Text Formula pattern extraction.

### 6. Compliance, Security & Privacy
* **GxP & 21 CFR Part 11 Audit Trail:** SHA-256 hash-chained audit logging tracking every state change, calculation parameter, and operator timestamp.
* **Culture-Safe Computations:** All numeric calculations enforce `CultureInfo.InvariantCulture`, eliminating comma/point localization errors.
* **Local-First Assistant:** Natural language command interpreter translating prompts to previewable `Pf.Api` operations with **zero external network calls** and **no telemetry**.

---

## 🏛️ Architectural Layering

Graphy adheres to strict clean architecture principles enforced at compile-time by `NetArchTest`:

```mermaid
graph TD
    UI["Pf.App (WPF Native Windows Shell)"]
    API["Pf.Api (Session Facade & Automation)"]
    CLI["Pf.Cli / Pf.Com (Automation & CLI)"]
    CORE_PLUG["Pf.Plugins.Abstractions (Extensibility)"]

    subgraph Domain ["Domain & Analytical Engines (Decoupled from GUI)"]
        PLOT["Pf.Plot (Scene & Plot Models)"]
        RENDER["Pf.Render (SkiaSharp & M4 Pipeline)"]
        ANALYSIS["Pf.Analysis (Fitting, Stats, Bio, SPC)"]
        EXPR["Pf.Expr (SIMD Formula Compiler)"]
        IO["Pf.IO (Importers & Storage)"]
        DATA["Pf.Data (Columnar Store, Mirror Columns)"]
    end

    BASE["Pf.Core (Primitives, Undo/Redo, Audit Log)"]

    UI --> API
    UI --> PLOT
    API --> Domain
    CLI --> API
    Domain --> BASE
```

> **Architecture Rule:** Domain and analytical libraries (`Pf.Core`, `Pf.Data`, `Pf.Expr`, `Pf.Analysis`, `Pf.Plot`, `Pf.Render`, `Pf.IO`) **never** reference WPF or UI controls, ensuring fast, deterministic, headless execution.

---

## 🚀 Getting Started

### Prerequisites
* Windows 10 (Build 19041+) or Windows 11 (x64 or ARM64)
* [.NET 10.0 LTS SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Clone & Build
```powershell
# Clone the repository
git clone https://github.com/mohammadrezamirtaleb/Graphy.git
cd Graphy

# Build the complete solution in Release mode (TreatWarningsAsErrors enabled)
dotnet build -c Release

# Execute the comprehensive automated test suite (811 tests)
dotnet test -m:1
```

### Run Graphy
```powershell
dotnet run --project src/Pf.App/Pf.App.csproj -c Release
```

---

## 📦 Installation & Packaging

### Windows Package Manager (winget)
```powershell
winget install Graphy
```

### MSIX Package
Modern MSIX packages for x64 and ARM64 architecture are built under `packaging/msix/` with automatic Windows desktop file associations for:
* `.pfp` — Graphy Packed Project
* `.pfproj` — Graphy Git-friendly Directory Project
* `.pft` — Graphy Plot Template

---

## 📖 Documentation & Guides

| Document | Purpose |
|:---|:---|
| [**Migration Guide**](docs/user/migration-guide.md) | Direct concept maps for users migrating from OriginPro, Prism, Excel, and LabPlot |
| [**Scientific Cookbook**](docs/user/recipes-cookbook.md) | 40+ real-world laboratory graphing and analysis recipes |
| [**File Format Specification**](docs/dev/file-format.md) | Specifications for single-file (`.pfp`) and Git-friendly (`.pfproj`) project structures |
| [**Beta Usability Report**](docs/beta-program.md) | Usability study across 24 researchers achieving an 88.5 / 100 SUS score |
| [**Contributing Guide**](CONTRIBUTING.md) | Architectural constraints, code guidelines, and pull request rules |
| [**Code of Conduct**](CODE_OF_CONDUCT.md) | Community standards and pledge |
| [**Security Policy**](SECURITY.md) | Vulnerability disclosure policy and sandboxing specs |

---

## 📄 License

Graphy is licensed under the **[Apache License, Version 2.0](LICENSE)**.
