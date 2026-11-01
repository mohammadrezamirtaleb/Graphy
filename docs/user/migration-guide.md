# Plotforge Migration Guide: Coming from Origin, Prism, Excel, and LabPlot

This guide provides a direct concept translation map and workflow guide for researchers migrating from commercial or legacy scientific packages to Plotforge.

---

## 1. Concept Translation Matrix

| OriginPro Term | GraphPad Prism Term | Excel Term | Plotforge Concept (`Pf.*`) |
|---|---|---|---|
| **Book / Sheet** | Data Table (XY, Grouped) | Workbook / Worksheet | **`Workbook` / `Worksheet`** |
| **Matrix Book** | N/A (or Heatmap table) | 2D Table | **`MatrixBook` / `MatrixSheet`** (`MatrixData<double>`) |
| **Graph Window / Layer** | Family / Graph Page | Chart Object | **`GraphModel` / `PlotLayer`** |
| **Set Column Values** | In-Table Formulas (Prism 11) | Cell Formulas (`=A1*2`) | **Vectorized Formulas** (`sin(col(A)) + 42`) |
| **NLFit (Nonlinear Fit)** | Nonlinear Regression | Solver Add-in | **`CurveFitting` & `BioCurveFitting`** (4PL, Levenberg-Marquardt) |
| **Graph Templates (`.otpu`)**| Graph Templates | Chart Templates (`.crtx`)| **`PlotTemplate` / `.pft` JSON format** |
| **LabTalk / Origin C** | Prism Scripts | VBA / Office Scripts | **C# 14 Scripts (`Pf.Scripting`) / COM / CLI** |
| **Project File (`.opju`)** | Project (`.pzfx` / `.prism`)| Workbook (`.xlsx`) | **`.pfp` (ZIP) / `.pfproj/` (Git-friendly folder)** |

---

## 2. Coming from OriginPro

### 2.1 Setting Column Values
In Origin, you press `Ctrl+Q` to open Set Column Values with LabTalk syntax like `col(B) = sin(col(A)) * exp(-col(A)/10)`.
In Plotforge:
- Right click any column header and select **Set Column Values** (or press `F4`).
- Use fast vector syntax: `sin(col(A)) * exp(-col(A) / 10.0)`.
- Formulas compile directly into SIMD-accelerated bytecode via `Pf.Expr.Compiler`.

### 2.2 Layers vs Single Axes
Origin separates multiple plots into "Layers" with independent axis coordinate systems.
In Plotforge, each `GraphModel` contains one or more `PlotLayer`s:
- Layer 1 can hold standard Left/Bottom axes for Raw Data.
- Layer 2 can share the Bottom axis but bind to a Right Y-axis for Residuals or Secondary Curves.
- Auto-sync bounds with `layer.LinkXAxis(parentLayer)`.

### 2.3 Scripting: LabTalk to C#
Origin scripts rely on LabTalk commands (`plotxy`, `fitpoly`). Plotforge uses standard C# 14 scripts:
```csharp
var sheet = Session.ActiveWorksheet;
var fit = CurveFitting.Linear(sheet["Time"].AsSpan(), sheet["Intensity"].AsSpan());
Console.WriteLine($"Slope: {fit.Slope:F4}, R2: {fit.RSquared:F4}");
```

---

## 3. Coming from GraphPad Prism

### 3.1 Replicates & Structured Tables
In Prism, you choose table formats like "XY with 3 replicates (Side-by-side)".
In Plotforge:
- Create a `StructuredTable` with kind `StructuredTableKind.Xy` or `Grouped`.
- Group replicate columns using `ReplicateGroup`:
```csharp
var rep = new ReplicateGroup("Treated_Group", new[] { colRep1, colRep2, colRep3 });
// Instant row-wise stats without copying or flattening:
double mean = rep.CalculateMean(rowIndex);
double sem = rep.CalculateSem(rowIndex);
```

### 3.2 4-Parameter Logistic Dose-Response (EC50)
In Prism: `Analyze -> Nonlinear Regression -> [Agonist] vs. response -- Variable slope (four parameters)`.
In Plotforge:
- Simply select columns and run `BioCurveFitting.FitDoseResponse4PL(logDose, response)`.
- Yields standard Bottom, Top, LogEC50, HillSlope, and exact 95% Confidence Intervals.

---

## 4. Coming from Microsoft Excel

- **No 1M-Row Ceiling:** Plotforge handles 5,000,000+ rows effortlessly with memory-mapped storage and M4 decimation.
- **Scientific Integrity:** No auto-conversion of gene symbols or scientific codes to dates (e.g. `SEPT1` remains a string).
- **Publication Graphics:** Direct vector export to PDF, SVG, and EMF+ clipboard paste into PowerPoint at native 600 DPI.
