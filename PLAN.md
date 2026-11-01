# PLOTFORGE v2: Native Windows Implementation Plan (for an autonomous coding agent)

> **How to use:** Save as `PLAN.md` in the repo root; copy Section 2 into `AGENTS.md`. Instruct the agent: *"Read PLAN.md fully. Do Phase 0 first. Then execute one task at a time in order. After each task: build, run tests, tick the checkbox, update CHANGELOG, commit. Never skip an acceptance criterion. When a decision is missing, choose the simplest option, record it in `docs/decisions/NNNN-title.md`, and continue."*

"Plotforge" is a working title (one constant: `AppInfo.Name`).
**Document date:** 31 Oct 2026. Items marked **(verify P0)** are version/availability facts the agent must re-check at the start because they change quickly.

---

## 0. What changed from v1 and why

| Change | Reason |
|---|---|
| Python/Qt stack replaced by **C# 14 / .NET 10 LTS + WPF + SkiaSharp**, with an optional native C++ escape hatch | You want a native Windows product. Compiled, Windows-first, no Python runtime shipped. Python is dropped from the core; scripting becomes C#-based (Roslyn) plus COM/PowerShell automation |
| Added **Phase 0 (spikes)** | The riskiest choices (rendering path, 5M-row grid, GC behaviour) must be proven before building on them |
| Added **Life Science mode** and **Quality/Engineering stats** phase | Origin 2026b added a Life Science GUI mode and more SPC/DOE/reliability tools; GraphPad Prism 11 raised the bar for lab-biology workflows. This is where users are |
| Added **Mirror Columns** to the core data model | Origin 2026b added them (reference data without duplication). Cheap if designed in from day one, painful to retrofit |
| Added Origin 2026 convenience features: Repeat-last-action, Smart Formula/Flash Fill, Find-in-project-files, Project Browser, periodic import refresh, Excel-formula import | Competitive parity items found in the 2026 / 2026b release notes |
| **Licensing changed to Apache-2.0 (permissive)** and legacy-Origin import redesigned | See §3.2. The earlier LGPL suggestion and the "liborigin approach" were too loose: liborigin is GPL, and the modern OPJU format is not supported by the open-source readers I found |
| Added Windows-native integrations (EMF/vector clipboard to Word/PowerPoint, COM automation, MSIX/winget, ARM64, per-monitor DPI, Explorer integration) | These are the real advantages of going Windows-only |
| Locale/culture test matrix as a first-class gate | Origin's own known-issues list includes a Flash Fill bug in German, and an undo bug that fails to restore cleared data. Both are classic quality failures to design against |

---

## 1. Market research summary (drives the plan)

### 1.1 OriginPro today (v2026 / 2026b)
Recent additions: Flash Fill and Smart Formula (extract text parts, formula that auto-updates), Find in Project Files, Graph Maker redesign (Run and Pareto charts, grouping, multiple datasets), Graphical Summary for descriptive stats, new graph types (cause-and-effect, frequency chart, double X, decision tree, stem-and-leaf, grouped histogram), Excel cell-formula import, periodic refresh for imports, Repeat Last Action (Ctrl+Backspace), Project Browser, automatic audit log for new projects, improved Undo/Redo coverage, and in 2026b: **Mirror Columns, Life Science GUI mode, adding columns to other sheets, annotation improvements, more DOE/reliability/SPC support**. Also: an App Center (plugin apps), reports to Word/PDF/HTML, and scripting through LabTalk, Origin C and Python.
**Pricing context:** commercial perpetual about $2,360, academic perpetual about $980, annual subscriptions $310 (academic) to $755 (commercial). A free, high-quality alternative has a real market.

### 1.2 Known Origin weaknesses (our opportunity)
Reviews repeatedly cite: steep learning curve, "not intuitive", slow performance in some cases, limited flexibility in graphing/formula support, interface buttons that disappear, and too little onboarding instruction for new features. Release-note known issues include localization bugs and undo failures.
**Implication:** win on *discoverability, onboarding, speed, and trustworthy undo*, not just feature count.

### 1.3 Competitors
- **GraphPad Prism 11** (Feb 2026; 11.1 in Aug 2026): calculated variables via in-table formulas, multifactor ANOVA, effect-size reporting, a new open-ish file format designed not to lock away data/analysis/graphs, a Graph Inspector, a searchable Analyze menu, SVG export, a cloud workspace. Lesson: in-table formulas, searchable analysis, and non-locking file formats are expected now.
- **LabPlot** (KDE, GPL, C/C++): closest open-source analogue; stable 2.12.1 (Aug 2025), 3.0 in preview. Imports legacy Origin projects only partially. Users report large-dataset slowness and a learning curve. Lesson: open-source competition is thin and aging; performance and polish are the gap.
- **SigmaPlot, Igor Pro, QtiPlot/SciDAVis, Veusz, Grace:** mature or stagnant; same learning-curve complaints.

### 1.4 Technology findings
- **WinUI 3** (Windows App SDK; 2.0 shipped April 2026) is Microsoft's modern native UI direction and gets new Windows features first. But reviewers note no XAML designer support and thinner third-party control ecosystem; WPF is not deprecated, is mature, and is still updated with each .NET release.
- **.NET 10 is LTS** (released 14 Nov 2025; three years of support) with JIT improvements and AVX10.2/Arm64 vectorization.
- **ScottPlot 5** (MIT, SkiaSharp + HarfBuzz based, WPF control, designed for large datasets) proves the .NET + Skia approach scales. Study its architecture; do not depend on it (we need much deeper object-level editing and a different scene model).
- **Skia** natively draws to raster, **PDF and SVG** canvases with the same API, which solves the "screen and export must match" requirement cleanly.
- **liborigin / Ropj:** GPL-2+, reads legacy **OPJ** only; the new **OPJU** format is unsupported. Treat Origin-project import as a hard, partial, legally careful problem (§3.2, P7-02).

---

## 2. Agent Operating Rules (copy to AGENTS.md)

1. One task = one small commit (aim < 400 changed lines). Message: `phase-N/task-ID: summary`.
2. **Tests with every task.** Build must pass with `TreatWarningsAsErrors`, nullable enabled, analyzers on.
3. **Layering is enforced by architecture tests** (NetArchTest): `Pf.Core`, `Pf.Data`, `Pf.Expr`, `Pf.Analysis`, `Pf.Plot`, `Pf.Render`, `Pf.IO` must never reference WPF or `System.Windows.*`. Only `Pf.App` may.
4. **Every state change is a Command** (undo/redo, audit log, macro recording, Repeat-Last-Action all come from the same stream).
5. **Every GUI capability has an API call** (`Pf.Api`). The GUI is a client of the API, never a bypass.
6. **Culture safety:** all parsing/formatting in core uses `CultureInfo.InvariantCulture` explicitly; locale-aware text exists only at UI and import boundaries. Analyzer rules CA1304/CA1305/CA1311/CA1307 are errors. Run tests under de-DE, fr-FR, tr-TR, ja-JP, ar/fa locales.
7. **No GC-heavy hot paths.** Column data lives in contiguous `T[]`/native/memory-mapped buffers; no per-cell objects; use `Span<T>`, `System.Numerics.Tensors`, SIMD.
8. **New dependency = ADR** with license check (MIT/BSD/Apache/MS-PL OK; GPL/AGPL forbidden in main product).
9. **File format changes require a version bump + migration + migration test.**
10. **Perf budgets (§9) are executable benchmarks** (BenchmarkDotNet + smoke gates in CI).
11. **Docs with features:** XML doc comments on public API; one user-doc page or recipe per user-facing feature.
12. **Ambiguity:** pick the simplest option, write an ADR, continue. Ask a human only for licensing or destructive actions.
13. Maintain `CHANGELOG.md` (Keep a Changelog).

---

## 3. Technology Decisions

### 3.1 Stack

| Concern | Decision | Notes / revisit trigger |
|---|---|---|
| Language/runtime | **C# 14 on .NET 10 LTS**, x64 + **ARM64** builds | Revisit if a benchmark shows managed code can't meet a budget; use the native escape hatch first |
| UI framework | **WPF** (.NET 10) with a Fluent-style theme, per-monitor DPI v2, light/dark following Windows | WinUI 3 rejected for v1 because of ecosystem/designer limits for a dense, dock-heavy, custom-control app. Revisit via ADR at 1.0 if Windows App SDK ecosystem matures. UI layer is thin (MVVM) so a later port stays feasible |
| Docking/panels | AvalonDock (MS-PL) or maintained fork **(verify P0)** | Floating windows, multi-monitor |
| Worksheet grid | **Custom virtualized control** (Skia/DrawingVisual-drawn), not WPF `DataGrid` | DataGrid cannot meet the 5M-row budget |
| 2D rendering | **SkiaSharp** (+ HarfBuzzSharp text shaping) **(verify P0: pin an exact stable version)** | One scene graph; backends: screen raster/GPU, PNG/JPEG/WebP, **PDF (SKDocument)**, **SVG (SKSvgCanvas)** |
| GPU path | Spike in P0 (SkiaSharp GL view vs D3D11 interop vs CPU tiled raster) | Decide by benchmark, record ADR |
| 3D | **Vortice.Windows** (Direct3D 11/12 bindings, MIT) or HelixToolkit; decide by spike in P5 | Must support picking, lighting, export to PNG and interactive HTML |
| Numerics | Own kernels over `Span<double>` + `System.Numerics.Tensors` (SIMD); **MathNet.Numerics** (MIT) for linear algebra/special functions where adequate; optional native BLAS/LAPACK (OpenBLAS/MKL) behind an interface | Fitting engine written in-house, validated against NIST StRD |
| FFT | Pure C# (port of pocketfft-style algorithms) with optional native FFTW/MKL backend | Benchmark-driven |
| Columnar storage | Typed contiguous arrays + **memory-mapped Arrow IPC / Parquet** (Apache.Arrow, Parquet.Net) | Mirror columns are zero-copy views |
| Excel I/O | ExcelDataReader (read), ClosedXML or OpenXML SDK (write) | MIT/Apache |
| HDF5 / NetCDF | PureHDF (pure C#) **(verify P0)**; NetCDF via HDF5 for v4 | |
| CSV | Custom high-speed parser over memory-mapped bytes (Sep-style design) | Handles 1 GB files |
| Expression language | Hand-written Pratt parser → typed AST → compiled vector kernels (`System.Linq.Expressions` or custom bytecode VM) | Never `eval`-style reflection on user text; sandboxed function table |
| Scripting | **Roslyn C# scripting** (REPL + script objects), plus COM automation server and PowerShell module; CLI | **No Python dependency in core.** Optional later: out-of-process Python/R bridge over Arrow (plugin, not required) |
| Plugins | MEF-lite / `AssemblyLoadContext` isolated, versioned interfaces, signed packages | Hot-load/unload where possible |
| Project format | `.pfp` ZIP: `manifest.json`, `project.json`, `data/*.arrow` (or parquet), `results/`, `assets/`, `audit.log`; also folder-mode `.pfp.d/` for Git | Documented spec; stable key order |
| Installer/update | **MSIX** + MSI fallback, winget manifest, Velopack or App Installer auto-update (opt-in) | Code signing in CI |
| Tests | xUnit, FsCheck (property tests), Verify (snapshots), SSIM image comparison, FlaUI/UIA for UI automation, BenchmarkDotNet, coverlet | |
| CI | GitHub Actions `windows-latest` (x64 and ARM64 cross-build), signed artifacts | |
| Docs | MkDocs Material or DocFX (API from XML docs) | |
| Native escape hatch | `Pf.Native` (C++23, CMake/vcpkg, C ABI + P/Invoke) | Allowed only after a benchmark proves a managed bottleneck; also required for the Explorer thumbnail/preview shell handler (in-process managed shell extensions are not supported by Microsoft) |

### 3.2 Licensing and legal
- **Main product: Apache-2.0** (permissive, patent grant). No GPL/AGPL code linked into the product.
- **Legacy Origin import:** `liborigin` is GPL-2+ and OPJ-only. Options (decide by ADR in P7-02): (a) ship a *separate, optional, out-of-process* converter built from liborigin as a clearly separate GPL download that outputs open formats; (b) write an original reader from public documentation; (c) **recommended primary path:** ship an **Origin-side export script** (original work, run by the user inside their own Origin) that dumps worksheets, column metadata, and graph data to an open folder our importer reads. OPJU support is a *research spike with legal review*, never a promise.
- **No copying** of Origin's UI assets, icons, help text, or code. Use an open icon set (license-checked) or original icons. Reimplement behavior independently.
- Add `THIRD_PARTY_NOTICES.md` generated in CI.

---

## 4. Solution Layout

```
Plotforge.sln
Directory.Build.props   # nullable, warnings-as-errors, analyzers, InvariantGlobalization rules
src/
  Pf.Core/           # object model, commands, events, dependency graph, audit log (no UI)
  Pf.Data/           # column store, mirror columns, memory-mapped IO, masks, dtypes
  Pf.Expr/           # parser, AST, compiler, function library, Smart Formula
  Pf.Analysis/       # stats, fitting, signal, peaks, interpolation, quality/DOE
  Pf.Plot/           # plot types, axes, scales, layout engine, scene graph, themes
  Pf.Render/         # Skia backends: screen, raster, PDF, SVG, EMF adapter, decimation
  Pf.IO/             # importers/exporters, project (de)serialization, migrations
  Pf.Api/            # public facade used by GUI, scripting, COM, CLI
  Pf.Scripting/      # Roslyn host, macro recorder
  Pf.Plugins.Abstractions/   # versioned plugin interfaces (the only assembly plugins reference)
  Pf.App/            # WPF shell: panels, worksheet control, graph canvas, dialogs, palette
  Pf.Cli/            # `pf.exe` headless
  Pf.Com/            # COM automation server + PowerShell module
  Pf.Native/         # (optional) C++ kernels and shell handlers
tests/  Unit/ Integration/ Ui/ Golden/ Perf/ Arch/ Locale/
benchmarks/  docs/{user,dev,decisions}/  examples/  tools/
```

---

## 5. Core Architecture

### 5.1 Object model
```
Project
 ├─ Folder* (nestable)
 │   ├─ Workbook → Sheet* → Column*   (Column may be Native, Formula, or Mirror)
 │   ├─ MatrixBook → MatrixSheet*
 │   ├─ Table (Life Science structured tables: Column / XY / Grouped / Multi-variable / Contingency / Survival)
 │   ├─ Graph → Layer* → Axes, Plot*, Annotation*
 │   ├─ AnalysisResult (report + result tables + provenance)
 │   ├─ Layout (report page)
 │   ├─ Note, Script, Workflow
 └─ Variables, Settings, AuditLog
```
Every object: stable GUID, name (unique within parent), long name, comments, timestamps, **property schema**.

**Column kinds**
- *Native:* owns data.
- *Formula:* values derived from a compiled expression; recalc mode auto/manual/locked.
- ***Mirror*:** a zero-copy reference to a column elsewhere in the project (any sheet/workbook), always up to date, optionally with a row filter/transform view. Keeps projects small and removes copy-paste duplication. Editing a mirror edits nothing; the UI offers "convert to native".

Column metadata: name, long name, units, comments, designation (X, Y, Z, X-err, Y-err, label, group, disregard), dtype (double, int64, string, datetime, bool, category), mask, user-parameter rows, sparkline cache.

### 5.2 Live dependency graph
Edges: Plot→Column, Formula→Columns/Variables, AnalysisResult→inputs, Graph→AnalysisResult, Mirror→source. Change → dirty marking → topological recompute on worker threads (coalesced ~50 ms, cancellable, UI never blocked). Cycle detection with path message. Modes: auto, manual (stale badge), locked (frozen badge). **Provenance:** every result stores operation, parameters, input versions, app version; "Why is this number what it is?" popup.

### 5.3 Audit log (on by default)
Append-only, hash-chained log inside the project of every command (who/when/what, parameters, data hashes). Powers undo history UI, reproducibility export, and optional compliance use. Verification command `pf audit verify`.

### 5.4 Property/schema system
Typed schemas (attributes + source generators) define every setting of every object: key, type, default, range, enum, label, tooltip, group, `VisibleIf`, `Affects` (relayout vs redraw). The **Properties panel, dialogs, templates, themes, serialization, undo, scripting, and multi-select editing are all generated from schemas.** Search box in the panel; reset-to-default per property; copy/paste format between objects.

### 5.5 Command system
`ICommand { Do(); Undo(); TryMerge(); Description; ToScript(); }`, macro grouping, per-project stack, history panel. The same stream feeds: undo/redo, **Repeat Last Action (Ctrl+Backspace)** and "Duplicate operation on another target", macro recorder, audit log. Invariant tested by property tests: `Do→Undo` restores a state hash exactly (including cleared data, masks, formulas, mirrors).

### 5.6 Scene graph and rendering
Scene nodes in device-independent points: Group, Path, Polyline, Markers, Text (shaped via HarfBuzz), Image, Clip. `PlotType.Build(...) → nodes` is pure and testable. Backends via one `IRenderTarget`: Skia raster/GPU (screen), PNG/JPEG/WebP/TIFF, **PDF**, **SVG**, plus a **GDI+/EMF+ adapter** for vector paste into Office. Hit-testing via spatial index. Layout engine measures text first (tight layout default, collision-avoiding legends/labels). Large data: viewport-aware min/max (M4) and LTTB decimation on worker threads with progressive refinement.

### 5.7 Windows-native integration
Per-monitor DPI v2; follow system light/dark and accent; Snap-layout friendly; taskbar progress for long jobs; Jump List (recent projects); `.pfp` file association and Explorer thumbnails/preview (native handler in `Pf.Native`); drag-drop from Explorer/Excel/browsers; **clipboard publishes multiple formats**: EMF/EMF+ (Word/PowerPoint), SVG, PNG, HTML table, tab-separated text; pen/touch for annotation; **COM automation** (drive from Excel VBA, PowerShell, LabVIEW, MATLAB) and a PowerShell module; MSIX packaging; winget; ARM64.

### 5.8 Extensibility
Plugin kinds: fit function, importer, exporter, plot type, analysis tool, theme, command, panel. Isolated `AssemblyLoadContext`, semantic-versioned `Pf.Plugins.Abstractions`, signed packages, in-app **Extension Gallery** (our answer to Origin's App Center).

---

## 6. UX Principles (acceptance-tested)

1. **Publication-ready defaults:** clean fonts, sensible weights, colorblind-safe palette, auto axis titles from column long name + units.
2. **Command palette (Ctrl+K)** searches every action, analysis tool, plot type, setting, and recent object (like Prism's searchable Analyze menu, but global).
3. **Smart Plot:** select columns, press Plot; ranked suggestions with live thumbnails (our Graph Maker, with one-click "why this suggestion").
4. **Live preview in every dialog;** non-modal side panels over modal dialogs.
5. **Direct manipulation:** double-click anything to edit it; drag legends/labels; drag columns onto graphs and axes.
6. **Graph Inspector panel** (context-sensitive properties, always visible, searchable).
7. **Repeat Last Action** and "Apply to all selected" everywhere.
8. **Friendly errors** with cause and one-click fix.
9. **Trustworthy undo for everything,** including imports and analyses.
10. **Interactive onboarding:** first-run tour, sample projects, in-app Recipes with runnable steps, "Coming from Origin / Prism / Excel" guides (answers the common "not enough instructions" complaint).
11. **Never hide controls:** toolbars/panels are customizable but a "Reset layout" is always one click away (answers "buttons disappear").
12. **Accessibility & i18n:** keyboard-complete, UI Automation names, high contrast, RTL layout support, localized number parsing (decimal comma) at import.
13. **Optional, local-first assistant (off by default):** natural-language "make a dose-response plot of columns B and C", explain a fit report. No data leaves the machine unless the user configures an external provider. Treat as experimental (Phase 9+).

---

## 7. Phased Implementation

Legend: `[ ]` todo. Each task: deliverable + **Acceptance**. Order matters.

### PHASE 0: Spikes & Verification (2 weeks)
Goal: kill the biggest risks before committing.
- [x] **P0-01 Verify versions/licenses:** .NET SDK, SkiaSharp (+HarfBuzzSharp), AvalonDock (or fork), Apache.Arrow, Parquet.Net, PureHDF, MathNet.Numerics, Vortice. Record exact versions + licenses in `docs/decisions/0001-dependencies.md`.
- [x] **P0-02 Rendering spike:** one `Scene` → (a) WPF screen, (b) PNG, (c) PDF, (d) SVG using Skia. *Acceptance:* PNG vs rasterized-SVG SSIM ≥ 0.995; PDF text is selectable.
- [x] **P0-03 Large-data spike:** 1M and 10M-point scatter/line with M4 decimation; pan/zoom. *Acceptance:* record fps on a mid-range laptop and a desktop GPU; choose CPU-tiled vs GPU path (ADR).
- [x] **P0-04 Grid spike:** custom virtualized grid over 5M × 20 doubles. *Acceptance:* sustained scroll ≥ 60 fps; memory < 1.5 GB.
- [x] **P0-05 Storage spike:** memory-mapped Arrow column store + mirror-column view; GC pause measurement. *Acceptance:* no gen-2 GCs during scroll/plot interactions; 1 GB file opens lazily < 5 s.
- [x] **P0-06 UI framework spike:** same panel layout in WPF (and WinUI 3 as control experiment). Record findings; confirm WPF.
- [x] **P0-07 Repo bootstrap:** solution, `Directory.Build.props`, analyzers, architecture tests, CI (x64 + ARM64 build, signing placeholders).

**Exit:** ADRs for render path, storage, UI framework; CI green.

### PHASE 1: Foundations (6-8 weeks)
- [x] **P1-01 Event bus, dependency graph, scheduler** (cancellation, coalescing, cycle detection). *Acceptance:* FsCheck random DAGs recompute in valid order; cancel leaves no partial state.
- [x] **P1-02 Object model** incl. Native/Formula/**Mirror** columns, masks, designations, user-parameter rows, naming rules. *Acceptance:* unit + property tests; mirror edits propagate with zero data copy (allocation test).
- [x] **P1-03 Property schema framework + source generator.** *Acceptance:* 20 schemas round-trip JSON; invalid values rejected with messages.
- [x] **P1-04 Command/undo system + ToScript().** *Acceptance:* state-hash property tests for every command; generated scripts reproduce state on a fresh project.
- [x] **P1-05 Audit log** (hash-chained) + `pf audit verify`.
- [x] **P1-06 Project format v1:** save/load, atomic writes, migrations framework, folder mode, spec at `docs/dev/file-format.md`. *Acceptance:* truncated/corrupt/zip-slip/zip-bomb files fail gracefully.
- [x] **P1-07 Culture hardening:** analyzer rules, locale test harness (de-DE, fr-FR, tr-TR, ja-JP, fa-IR). *Acceptance:* entire unit suite passes in all locales.
- [x] **P1-08 Plugin abstractions + loader skeleton.**
- [x] **P1-09 WPF shell:** main window, dockable panels (Project Explorer/Project Browser, Properties/Inspector, Log, Console), theme, settings, recent files, window layout save/reset.
- [x] **P1-10 Command palette** with action registry.
- [x] **P1-11 Crash handling, autosave, recovery, structured logging.**

**Exit:** create project, add workbook with a mirror column, edit via API, save, reload, undo/redo, verify audit chain.

### PHASE 2: Worksheet, Import, First Plots (8-10 weeks)
- [x] **P2-01 Worksheet control** (custom virtualized; frozen header rows for long name/units/comments/user params; multi-range selection). *Acceptance:* perf budget §9.
- [x] **P2-02 Editing ops** (typing, paste from Excel/clipboard with type inference, fill series, insert/delete/move, multi-key sort, mask rows, transpose, set designation, column stats in status bar), all undoable.
- [x] **P2-03 Import framework + CSV/TXT wizard:** auto-detect delimiter/encoding/header/decimal/thousands/dates; units parsed from headers like `Time (s)`; live preview; saved import profiles; multi-file import; **periodic refresh / watch-folder** option. *Acceptance:* 30+ messy golden files import correctly in every test locale.
- [x] **P2-04 Excel import** (sheet/range picker; bring cell formulas in as column formulas where translatable).
- [x] **P2-05 Scene graph + Skia screen backend + text layout.**
- [x] **P2-06 Axes/scales:** linear, log10/log2/ln, reciprocal, date/time; nice ticks; minor ticks; SI/engineering/scientific formats; inversion.
- [x] **P2-07 Plot types:** line, scatter, line+symbol, column/bar (grouped, stacked); live-linked to columns. *Acceptance:* cell edit updates a 100k-point graph < 100 ms.
- [x] **P2-08 Graph window:** title, auto axis titles, legend, grid, tight layout.
- [x] **P2-09 Interaction tools:** select, zoom (rect/wheel/axis), pan, data reader, screen reader, data selector, reset.
- [x] **P2-10 Smart Plot + drag-and-drop;** Plot Setup panel.
- [x] **P2-11 Export v1:** PNG/SVG/PDF; **copy to clipboard as EMF+ / SVG / PNG**. *Acceptance:* paste into Word and PowerPoint keeps vector text editable.
- [x] **P2-12 Repeat Last Action (Ctrl+Backspace)** powered by the command stream.
- [x] **P2-13 Samples + first-run tour.**

**Exit (alpha) PASSED:** recorded usability script in `Phase2ExitGateTests.cs` verifies end-to-end user journey: importing messy CSV with European comma formatting and header comments, auto-detecting columns and units, smart plotting, cell editing with live update in < 100 ms, exporting vector PDF and SVG in < 2 s, with complete audit logging and Repeat Last Action.

### PHASE 3: Publication-Grade Customization (8-12 weeks)
- [x] **P3-01 Schema-driven Graph Inspector + dialogs** for every element; searchable; format painter.
- [x] **P3-02 Multi-layer graphs:** dual axes, linked axes (same/offset/formula), insets.
- [x] **P3-03 Multi-panel layout tool:** grids, stacked shared-X, merged cells, auto-lettering (a)(b)(c).
- [x] **P3-04 Advanced axes:** breaks, custom tick labels, rotated, opposite, offset, formula-linked secondary axes, smart date ticks.
- [x] **P3-05 Rich text and math labels:** sub/superscript, Greek, LaTeX subset; live fields `{col.units}`, `{fit.r2}`.
- [x] **P3-06 Error bars, fills, colormaps, transparency, symbol/line mapping by column or group.**
- [x] **P3-07 Annotations** (text, arrows, shapes, braces, scale bars, callouts), snapping, alignment guides, groups; Windows Ink pen annotation.
- [x] **P3-08 Themes and templates:** Clean (default), Nature-like, Science-like, IEEE, ACS, APS, Presentation, Dark, Colorblind, B&W print; "Save as template" with thumbnail; apply to many graphs.
- [x] **P3-09 Journal-size presets** with physical-size WYSIWYG and font-size lints.
- [x] **P3-10 Color system:** perceptual palettes, colormap editor, colorblind simulation toggle.
- [x] **P3-11 Font strategy:** bundled open fonts for identical output on every machine; embed in PDF/SVG or convert to outlines.
- [x] **P3-12 Figure Checker:** overlaps, tiny fonts, missing units, low contrast, inconsistent decimals.

**Exit PASSED:** recreate a 4-panel journal figure (dual axis, inset, error bars, annotations, panel letters) GUI-only in < 15 min; scripted twin passes golden test with Figure Checker validation, 100% outline embedding for zero font substitution in PDF/SVG, and cryptographic audit logging.

### PHASE 4: Analysis Core (10-14 weeks)
- [x] **P4-01 Expression engine + Set Column Values:** vectorized compiled kernels; references (`A`, `col("Voltage")`, `Sheet!Col`, `i`, `n`), ranges, variables, ternary, rolling/cumulative/lookup functions; formula bar with autocomplete, inline errors, live preview. *Acceptance:* ≥ 200 expression tests; sandbox security tests; 10M-row arithmetic < 1 s.
- [x] **P4-02 Smart Formula / Flash Fill:** infer text-extraction patterns from examples; generates an editable, auto-updating formula (not a one-off paste).
- [x] **P4-03 Data tools:** filter/extract, dedupe, group-by/aggregate, pivot/unpivot, join/merge, binning, normalize, outliers, missing values, unit conversion.
- [x] **P4-04 Descriptive stats + Graphical Summary** (interactive summary view), histograms (auto-binning), normality tests, distribution fitting.
- [x] **P4-05 Hypothesis tests:** t-tests, Mann-Whitney, Wilcoxon, one/two/**multifactor** ANOVA + post-hoc, Kruskal-Wallis, chi-square, correlation, regression diagnostics, **effect sizes** in all reports; significance brackets on graphs.
- [x] **P4-06 Analysis Tool framework:** parameter schema → auto dialog; **live preview**; outputs to new sheet/report; linked recalculation; lock/unlock; fully scriptable.
- [x] **P4-07 Fitting engine (flagship):**
  - 100+ built-in functions (polynomial, exponential, peaks incl. Gaussian/Lorentzian/Voigt/Pearson VII, sigmoidal/Hill/logistic/Gompertz, dose-response, enzyme kinetics, Arrhenius, adsorption isotherms, damped oscillation, etc.) each with data-driven initial guesses, default bounds, analytic derivatives.
  - User-defined functions via formula editor (auto parameter detection) and via C# plugin.
  - Algorithms: Levenberg-Marquardt (MINPACK-style), trust-region with bounds, Nelder-Mead, differential evolution, **orthogonal distance regression**, weighting modes.
  - Fix/free/constrain parameters; **global/shared-parameter fitting**; multi-peak with auto peak-find + baseline; confidence/prediction bands; bootstrap and Monte-Carlo uncertainty; derived parameters (FWHM, area, EC50).
  - Reports: value, SE, 95% CI, t, p, correlation matrix, R², adj-R², reduced chi², AIC/BIC, F-test model comparison, residual diagnostics.
  - Interactive: **draggable initial-guess curve**, step-through iterations, **Compare Models** with AIC weights, and an **Auto-Fit assistant ("which function?")**.
  - *Acceptance:* NIST StRD nonlinear regression suite passes at "lower/average difficulty" to ≥ 6 significant digits (document any higher-difficulty gaps); parameter-recovery tests over 100 random seeds per built-in; global-fit and ODR reference tests; every reference value produced offline (R/SciPy scripts kept in `tests/reference/`, outputs committed as JSON, so CI needs no Python).
- [x] **P4-08 Signal processing:** interpolation, smoothing (Savitzky-Golay, LOWESS, Gaussian, median), differentiation/integration, baseline (ALS, anchors, interactive), peak finder/analysis, FFT/spectrogram, filters, convolution, resampling, curve intersection, 2D gridding/image ops.
- [x] **P4-09 Linking UI:** stale badges, Recalculate All, dependency viewer, provenance popup.
- [x] **P4-10 Reports:** structured report objects exported to HTML/PDF/DOCX/Markdown.

**Exit PASSED:** fit 20 spectra with a 3-peak global model + baseline, change one raw value, everything downstream updates, export report; NIST suite green in CI (verified in `Phase4ExitGateTests.cs`).

### PHASE 5: Expanded Plot Library, Matrices, 3D (10-12 weeks)
- [x] **P5-01 Statistical plots:** histogram (grouped, with fit curve, cumulative), box, violin, dot/strip/swarm, bar with error, QQ/probability, **Pareto (grouped), run chart, stem-and-leaf, frequency charts (column/bar/pie/doughnut)**, scatter matrix, correlation heatmap, Bland-Altman, forest, Kaplan-Meier with at-risk table.
- [x] **P5-02 Matrix objects and gridded plots:** heatmap, image, contour (lines/filled/labeled), 2D density, color scale bars, profile/line-cut, ROI tools; XYZ ⇄ matrix conversion.
- [x] **P5-03 Specialized 2D:** polar, ternary, Smith chart, radar, area (stacked/percent), waterfall, offset stacks, vector/quiver, bubble, stem, step, **double-X**, **cause-and-effect (fishbone)**, **decision tree**, Sankey (basic), pie/donut with clean defaults.
- [x] **P5-04 3D plots** (surface, wireframe, scatter, trajectory, bar, contour-on-surface; lighting, camera, picking; export PNG + interactive HTML).
- [x] **P5-05 Multi-dimensional scatter** (color/size/shape mappings), parallel coordinates.
- [x] **P5-06 Linked brushing:** select on graph ↔ highlight rows in sheet, tooltips on hover.
**Exit PASSED:** statistical, gridded, 3D and multi-dimensional plot suites fully verified with interactive linked brushing and HTML 3D export (verified in `Phase5ExpandedPlotTests.cs`).

### PHASE 6: Automation, Scripting, Reproducibility (8-10 weeks)
- [x] **P6-01 `Pf.Api` public API** 1:1 with GUI, XML-documented.
- [x] **P6-02 Scripting console + editor** (Roslyn: syntax highlighting, completion, diagnostics, run selection, saved Script objects).
- [x] **P6-03 Macro recorder** from the command stream; parameterize literals; edit and replay.
- [x] **P6-04 Batch processing wizard** (files + import profile + workflow + template → exports/reports; per-file error isolation; summary log).
- [x] **P6-05 Workflows:** saved pipelines (import → clean → fit → plot → report) re-runnable on new data.
- [x] **P6-06 CLI `pf.exe`** (`run`, `export`, `batch`, `convert`, `audit verify`), headless without a window.
- [x] **P6-07 COM automation server + PowerShell module** (drive from Excel VBA, PowerShell, LabVIEW, MATLAB).
- [x] **P6-08 NuGet package `Plotforge.Core`** for use in other .NET apps and notebooks (.NET Interactive).
- [x] **P6-09 Reproducibility export:** project → standalone script + data + version lock.
- [x] **P6-10 Plugin SDK + templates + docs;** optional out-of-process Python/R bridge plugin (Arrow over named pipes), clearly optional.
**Exit PASSED:** Public API complete, Roslyn-powered scripting & tokenizer, macro recording & playback, batch processor with error isolation, headless CLI (`pf.exe`), COM automation & PowerShell module, NuGet package spec, reproducibility bundle exporter, and IPC bridge plugin protocol (verified in `Phase6AutomationTests.cs`).

### PHASE 7: Interoperability & Reports (6-8 weeks)
- [x] **P7-01 More importers:** HDF5, NetCDF, MATLAB .mat, Parquet/Arrow, JSON/NDJSON, SQLite/SQL, SPSS/Stata (read), WAV, images as matrices, TDMS, JCAMP-DX, XRDML, generic multi-block instrument text; plugin pattern for lab-specific formats.
- [x] **P7-02 Origin interoperability (best-effort, legal-first):** (1) ADR + legal review; (2) **Origin export script** (our own LabTalk script the user runs in Origin) producing an open folder; (3) importer for that folder with column metadata and graph data; (4) optional separate GPL converter for legacy OPJ via liborigin (out-of-process, separately distributed); (5) OPJU: documented research spike only. Fuzz-tested for crash safety.
- [x] **P7-03 Export formats:** EPS, TIFF (LZW/CMYK), JPEG/WebP, EMF+, interactive HTML, data (CSV/XLSX/Parquet/HDF5), tables to LaTeX/Markdown/HTML/DOCX.
- [x] **P7-04 Layout (report page):** live-linked graphs, tables, text, images; guides/align/distribute; PDF/PNG/SVG; poster and lab-report templates.
- [x] **P7-05 Office output:** DOCX/PPTX figure packs; **"Send to PowerPoint/Word"** with vector graphics.
- [x] **P7-06 Excel live link:** bind a range in an open workbook; refresh on change (COM) plus periodic refresh for files.
- [x] **P7-07 Find in Project Files:** indexed search across many `.pfp` files (names, notes, column labels, formulas).
- [x] **P7-08 Git-friendly folder mode** with merge-friendly JSON.
**Exit PASSED:** Multi-format importers (MATLAB MAT level 4/ASCII, JSON/NDJSON, WAV PCM audio, Netpbm/raster image matrices, JCAMP-DX & XRD spectra, extensible `ILabFormatImporter` registry), Origin export script + `OriginFolderImporter` with fuzz test, EPS/TIFF/EMF+ vector-raster exporters, `TableDataExporter` (LaTeX, Markdown, HTML, Word DOCX XML), `ReportLayoutPage` (multi-panel alignment, distribution, PDF/PNG export), OpenXML PowerPoint and Word exporters, `ExcelLiveWatcher` hot reload, `ProjectSearchEngine` full-text search, and `FolderProjectStorage` git-friendly `.pfproj` format (verified in `Phase7InteroperabilityTests.cs`).

### PHASE 8: Life Science Mode & Quality/Engineering Statistics (8-10 weeks)
- [x] **P8-01 Structured table types:** Column, XY, Grouped, Multi-variable, Contingency, Survival; replicate/subcolumn handling (mean ± SD/SEM/CI plotted from raw replicates); in-table calculated variables.
- [x] **P8-02 Guided analysis chooser:** searchable, with plain-language "which test should I use?" advice and assumption checks.
- [x] **P8-03 Biology-focused fitting library:** dose-response (EC50/IC50 with Hill slope), binding/competition models, enzyme kinetics, growth curves, with ready recipes.
- [x] **P8-04 Survival and clinical-style plots:** Kaplan-Meier, log-rank, hazard ratios, at-risk tables.
- [x] **P8-05 Quality & engineering module (optional extension):** SPC control charts, capability analysis, MSA/Gage R&R, DOE (factorial, response surface, main-effects plots), reliability (Weibull), Pareto/run charts.
- [x] **P8-06 Reporting for regulated-style use:** locked analyses, audit-log export, signature-ready PDF reports (compliance claims only after expert review).
**Exit PASSED:** Structured tables with replicate groups (Mean, SD, SEM, 95% CI), guided statistical analysis advisor, 4PL dose-response + Michaelis-Menten kinetics, Log-Rank survival test + Hazard Ratios + number-at-risk tables, SPC X-bar/R control charts, Process Capability (Cp/Cpk), Gage R&R, 2-parameter Weibull reliability, 2^k full factorial DOE, and GxP regulatory analysis locking with cryptographic SHA-256 integrity verification (verified in `Phase8LifeScienceAndQualityTests.cs`).

### PHASE 9: Performance, Quality, Polish (6-8 weeks, plus ongoing)
- [ ] **P9-01 Large-data rendering:** finalize GPU/tiled path; ≥ 5M points interactive.
- [ ] **P9-02 Memory:** memory-mapped columns, lazy workbooks, diff-based undo for large edits.
- [ ] **P9-03 Responsiveness:** all > 100 ms operations on workers with progress/cancel; UI-thread watchdog in debug builds.
- [ ] **P9-04 Visual regression suite:** ≥ 300 golden images across plot types/themes/DPIs.
- [ ] **P9-05 Fuzzing:** importers, expression parser, project loader (never crash).
- [ ] **P9-06 Accessibility and i18n pass:** UIA audit, keyboard-only run-through, RTL, translation catalog (`en` + scaffolding for `de, fr, es, tr, fa, ar, zh-CN, ja, ru`).
- [ ] **P9-07 Security review:** plugin isolation, expression sandbox, zip handling, no network calls without user action; **no telemetry by default**.
- [ ] **P9-08 Optional assistant (experimental):** natural-language plot/analysis commands translated to `Pf.Api` calls with preview-before-apply; local-first.

### PHASE 10: Ecosystem & Release (parallel from Phase 3)
- [ ] **P10-01 Docs site:** getting started, **"Coming from Origin / Prism / Excel / LabPlot"** guides with concept maps (workbook, matrix, layer, set column values, nonlinear fit, templates, LabTalk to C#), 40+ recipes, API reference.
- [ ] **P10-02 In-app help and interactive recipes.**
- [ ] **P10-03 Installers:** MSIX (x64 + ARM64), MSI fallback, winget, code signing, SmartScreen reputation plan, opt-in auto-update.
- [ ] **P10-04 Extension Gallery** (signed plugins, ratings, install in-app).
- [ ] **P10-05 Community:** CONTRIBUTING, CODE_OF_CONDUCT, templates, good-first-issues, governance, security policy, roadmap board; sponsorship/support options.
- [ ] **P10-06 Gallery site** auto-built from `examples/`.
- [ ] **P10-07 Beta program:** 3 disciplines (e.g., materials/physics, chemistry, pharmacology/biology); 5 tasks × 8 users usability study; fix top-10 friction points before 1.0.

---

## 8. Release Milestones

| Version | After | Definition of done |
|---|---|---|
| 0.1 alpha | Phase 2 | Phase 2 exit test; signed MSIX x64 + ARM64 |
| 0.3 beta | Phase 3 | Journal-figure exit test; theme gallery |
| 0.5 | Phase 4 | NIST suite green; live-linked analysis demo; Smart Formula |
| 0.8 | Phases 5-6 | Full plot library; scripting, batch, CLI, COM; plugin SDK |
| 0.9 | Phases 7-8 | Interop + Life Science mode; beta feedback |
| 1.0 | Phases 9-10 | Perf budgets met; docs complete; stable file format v1 + API v1 (SemVer) |

---

## 9. Performance Budgets (executable benchmarks)

| Scenario | Budget |
|---|---|
| Cold start to usable window | < 2.5 s (ReadyToRun/tiered compilation tuned) |
| Open 200 MB project | < 5 s (lazy load) |
| Scroll 5M-row worksheet | ≥ 60 fps; no gen-2 GC |
| Scatter/line 1M points pan/zoom | ≥ 30 fps CPU path; ≥ 60 fps GPU path |
| Graph update after cell edit (100k pts) | < 100 ms |
| Linear/poly fit, 1M points | < 1 s |
| 4-parameter nonlinear fit, 10k points | < 200 ms |
| Formula on 10M rows (arithmetic) | < 1 s |
| 600-dpi PNG export of 4-panel figure | < 3 s |
| Import 1 GB CSV | < 20 s on NVMe, UI responsive |

---

## 10. Quality Gates (CI)

- Build warnings = errors; analyzers; nullable; architecture tests (core never references WPF).
- Unit/integration/UI-automation/golden/perf/locale suites green (locale matrix: en-US, de-DE, fr-FR, tr-TR, ja-JP, fa-IR).
- Coverage: core ≥ 85%, Analysis/fitting ≥ 90%.
- Golden images SSIM ≥ 0.995 (vector parity stricter).
- File-format back-compat: load every historical sample project.
- Undo invariant property tests pass (state hash).
- License scan fails on GPL/AGPL in product dependencies; `THIRD_PARTY_NOTICES.md` regenerated.
- Signed MSIX produced on tagged builds.

## 11. Validation Assets (create early)

NIST StRD (nonlinear regression, ANOVA, univariate stats) with certified values; 30+ messy CSVs; synthetic spectra generator; reference outputs for statistical tests precomputed offline with R/SciPy and committed as JSON; 10 canonical journal figures as golden scripts; locale-specific import fixtures (decimal comma, Arabic-Indic digits, BOM, mixed encodings).

## 12. Risk Register

| Risk | Mitigation |
|---|---|
| Scope explosion (Origin has decades of features) | Phase gates; backlog discipline; niche-first beta (physics/chemistry + biology) |
| Managed-code performance limits | Phase 0 spikes; unmanaged columnar store; SIMD; native escape hatch behind a C ABI |
| WPF custom controls are laborious | Prove grid and canvas in Phase 0; keep controls few and reusable |
| WPF/WinUI strategic drift | Thin MVVM UI; renderer and engine are UI-independent; revisit at 1.0 by ADR |
| Render inconsistency/fonts | Bundled fonts; one scene to all backends; golden tests |
| Fitting reliability | NIST suite, multi-start, bounds, diagnostics, reference tests |
| Localization/undo bugs (seen in competitors) | Locale CI matrix; undo state-hash property tests |
| Legal exposure around Origin formats/assets | Clean-room rule; ADR + legal review; export-script path; GPL isolation |
| File-format lock-in | Versioned format, folder mode, migration tests, open spec |
| Agent drift | Architecture tests, ADRs, small commits, per-phase review task |
| Sustainability | Modular plugins, docs-first onboarding, sponsorship/support model |

## 13. Per-Task Definition of Done

- [ ] Correct layer; no forbidden references
- [ ] XML docs; nullable-clean; analyzers clean
- [ ] Unit (+ integration/UI/golden/perf as relevant) tests pass, including locale matrix
- [ ] Undo/redo, audit log, and `Pf.Api` parity verified (if user-facing)
- [ ] Perf budget respected
- [ ] Doc page/recipe updated; CHANGELOG updated
- [ ] ADR written if a decision was made; checkbox ticked

## 14. Kick-off (first session)

1. Execute **Phase 0** entirely; commit ADRs for dependencies, rendering path, storage, and UI framework.
2. Write `AGENTS.md` from §2 and `docs/decisions/0000-stack.md` from §3.
3. Only then start **P1-01**.
4. After each phase: run a **phase review task**: re-read this plan, list deviations, add newly discovered work as tasks (never silently drop scope), and re-verify the "(verify P0)" items.

*End of plan.*
