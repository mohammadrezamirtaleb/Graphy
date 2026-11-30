# Graphy

Graphy is an open-source Windows desktop app for scientific graphing and statistical analysis. Import measurements into a worksheet, build a figure, and save the data and editable plot together in a Graphy project.

[![Build and tests](https://github.com/mohammadrezamirtaleb/Graphy/actions/workflows/ci.yml/badge.svg)](https://github.com/mohammadrezamirtaleb/Graphy/actions/workflows/ci.yml)
[![License](https://img.shields.io/badge/license-Apache%202.0-238636)](LICENSE)

## Getting started

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows, then clone and run the app.

```powershell
git clone https://github.com/mohammadrezamirtaleb/Graphy.git
cd Graphy
dotnet run --project src/Pf.App/Pf.App.csproj -c Release
```

You can also double-click **Run Graphy.bat** from the checkout. It builds the app on first use and opens the existing Release build on subsequent runs. After pulling source changes, use the command above to rebuild and run.

On the Start page, import a dataset, open a project, or try the spectroscopy, sensor kinetics, or dose response sample. Use **Ctrl+K** to search commands. To switch themes, choose **Preferences → Toggle Light/Dark Theme**.

## Build a portable Windows package

Run the packaging script from the checkout with the .NET 10 SDK installed.

```powershell
./packaging/Build-Portable.ps1 -Runtime win-x64 -Version 0.1.0
```

The script creates a ZIP and SHA-256 checksum under `artifacts/portable`. Extract the ZIP and run `Pf.App.exe`. The package includes the .NET runtime. Use `win-arm64` for Windows on ARM. Maintainers can also run **Build portable Windows packages** in GitHub Actions and download both archives from the run.

## Desktop workflows

| Task | Where to start |
| --- | --- |
| Import CSV, TXT, TSV, DAT, or XLSX | Choose **Import data** or press **Ctrl+I**. Excel import opens the workbook's worksheets and preserves numeric, text, and missing values. |
| Import a database table or view | Choose **Data → Connect to Database → Import ODBC table**. Select a Windows ODBC data source, a file DSN, or an Access database with the matching driver installed. Each import creates a snapshot of up to 100,000 rows. |
| Create a figure | Select worksheet columns, then use **Plot** or **Plot Setup**. Supported worksheet plots include line, scatter, line with symbols, column, bar, histogram, box, and violin. |
| Analyze data | Open **Analysis Studio** to preview and save results, or choose a specific operation in **Statistics**. Descriptive statistics, hypothesis tests, curve fitting, and signal processing are available. |
| Calculate or edit from the console | Open **Interactive Console**, enter a formula or use `set Y 1 7.5`. Type `help` for supported commands. See the [console guide](docs/user/interactive-console.md). |
| Export a figure | Use **Plot → Export Graph Figure** for PNG, SVG, or PDF. |
| Save and resume | Use **File → Save Project** to save a `.pfp` file. Reopen a supported figure from Project Explorer to continue editing it with the original worksheet columns. |

Project files use schema 6 and preserve editable [axis breaks](docs/user/axis-break-projects.md), [scatter color and size mappings](docs/user/mapped-scatter-projects.md), and [expression-based axis links](docs/user/axis-expressions.md). Graphy can open projects from schemas 1 through 5. Arbitrary delegate axis links and categorical scatter mappings remain unsupported for saving. See [worksheet plots and project saving](docs/user/worksheet-plots.md).

## Architecture

Graphy uses C# 14, .NET 10, WPF, and SkiaSharp. The desktop app uses `Pf.Api` for project operations. Core libraries handle column storage, expressions, analysis, rendering, and import. Architecture tests verify that those libraries remain independent of WPF.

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

## Build and test

```powershell
dotnet build Plotforge.slnx -c Release
./Test/Run-Tests.ps1 -CultureMatrix -Coverage
```

The suite covers the desktop UI, unit behavior, architecture, regional settings, and performance. See the [culture test guide](docs/dev/culture-tests.md) for the regional test matrix.

All automated tests live in [Test](Test/README.md). The runner builds Release with warnings as errors, runs each suite sequentially, collects TRX and coverage reports, and returns a failing exit code when any gate fails.

## Documentation

| Guide | What it covers |
| --- | --- |
| [Data import](docs/user/data-menu.md) | Text files, Excel workbooks, and ODBC setup |
| [Worksheet plots](docs/user/worksheet-plots.md) | Plot types, series, and editable project files |
| [Analysis reports](docs/user/analysis-reports.md) | Analysis previews, saved results, and reports |
| [Scientific cookbook](docs/user/recipes-cookbook.md) | Examples for common lab workflows |
| [Migration guide](docs/user/migration-guide.md) | Graphy workflows for users of OriginPro, Prism, Excel, and LabPlot |
| [Changelog](CHANGELOG.md) | Features and fixes by version |

## Contributing and license

See [CONTRIBUTING.md](CONTRIBUTING.md) for development guidelines, [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) for community standards, and [SECURITY.md](SECURITY.md) for reporting vulnerabilities.

Graphy is licensed under the [Apache License, Version 2.0](LICENSE).
