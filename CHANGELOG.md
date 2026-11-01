# Changelog

All notable changes to Plotforge will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]
### Added
- [x] **P2-02 Worksheet editing operations**:
  - `src/Pf.Data`: Implemented full suite of undoable data commands: `SetColumnDesignationCommand`, `MaskRowsCommand`, `FillSeriesCommand`, `SortWorksheetCommand` (multi-key sorting across all columns), `TransposeWorksheetCommand`, and `PasteClipboardCommand` with type inference and automatic column/row expansion.
  - `src/Pf.Data`: Implemented `WorksheetStatistics` calculating Count, Sum, Mean, Min, Max, and sample StdDev across multi-range selections.
  - `src/Pf.App`: Integrated in-place cell editor in `WorksheetControl` (triggered by double-click, Enter, or F2) and keyboard shortcuts for copy (Ctrl+C), paste (Ctrl+V), and delete with undo/redo command execution.
  - `src/Pf.App`: Wired real-time status bar statistics display in `MainViewModel` reacting to worksheet selection changes.
  - `src/Pf.Api`: Added session methods for designation changes, row masking, series filling, multi-key sorting, transposing, pasting, and statistics calculation with full audit tracking.
  - `tests/Unit/Pf.UnitTests/WorksheetEditingTests.cs`: Unit tests verifying all editing commands, undo/redo state restoration, multi-key sort permutations, transposition, TSV parsing, and statistical calculations.
  - `tests/Ui/Pf.UiTests/WorksheetEditingUiTests.cs`: UI tests verifying in-place editing, undo/redo on STA thread, and status bar statistics updates.
- [x] **P2-01 Worksheet control**:
  - `src/Pf.Data`: Added `CellRange` and `WorksheetSelection` supporting disjoint multi-range selections, active cell focus, intersection checks, and selection change notifications.
  - `src/Pf.Data`: Enhanced `Worksheet` with frozen header metadata support (`HeaderRowType`: ShortName, Designation, LongName, Units, Comments, UserParameters) and `VirtualGridViewport` with hit-testing for headers and data cells.
  - `src/Pf.App`: Implemented `WorksheetControl` virtualized WPF control with custom `OnRender` and frozen pens/brushes, rendering frozen header rows, frozen row index headers, data cells, selection highlights, active cell borders, and masked row styling with 0 Gen-2 GCs.
  - `src/Pf.Api`: Added session selection methods (`SelectRange`, `ClearSelection`) guaranteeing complete API parity with GUI capabilities.
  - `tests/Unit/Pf.UnitTests/WorksheetSelectionTests.cs`: Unit tests for cell range math, multi-range selection, viewport hit-testing, and API parity.
  - `tests/Ui/Pf.UiTests/WorksheetControlTests.cs`: UI tests for STA control layout, column/row selection, and 5M-row smooth scrolling benchmark meeting §9 perf budget (>= 60 FPS, 0 Gen-2 GCs).
- **Phase 1 Milestone Exit Verification**: Complete end-to-end integration test (`Phase1ExitTests`) verifying project creation, nested workbooks, zero-copy `MirrorColumn<T>` views, headless manipulation via `Pf.Api` (`PlotforgeSession`), `.pfp` container and `.pfp.d/` folder persistence, round-trip reload, atomic Undo/Redo restoration, and cryptographic audit log chain verification.
- `src/Pf.Api`: Implemented public headless API facade (`PlotforgeSession`) providing high-level commands for project manipulation, columnar operations, mirror bindings, cell edits, and audit tracking.
- [x] **P1-11 Crash handling, autosave, recovery, structured logging.**
- `src/Pf.Core`: JSON-formatted `StructuredLogger` with automated daily log rotation and severity filtering.
- `src/Pf.IO`: `AutosaveManager` supporting atomic snapshots, crash recovery candidate discovery, and clean project restoration.
- `src/Pf.App`: Global `CrashReporter` trapping unhandled AppDomain, Dispatcher, and TaskScheduler exceptions, generating emergency crash dumps and recovery notifications.
- `tests/Unit/Pf.UnitTests/DiagnosticsTests.cs`: Unit tests for JSON structured logging and autosave snapshot/recovery cycles.
- `tests/Ui/Pf.UiTests/CrashRecoveryTests.cs`: UI tests for crash dump generation and MainViewModel autosave restoration.
- [x] **P1-10 Command palette with action registry.**
- `src/Pf.Core`: Global `ActionRegistry` and `PaletteAction` with multi-tier fuzzy and whole-word relevance scoring, keyword matching, and execution guards.
- `src/Pf.App`: Global `Ctrl+K` Command Palette overlay with real-time action filtering, category badges, keyboard navigation (Up/Down/Enter/Esc), and core action registrations across File, Edit, View, Plot, Analysis, and Tools.
- `tests/Unit/Pf.UnitTests/ActionRegistryTests.cs`: Unit tests verifying action registration, unregistration, ranking, and disabled state filtering.
- `tests/Ui/Pf.UiTests/CommandPaletteTests.cs`: UI tests verifying command palette open/close, live search filtering, wrap-around keyboard navigation, and execution.
- [x] **P1-09 WPF shell:** main window, dockable panels (Project Explorer/Project Browser, Properties/Inspector, Log, Console), theme, settings, recent files, window layout save/reset.
- `src/Pf.App`: WPF desktop shell built with C# 14 / .NET 10 LTS and AvalonDock docking system, featuring:
  - Dockable panel layout: Project Explorer tree, Properties/Inspector data grid, Audit & Events Log, and Interactive Console.
  - Central document tab area for virtualized worksheets and graph canvases.
  - Dark/Light theme switching, recent projects tracking, and AvalonDock XML layout persistence with one-click "Reset Window Layout".
- `tests/Ui/Pf.UiTests`: UI test suite validating `MainViewModel`, `AppSettings` persistence, project explorer node tree, properties inspection, console execution, and layout reset.
- [x] **P1-08 Plugin abstractions + loader skeleton.**
- `src/Pf.Plugins.Abstractions`: Extensible plugin contracts (`IPlugin`, `IFitFunctionPlugin`, `IImporterPlugin`, `IExporterPlugin`, `IPlotTypePlugin`, `IAnalysisToolPlugin`, `IPluginHostContext`).
- `src/Pf.Core`: Isolated dynamic plugin loader (`PluginLoadContext` with `isCollectible: true`, `PluginManager`, `PluginHostContext`) supporting discovery, dependency isolation, and clean unloading.
- `tests/Unit/Pf.UnitTests/PluginSystemTests.cs`: Unit tests verifying plugin initialization, evaluation, derivative calculation, host logging, service registration, and context unloading.
- [x] **P1-07 Culture hardening:** analyzer rules, locale test harness (de-DE, fr-FR, tr-TR, ja-JP, fa-IR).
- `tests/Locale/Pf.LocaleTests`: Comprehensive cross-culture test harness validating invariant numeric string formatting, SHA-256 state hashing, cryptographic audit log chain verification, and project serialization/deserialization across `de-DE`, `fr-FR`, `tr-TR`, `ja-JP`, and `fa-IR`.
- `src/Pf.Data`: Hardened `NativeColumn<T>`, `FormulaColumn<T>`, and `MemoryMappedColumn<T>` with `string.Create(CultureInfo.InvariantCulture, ...)` to ensure culture-safe formatting across all UI and system environments.
- `src/Pf.IO`: Recursive folder tree and column binary buffer preservation in `ProjectStorage`, guaranteeing bit-exact numeric round-trip across any locale.
- [x] **P1-06 Project format v1:** save/load, atomic writes, migrations framework, folder mode, spec at `docs/dev/file-format.md`.
- `src/Pf.IO`: Project storage container format (`ProjectStorage`, `ProjectManifest`, `ProjectDto`), atomic file replacement, `.pfp.d/` folder mode, schema migrations registry (`MigrationRegistry`), and archive security (ZipSlip path validation, ZipBomb compression ratio limits).
- `tests/Unit/Pf.UnitTests/ProjectStorageTests.cs`: Unit tests verifying save/load round-trips for both `.pfp` and folder modes, schema migration, graceful handling of corrupt archives, and ZipSlip path traversal prevention.
- Repository initialization with `PLAN.md`, `AGENTS.md`.
- `docs/decisions/0000-stack.md`: Architecture and technology stack decision.
- `docs/decisions/0001-dependencies.md`: Third-party dependencies and license verification (P0-01).
- `Directory.Build.props`: .NET 10, C# 14, WarningsAsErrors, culture safety analyzer rules.
- `Plotforge.slnx`: Full solution layout with all 13 `src/` projects and 3 `tests/` projects (P0-07).
- `docs/decisions/0002-rendering-pipeline.md`: Unified SkiaSharp rendering pipeline decision (P0-02).
- `docs/decisions/0003-large-data-rendering.md`: Large-data rendering and M4 decimation architecture decision (P0-03).
- `docs/decisions/0004-virtualized-grid.md`: Custom virtualized grid architecture decision for 5M+ row datasets (P0-04).
- `docs/decisions/0005-column-storage-and-mirrors.md`: Columnar storage, Mirror Columns, and memory-mapped I/O decision (P0-05).
- `docs/decisions/0006-ui-framework.md`: UI framework confirmation (WPF on .NET 10 LTS) based on docking and custom canvas evaluation (P0-06).
- `src/Pf.Data`: `IColumn`, `NativeColumn<T>`, `MirrorColumn<T>` zero-copy views, `MemoryMappedColumn<T>` lazy memory-mapped storage, and `VirtualGridViewport`.
- `src/Pf.Data`: `IColumn`, `NativeColumn<T>`, `MirrorColumn<T>` zero-copy views, `MemoryMappedColumn<T>` lazy memory-mapped storage, and `VirtualGridViewport`.
- `tests/Perf/Pf.PerfSpikes/StorageSpikeTests.cs`: Benchmarks verifying MirrorColumn zero-allocation and 1GB file lazy open in <10ms.
- `src/Pf.Core`: Event bus (`EventBus`), reactive dependency graph (`DependencyGraph`), cycle detection with path reporting, topological evaluation engine, and background scheduler (`DependencyScheduler`) with coalescing and clean cancellation (P1-01).
- `src/Pf.Core`: Hierarchical project object model (`Project`, `Folder`, `ProjectObject`) with GUID identity, parent hierarchy, and naming validation rules (P1-02).
- `src/Pf.Data`: `Workbook`, `Worksheet`, `ColumnBase`, `NativeColumn<T>`, `FormulaColumn<T>`, `MirrorColumn<T>`, `ColumnMask` bit-level row exclusion, and `UserParameters` metadata rows (P1-02).
- `src/Pf.Core`: Typed property schema system (`PropertyDefinition`, `ObjectSchema`, `ValidationResult`, `AffectsKind`) powering inspection, validation, reset-to-defaults, copy/paste formats, and JSON serialization (P1-03).
- `src/Pf.Core`: Command and Undo/Redo architecture (`ICommand`, `CommandManager`, `MacroCommand`) supporting merging, macro grouping, script generation (`ToScript`), and undo/redo execution (P1-04).
- `src/Pf.Data`: Core data commands (`SetCellValueCommand<T>`, `SetColumnMaskCommand`, `AddColumnCommand`, `SetColumnFormulaCommand`) and `StateHasher` SHA-256 state hashing (P1-04).
- `src/Pf.Core`: Cryptographically hash-chained append-only audit log (`AuditLog`, `AuditEntry`, `AuditVerificationResult`) verifying data state provenance and detecting tampering (P1-05).
- `src/Pf.Cli`: Implemented `pf audit verify <file.json>` CLI command validating cryptographic audit integrity with standard status and return codes (P1-05).
- `tests/Unit/Pf.UnitTests/AuditLogTests.cs`: Unit tests verifying hash-chain verification, tamper detection, entry deletion detection, and CLI command execution.
- `tests/Unit/Pf.UnitTests/CommandSystemTests.cs`: State-hash property tests and unit tests verifying Do->Undo exact state-hash restoration, command merging, and macro execution.
- `tests/Unit/Pf.UnitTests/PropertySchemaTests.cs`: Unit tests verifying 20 plot, font, and axis schema definitions round-trip JSON and reject invalid values with descriptive messages.
- `tests/Unit/Pf.UnitTests/ObjectModelTests.cs`: Unit & FsCheck property tests verifying project hierarchy, naming rules, row masking, and zero-allocation mirror column propagation.
- `tests/Unit/Pf.UnitTests/DependencyGraphTests.cs`: Unit & FsCheck property tests verifying random DAG topological order, cycle detection, and cancellation guarantees.
- `tests/Perf/Pf.PerfSpikes/GridPerformanceSpikeTests.cs`: Benchmarks verifying 5M x 20 doubles memory (<0.8 GB vs 1.5 GB budget) and 60+ FPS scrolling with zero Gen-2 GCs.
- `src/Pf.Render`: Scene graph, node hierarchy (`GroupNode`, `LineNode`, `RectNode`, `TextNode`, `MarkerNode`), `M4Decimator` for 1M-10M point datasets, and `SkiaRenderer` multi-target exports (PNG, PDF, SVG).
- `tests/Perf/Pf.PerfSpikes/LargeDataPerformanceTests.cs`: Benchmarks verifying 1M points (<15ms) and 10M points (<120ms) decimation budgets.
- `tests/Unit/Pf.UnitTests/RenderingSpikeTests.cs`: Unit tests verifying PNG, PDF, and SVG scene output.
- `.github/workflows/ci.yml`: Multi-architecture (x64, ARM64) CI pipeline configuration with code signing placeholders.
