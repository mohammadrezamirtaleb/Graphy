# Plotforge

> **High-Performance Native Windows Scientific Graphing & Data Analysis Studio**  
> *A modern, lightning-fast, zero-friction open-source alternative to OriginPro and GraphPad Prism.*

[![Build & Test](https://img.shields.io/badge/.NET-10.0%20LTS-purple.svg)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/Platform-Windows%20(x64%20%7C%20ARM64)-0078D6.svg)](https://microsoft.com/windows)
[![License](https://img.shields.io/badge/License-Apache%202.0-blue.svg)](LICENSE)
[![Tests](https://img.shields.io/badge/Tests-811%20Passed-brightgreen.svg)]()
[![Code Quality](https://img.shields.io/badge/Warnings-0%20(TreatWarningsAsErrors)-success.svg)]()

---

## 🔬 Overview & Concept

**Plotforge** is a native Windows desktop application crafted specifically for scientists, laboratory researchers, and engineers who require the analytical depth of OriginPro and the intuitive workflow of GraphPad Prism, without proprietary lock-in, sluggish performance, or complex learning curves.

Built from the ground up on **C# 14 / .NET 10 LTS**, **WPF**, and **SkiaSharp**, Plotforge delivers unmatched responsiveness, rendering multi-million-point sensor streams interactively while guaranteeing scientific numerical integrity.

---

## ✨ Key Capabilities

### ⚡ 1. Extreme Scale & 60 FPS Interactive Rendering
- **5,000,000+ Points in Sub-50ms:** Powered by zero-allocation M4 extrema preservation (`LargeDataRenderer`) and contiguous native buffers (`NativeColumn<T>`).
- **Hardware-Accelerated Canvas:** SkiaSharp rendering pipeline with shared visual semantics across screen, PDF, SVG, and raster exports.
- **Memory-Efficient Diff Undo:** $O(\Delta)$ memory footprint (`DiffUndoCommand`), storing only modified row subranges instead of duplicating multi-gigabyte datasets.

### 🧬 2. Life Science & Pharmacology Mode
- **Structured Table Types:** Dedicated table layouts (`Xy`, `Grouped`, `Contingency`, `Survival`) tailored for experimental biology.
- **Replicate Groups:** Manage biological and technical replicates (`ReplicateGroup`) calculating row-wise Mean, SD, SEM, and exact 95% Confidence Intervals without flattening raw observations.
- **4PL Sigmoidal Dose-Response:** Nonlinear regression estimating $EC_{50}$, $IC_{50}$, Top, Bottom, and HillSlope with confidence intervals and residual plots.
- **Enzyme Kinetics & Binding:** Michaelis-Menten nonlinear fitting ($V_{max}, K_m$) and one-site specific radioligand binding ($B_{max}, K_d$).
- **Survival Analysis:** Kaplan-Meier survival curves, Mantel-Cox Log-Rank test, Mantel-Haenszel Hazard Ratio, and linked milestone "Number-at-Risk" tables.

### 🏭 3. Quality & Industrial Engineering Statistics
- **Statistical Process Control (SPC):** Standard $\bar{X}$ and $R$ control charts with ASTM/ISO factors and Nelson Rule 1 out-of-control detection.
- **Process Capability Analysis:** Computation of $C_p$, $C_{pk}$, and expected defective Parts Per Million ($PPM$).
- **Weibull Reliability:** 2-parameter Weibull cumulative failure probability and parameter estimation ($\beta, \eta$).
- **Design of Experiments (DOE):** $2^k$ full factorial analysis calculating main effects and interaction coefficients.

### 📊 4. Publication-Quality Figures & Office Integration
- **Direct Vector EMF+ to PowerPoint:** Copy graphs as vector graphics (`Ctrl+Shift+C`) and paste directly into Microsoft Word or PowerPoint. Right-click "Convert to Shape" to ungroup text, legends, and curves as editable native Office shapes!
- **High-Resolution Exports:** 300/600 DPI CMYK/RGB TIFF, publication PDF with selectable vector text, EPS, and SVG.
- **Report Layout Pages:** Align, snap, and distribute multiple graph panels and tables onto multi-panel journal layout canvases.

### 🔄 5. Interoperability & Data Exchange
- **OriginPro Migration:** Comprehensive importer for Origin projects (`.opj` / `.opju` folder mode) with automated LabTalk export scripts.
- **Diverse Scientific Formats:** Native support for JCAMP-DX FTIR/UV-Vis spectroscopy, MATLAB `.mat`, WAV acoustic sensor streams, JSON-Lines, and Excel with live file-watching synchronization.
- **Vectorized Formula Engine:** SIMD-accelerated column formula compiler (`Pf.Expr`) with Smart Text Formula pattern extraction.

### 🛡️ 6. Trust, Security & Regulatory Compliance
- **GxP & 21 CFR Part 11 Audit Trail:** SHA-256 hash-chained audit logging tracking every state change, calculation parameter, and operator timestamp.
- **Culture Invariance:** All computations and data serialization strictly enforce `CultureInfo.InvariantCulture`, eliminating decimal comma/point errors.
- **Sandboxed Local-First Assistant:** Natural language command interpreter translating prompts to previewable `Pf.Api` operations with **zero external network calls** and **no telemetry**.

---

## 🏛️ Architectural Layering

Plotforge enforces strict separation of concerns verified by automated architectural unit tests (`NetArchTest`):

```text
┌────────────────────────────────────────────────────────┐
│                   Pf.App (WPF GUI)                     │
└───────────┬────────────────────────────────┬───────────┘
            │                                │
┌───────────▼───────────┐        ┌───────────▼───────────┐
│     Pf.Api (Facade)   │        │   Pf.Cli / Pf.Com     │
└───────────┬───────────┘        └───────────┬───────────┘
            │                                │
┌───────────▼────────────────────────────────▼───────────┐
│      Pf.Plot / Pf.Analysis / Pf.Expr / Pf.IO / Pf.Data  │
│        (Strictly decoupled from WPF and Windows GUI)   │
└───────────────────────────┬────────────────────────────┘
                            │
┌───────────────────────────▼────────────────────────────┐
│         Pf.Core (Primitives, Undo/Redo, Audit)         │
└────────────────────────────────────────────────────────┘
```

---

## 🚀 Getting Started

### Prerequisites
- Windows 10 (version 19041+) or Windows 11 (x64 or ARM64)
- [.NET 10.0 LTS SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Clone & Build
```powershell
# Clone the repository
git clone https://github.com/plotforge/plotforge.git
cd plotforge

# Build the entire solution with zero warnings
dotnet build -c Release

# Execute the complete automated test suite (811 tests)
dotnet test -m:1
```

### Run the Application
```powershell
dotnet run --project src/Pf.App/Pf.App.csproj
```

---

## 📦 Packaging & Installation

- **MSIX Package:** Native modern installer supporting x64 and ARM64 architecture with automatic file association for `.pfp`, `.pfproj`, and `.pft`.
- **Windows Package Manager (winget):**
  ```powershell
  winget install Plotforge.Plotforge
  ```

---

## 📖 Documentation & Guides

- [Migration Guide: Coming from Origin, Prism, Excel, and LabPlot](docs/user/migration-guide.md)
- [Scientific Graphing Cookbook (40+ Real-World Recipes)](docs/user/recipes-cookbook.md)
- [File Format Specification (v1 & v2)](docs/dev/file-format.md)
- [Beta Testing & Usability Study Report](docs/beta-program.md)
- [Contributing Guidelines](CONTRIBUTING.md)
- [Code of Conduct](CODE_OF_CONDUCT.md)
- [Security Policy](SECURITY.md)

---

## 📄 License

Plotforge is licensed under the **[Apache License, Version 2.0](LICENSE)**.
