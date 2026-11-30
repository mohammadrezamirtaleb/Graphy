# Graphy and OriginPro research

Reviewed on 2026-11-30 against Graphy commit `789dc14a7bbd8d69395ccbe0c8dea6e9871830bc`.

The largest immediate gaps are usable workflows around existing engines, full project persistence, and trustworthy automation. Graphy already contains more plotting and scientific code than its desktop makes available.

## Research scope

The baseline is OriginPro 2027, released on November 11, 2026. The review covers the official documentation index, feature comparison, release highlights, analysis and graphing guides, import/export, repetitive tasks, selected App descriptions, official GitHub repositories and selected community projects. Origin capabilities below come from documentation and examples. Graphy findings come from source inspection. This review includes no new live Origin session, numerical certification or competitor performance benchmark. [Release announcement][release]

All 25 public repositories returned by the OriginLab organization search were enumerated. Complete, non-truncated recursive file indexes were retrieved for Python-Samples, Apps and Templates. Their 917 file entries were screened by path, with selected scripts and descriptions read in detail. This is a bounded survey of relevant public GitHub material. Individual documentation pages, every App and every community repository still require additional review for implementation-level parity. [Organization][org]

| Indexed repository | Tree SHA | File entries | Inspection depth |
| --- | --- | --- | --- |
| Python-Samples | 9d2907866a74c7791b4ad63c6de512ab5793ed1e | 68 | Whole index, selected fitting, linked-axis, marker-mapping and NetCDF scripts |
| Apps | c6f94a2c2976c35c4443af4c33c46c0314fe0e12 | 80 | Whole index, README, Color Editor instructions and source-folder inventory |
| Templates | a3287931e1a58366f2eca63551ab0d3fd34c60f9 | 769 | Whole index, category and template-name inventory |

These are references for product behavior and future fixtures. The sample scripts were read as source material. Their execution and binary project fidelity remain unverified. [Python examples][python-samples], [App sources][apps], [Template catalog][templates]

## Existing Graphy foundations

| Capability | Repository evidence | Boundary verified by inspection |
| --- | --- | --- |
| Worksheet plots | [WorksheetPlots.cs](../../src/Pf.Api/WorksheetPlots.cs), [ProjectWorkflowTests.cs](../../Test/Unit/Pf.UnitTests/Integration/ProjectWorkflowTests.cs) | Eight desktop plot kinds, seven serialized series classes, linked worksheet data and round-trip tests |
| Figure editing | [FigureHitTesting.cs](../../src/Pf.Plot/FigureHitTesting.cs), [PropertiesViewModel.cs](../../src/Pf.App/ViewModels/PropertiesViewModel.cs) | Selecting and editing supported figure elements exists |
| Analysis reports | [AnalysisRunner.cs](../../src/Pf.Analysis/AnalysisRunner.cs), [AnalysisSession.cs](../../src/Pf.Api/AnalysisSession.cs) | 21 shared runner operations, retained recipes, hashes, stale/frozen status |
| Scientific engines | [AdvancedFitting.cs](../../src/Pf.Analysis/AdvancedFitting.cs), [EngineeringStats.cs](../../src/Pf.Analysis/EngineeringStats.cs) | Weighted/global fitting, Deming line fit and several engineering routines exist below the desktop workflow |
| Data and persistence | [TabularFileImporter.cs](../../src/Pf.IO/TabularFileImporter.cs), [DatabaseImporter.cs](../../src/Pf.IO/DatabaseImporter.cs) | Text/XLSX imports and ODBC snapshots exist with explicit restrictions |
| Reproducibility | [DependencyGraph.cs](../../src/Pf.Core/DependencyGraph.cs), [WorkflowPipeline.cs](../../src/Pf.Scripting/WorkflowPipeline.cs) | Dependency and pipeline primitives exist, with incomplete desktop integration |
| Publication checks | [FigureChecker.cs](../../src/Pf.Plot/FigureChecker.cs) | Font size, contrast, decimals and overlap checks exist |

## Status and priority

**Partial** means relevant code exists and specific delivery steps remain. **Missing** means an implementing path was not found in the inspected source. **Validate** means a primitive exists but broader correctness or interoperability is unestablished. Search matches in help text, gallery descriptions and class names alone do not establish implementation.

The 60 work packages below comprise 42 Partial, 17 Missing and one Validate finding. This classification records the inspected code state and the remaining acceptance work.

**P0** addresses user trust and saving work. **P1** completes frequent scientific workflows. **P2** expands specialist capability. Priorities are product judgments for a general scientific desktop, subject to change after choosing a target research discipline. Rows are work packages with overlapping subfeatures, so they cannot be used to calculate a parity percentage.

## Data preparation and connectors

| ID | Capability to complete | Graphy status and evidence | Remaining work | Priority and Origin evidence |
| --- | --- | --- | --- | --- |
| D01 | Persistent data connections | Partial, FileWatcherImporter and ExcelLiveWatcher | Save source identity, schema mapping, refresh state, relative paths and reconnect behavior | P0 [Connectors][imports] |
| D02 | Database query workspace | Partial, DatabaseImporter.ReadTable and DatabaseImportDialog | Parameterized queries, preview, saved mapping and explicit truncation handling beyond the current 100,000-row desktop snapshot | P1 [Database import][imports] |
| D03 | Scientific container navigation | Partial, MatlabFileReader handles Level 4/ASCII | MAT v5/v7.3, HDF5, NetCDF, variable selection, slicing and metadata-aware reads | P1 [Import formats][imports], [NetCDF example][netcdf-sample] |
| D04 | Instrument connector catalog | Partial, ScientificInstrumentTextReader and ILabFormatImporter | Versioned adapters and real fixtures for binary formats such as TDMS and pCLAMP ABF | P2 [Third-party import][imports], [pCLAMP examples][apps] |
| D05 | Origin project migration | Partial, OriginFolderImporter imports exported CSV and limited manifest metadata | Preserve hierarchy, column metadata and graphs with a loss report, then certify native OPJ/OPJU bridge behavior separately | P1 [File reader][liborigin], [Read-only R importer][ropj] |
| D06 | Worksheet transformation UI | Partial, API SortWorksheet and Transpose plus DataTools | Preview and expose row-preserving sort, filters, missing-value handling and duplicate policies for mixed types and masks | P1 [Data processing][data-processing] |
| D07 | Relational worksheet joins | Missing in inspected API/DataTools | Key matching, duplicate-key policy, unmatched-row preview, types and undoable outputs | P1 [Data processing][data-processing] |
| D08 | Stack, unstack and pivot | Missing as complete operations | Reversible reshape with explicit aggregation and category ordering | P1 [Worksheet manipulation][worksheet] |
| D09 | Web and cloud data workflow | Missing as a desktop connector workflow | URL/table selection, refresh, credentials where required and clear offline behavior | P2 [Web sources][imports] |
| D10 | Mirror sheets and replicate editing | Partial, MirrorColumn and StructuredTable | Whole-sheet views, deletion/reference lifetime rules and persistent grouped-replicate UI | P1 [Recent data features][versions] |

Graphy's general file picker routes through TabularFileImporter, while several additional readers exist as separate API entry points. Extending the picker requires actual parser dispatch, format-specific validation and fixtures. Renaming a file extension cannot establish support. [Current dispatch](../../src/Pf.IO/TabularFileImporter.cs)

## Figures, editing and publication

| ID | Capability to complete | Graphy status and evidence | Remaining work | Priority and Origin evidence |
| --- | --- | --- | --- | --- |
| G01 | Matrix and contour workflow | Partial, GriddedSeries and API AddHeatmapPlot/AddContourPlot | Data editor, selectable color scale, range controls, enabled gallery actions and project round-trip | P1 [Matrix plots][graphing] |
| G02 | 3D workspace | Partial, Plot3D and API scatter/surface methods | Camera interaction, axes and color-bar controls, source mapping, serialization and fidelity fixtures | P2 [3D graphs][graphing] |
| G03 | Specialized scientific 2D plots | Partial, Polar/Ternary/Radar/Quiver/Step/PieDonut series | API/UI coverage and serialization for actual experimental datasets | P2 [Graph families][graphing] |
| G04 | Statistical plot workspace | Partial, QQ/Pareto/BlandAltman/KaplanMeier/Dot series | Source selectors, assumptions, editable reports and saved graphs | P1 [Statistical graphs][statistics] |
| G05 | Hierarchical and flow plots | Missing implementations for the disabled Sankey, alluvial, chord, treemap, sunburst and dendrogram entries | Define supported layouts and data contracts, then add renderers, editing and persistence | P2 [Graph families][graphing] |
| G06 | Group and data-driven styles | Partial, CategoricalMapping, Colormap and MultiDimensionalSeries | Bind size/shape/color to columns, group controls and persistent category legends | P1 [Indexed markers][marker-sample] |
| G07 | Advanced figure saving | Partial, ProjectStorage.V3 explicitly rejects several settings | Round-trip axis breaks/formula links, advanced scatter mappings, inter-series fills and additional series | P0 [Axis mapping example][axis-sample], [Current save restrictions](../../src/Pf.IO/ProjectStorage.V3.cs) |
| G08 | Figure assembly workflow | Partial, MultiPanelLayout, layer commands and report-layout primitives | Multi-select alignment, grouped edits, shared legends, reusable figure recipes and export verification | P1 [Graph customization][customizing] |
| G09 | Publication delivery | Partial, PNG/SVG/PDF export and OfficeExporter | Unified preview/batch export, multipage reports and an explicit choice between images and editable object integration | P1 [Publishing workflows][publishing] |
| G10 | Full publication preflight | Partial, FigureChecker and JournalPresets | Check units, final-size clipping, error-bar meaning and raster/vector behavior with explainable reversible fixes | P1 [Origin Graph Publisher][publisher] |

The desktop gallery advertises eleven categories, but PlotTypeEntry.Kind maps only eight active plot kinds. Several advanced renderers are therefore integration work, while the hierarchical/flow entries also need implementing algorithms. [Gallery availability](../../src/Pf.App/Models/PlotGalleryModels.cs)

## Fitting and spectroscopy

| ID | Capability to complete | Graphy status and evidence | Remaining work | Priority and Origin evidence |
| --- | --- | --- | --- | --- |
| F01 | Nonlinear fit workbench | Partial, CurveFitting and FitModels, desktop runner exposes linear/Gaussian | Model selection, parameter initialization, bounds, fixed values, fit curve and residuals in one saved workflow | P1 [Fitting tools][analysis] |
| F02 | Weighted and global fit UI | Partial, AdvancedFitting.Weighted/Global | Sigma-column mapping, shared parameter editor, per-dataset residuals and provenance | P1 [Fit comparison table][comparison] |
| F03 | Broader errors-in-variables models | Partial, OrthogonalLine is a constant-error Deming line fit | Nonlinear/implicit ODR and surface models with certified reference datasets | P2 [Fitting scope][comparison] |
| F04 | Model comparison workspace | Partial, FitResult already reports AIC/BIC | Multiple-model runs, common input masks, rank/report views and validation of selection criteria | P1 [Model ranking][comparison] |
| F05 | Baseline correction suite | Missing dedicated implementations | Anchor-based, ALS and selected spectroscopy baselines with retained raw data | P1 [Peak analysis][peaks] |
| F06 | Peak Analyzer | Partial, FindPeaks detects local maxima and Gaussian fitting exists | Overlapping components, mixed peak functions, joint baseline fit, peak bounds, FWHM/area and diagnostics | P1 [Peak Analyzer workflow][peak-help] |
| F07 | Batch peak and sequential fitting | Partial, BatchProcessor and limited pipeline fitting | Reusable spectral recipes, parameter carry-forward, per-file review, cancellation and result summaries | P1 [Batch fitting example][batch-sample], [Sequential fitting][sequential-sample] |
| F08 | Fit uncertainty and custom models | Partial, standard errors and callable FitFunction | Verified intervals, confidence/prediction bands, user model organizer and robust loss options | P1 [Fitting workflow][analysis], [Fit options][comparison] |

## Statistics and experimental design

| ID | Capability to complete | Graphy status and evidence | Remaining work | Priority and Origin evidence |
| --- | --- | --- | --- | --- |
| S01 | Grouped ANOVA and post-hoc workflow | Partial, HypothesisTests.OneWayAnova | Expose grouped input, add needed factorial/repeated-measures models, multiple-comparison corrections and linked outputs | P1 [Statistics][statistics] |
| S02 | Mixed-effects and MANOVA | Missing implementing routines | Subject/random-effect specification, model diagnostics and verified estimates | P2 [Mixed effects App][mixed], [Model coverage][comparison] |
| S03 | Multivariate analysis | Missing implementing PCA/PLS/factor/cluster/discriminant routines | Scaling choices, score/loadings plots, explained variance and validation | P2 [Multivariate tools][statistics] |
| S04 | Generalized regression | Missing complete multiple/logistic/Poisson modeling workflow | Design matrices, categorical coding, diagnostics and validated predictions | P2 [Regression tools][statistics] |
| S05 | Distribution and normality breadth | Partial, Jarque-Bera plus Normal/Exponential fits | Selected Shapiro-Wilk/Anderson-Darling/KS methods, goodness-of-fit diagnostics and documented limits | P1 [Distribution tools][statistics] |
| S06 | Rank/correlation and exact inference | Partial, Pearson, asymptotic Mann-Whitney/Wilcoxon, Kruskal-Wallis and ChiSquare | Spearman/Kendall/partial correlation, exact small-sample paths and multiplicity policies | P1 [Tests and correlations][statistics] |
| S07 | Survival and reliability workbench | Partial, KaplanMeierSeries, log-rank/risk tables and EngineeringStats.Weibull | Censoring-aware input/reporting, full survival curves, Cox models and numerical certification | P2 [Survival tools][comparison] |
| S08 | Power, sample size and ROC | Missing implementing workflows | Test-specific planning, alternative hypotheses, ROC/AUC and interval validation | P2 [Statistical planning][comparison] |
| S09 | Quality engineering workspace | Partial, XBarR, Cp/Cpk, GageRR, Weibull and factorial-effect routines | Expose parameterized workflows, broaden chart/rule coverage, censored reliability and valid DOE construction | P2 [Quality tools][comparison] |
| S10 | Life-science tables and assays | Partial, StructuredTable and 4PL/Michaelis-Menten/binding routines | Group/replicate editor, verified fit uncertainty, assay pipelines and persistent linked result figures | P1 [Life-science updates][release] |

Recommendations in GuidedAnalysisAdvisor and help pages can name methods that have no implementing operation. The shared AnalysisRunner has 21 actual operations and is the safer starting inventory for desktop analyses. [Dispatch](../../src/Pf.Analysis/AnalysisRunner.cs), [Advisor](../../src/Pf.Analysis/GuidedAnalysisAdvisor.cs)

## Signals, matrices and images

| ID | Capability to complete | Graphy status and evidence | Remaining work | Priority and Origin evidence |
| --- | --- | --- | --- | --- |
| I01 | Filtering workbench | Partial, moving average/median/FFT primitives | Savitzky-Golay, designed FIR/IIR filters, boundary policies and response visualization | P1 [Signal processing][signals] |
| I02 | Time-frequency and wavelets | Missing STFT/CWT/DWT implementations | Window/scaling definitions, inverse checks, spectrograms and confidence handling where applicable | P2 [Signal processing][signals] |
| I03 | Time-series modeling | Missing ARIMA-style modeling routines | Sampling checks, ACF/PACF, stationarity diagnostics, forecasts and uncertainty | P2 [Time-series App][timeseries] |
| I04 | Signal analysis breadth | Partial, convolution, interpolation and integration primitives | Deconvolution, coherence/Hilbert/envelope and multi-channel alignment with defined units | P2 [Signal tools][signals] |
| I05 | Matrix mathematics and interpolation | Partial, MatrixData and grid rendering | Matrix operations, 2D/3D interpolation and integration through API/UI with reference tests | P2 [Mathematics][comparison] |
| I06 | Image analysis workspace | Partial, MatrixImageReader loads images | Calibration, ROI profiles, processing, segmentation/counting and source-linked measurements | P2 [Image processing][image] |

## Automation, research records and extensibility

| ID | Capability to complete | Graphy status and evidence | Remaining work | Priority and Origin evidence |
| --- | --- | --- | --- | --- |
| W01 | Executable desktop console | Partial, ConsoleViewModel prints success for arbitrary text | Connect an actual supported interpreter/session API, show real results/errors, and reject unsupported input | P0 [Programming entry points][docs-index], [Current console](../../src/Pf.App/ViewModels/ConsoleViewModel.cs) |
| W02 | Python and R workflow | Missing actual desktop runtime integration | Chosen runtime protocol, data exchange, cancellation and reproducible environment metadata | P2 [Embedded Python][python], [Automation server][com] |
| W03 | Persistent operation tree | Partial, analysis recipes/stale state and DependencyGraph | Connect source-to-result lineage, parameter editing, dependency preview and cancelable atomic recalculation | P1 [Recalculation/templates][repetition] |
| W04 | Batch/template desktop | Partial, WorkflowPipeline and BatchProcessor | Mapping preview, operation-level templates, result collection, error recovery and shared undo/audit | P1 [Repetitive tasks][repetition] |
| W05 | Portable scientific replay | Validate, ReproducibilityExporter writes a subset of root-level objects | Replay nested workbooks, correct sheet/X/Y references, every supported result/style and verify hashes after execution | P0 [Python examples][python-samples], [Current exporter](../../src/Pf.Scripting/ReproducibilityExporter.cs) |
| W06 | Notes and report documentation | Partial, exported reports and object comments | Editable project notes, links to results, search, attachments and persistent review context | P1 [Publishing notes][publishing], [Sticky Notes][release] |
| W07 | Community extension delivery | Partial, plugin contracts and gallery primitives | Versioned package format, compatibility checks, install/remove UI, examples and published capability tests | P2 [App ecosystem][apps], [Templates][templates] |
| W08 | Agent-accessible scientific API | Partial, local intent proposals and session API | A documented tool protocol with inspectable operations, result provenance and shared history | P2 [Community Origin MCP][origin-mcp] |

The pipeline CleanData branch currently logs verification without performing a cleaning transformation. FitModel currently performs a linear fit despite the broader step name. Expose only what actually executes until these steps have tested contracts. The desktop console currently has the same trust problem. [Pipeline execution](../../src/Pf.Scripting/WorkflowPipeline.cs), [Console behavior](../../src/Pf.App/ViewModels/ConsoleViewModel.cs)

## Additional gaps highlighted by OriginPro 2027

| ID | Capability to complete | Graphy status and evidence | Remaining work | Priority and Origin evidence |
| --- | --- | --- | --- | --- |
| N01 | Hexbin and binned-scatter | Missing dedicated aggregators/renderers | Stable bins, counts/density semantics, selection and large-data tests | P1 [New graph types][highlights] |
| N02 | UpSet plots | Missing | Exact set intersections, sorting/filters, source links and saved editing | P2 [New graph types][highlights] |
| N03 | Linked significance graphics | Missing complete analysis-linked feature | Generate brackets/p-values from saved comparisons, preserve correction/method and update stale state | P1 [Significance plots][release] |
| N04 | Monte Carlo model workspace | Missing implementing simulation workspace | Model graph, explicit seeds, distributions, sensitivity and optimization with numerical validation | P2 [Monte Carlo updates][release] |
| N05 | qPCR and Western Blot assays | Missing dedicated implementations | Domain-specific data/normalization models, controls and reproducible reports | P2 [Assay workflows][release] |
| N06 | Reference lines and robust dose-response | Partial, BioCurveFitting has a 4PL routine | IC50/EC50 linked markers, verified interval estimates and explicit outlier/robust-fit policies | P1 [Life-science enhancements][release] |
| N07 | Rare-event and expanded quality workflows | Partial foundation in EngineeringStats | G/T charts, nonnormal capability, split-plot design and expanded reliability workflows | P2 [Quality updates][release] |
| N08 | Task-focused workspace modes | Partial, shared theme/navigation | User-tested compact/stats/life-science layouts with saved settings and keyboard/DPI/accessibility checks | P1 [GUI modes][highlights] |

## GitHub findings that affect product direction

The public OriginLab organization exposes documentation, examples, Apps and templates. The inventory provides no basis for treating the proprietary Origin engine as publicly available source. The repository named originpro describes itself as documentation source for its Python package. [Organization][org], [originpro repository][originpro-repo]

| Material reviewed | Finding | Use in Graphy R&D |
| --- | --- | --- |
| Official Python examples | Batch Gaussian fitting combines baseline preparation, fixed parameters, result collection and multi-axis plotting | Turn this workflow into an end-to-end acceptance scenario before adding a batch UI. [Example][batch-sample] |
| Linked-axis and marker examples | Functional axes and per-column style mappings are established workflows | Finish persistence and editing around existing Graphy primitives. [Axes][axis-sample], [Markers][marker-sample] |
| Official Templates index | Includes ARIMA, ridge regression, grouped statistics, raincloud and split-violin examples | Use the catalog to discover relevant user tasks, then inspect each selected template's data requirements. [Templates][templates] |
| Official Apps source | Selected pCLAMP, color and project-browser tools are available | Reuse requires a per-file license/dependency check and compatible host assumptions. [Apps][apps] |
| SciDAVis/liborigin | Reader plus opj2dat utility, README describes historical version support | Establish a tested project corpus before promising migration fidelity. Its GPL code conflicts with this repository's main-product dependency rules. [Reader][liborigin], [License][liborigin-license] |
| CRAN Ropj | OPJ reading, no planned writing, GPL >= 3 | Useful compatibility research. Current metadata points to Codeberg for its issue tracker. [Package metadata][ropj] |
| Ge-Shun/origin-mcp | Third-party local bridge around licensed Origin, README says it is still in testing | AI-driven Origin automation already exists in the ecosystem. Graphy's proposed protocol needs measurable reliability and provenance benefits. [Project][origin-mcp] |
| EditaPlot | Codex/Origin workflow with editable output and dataset-specific plotting routes | Open source, AI assistance and journal presets alone do not establish differentiation. Its results require the user's Origin installation. [Project][editaplot] |

### Official repository inventory

Enumerated repositories are grouped by their apparent role. Only the inspection depths above constitute source review.

| Role | Repositories |
| --- | --- |
| Samples and templates | Python-Samples, Templates, Apps, OriginC-Samples, Noho-Training |
| User documentation | user-guide, origin-help, tutorials, quick-help, app, viewer |
| Programming and integration documentation | originpro, python, externalpython, originc, labtalk, x-function, com, labview, orglab, appdev, codebuild |
| Index, licensing and security | originlab.github.io, license, cve |

The full inventory contains 25 repositories at the review date. [OriginLab repositories][org]

## Recommended delivery sequence using TDD

These are proposed development batches. Each begins with an observed failing behavior test, continues through the smallest implementation and finishes with regression checks. New schema support also needs a version bump, migration and compatibility tests.

| Order | Work package | First failing acceptance test | Completion evidence |
| --- | --- | --- | --- |
| 1 | Trustworthy console and pipeline steps, W01/W04 | Enter a supported mutation and verify actual state changes, one undo step and a truthful result. Unsupported input must fail explicitly. CleanData must change the declared values. | API, console and batch integration tests plus audit/replay checks |
| 2 | Advanced plot round-trip, G07 | Save a graph with a formula-linked axis, break and mapped markers, reopen and compare sources and settings | Versioned fixtures and migration tests with exported-image comparison |
| 3 | Source refresh, D01/D02 | Reopen a saved connection, change source rows/schema, preview, refresh and undo | Offline/reconnect, truncation, type/missing-value and cancellation fixtures |
| 4 | Fit workspace, F01/F02/F04 | Fit certified weighted/global data, save parameters, reopen, edit and recompute | Reference estimates/residuals plus stale/provenance and UI tests |
| 5 | Peak workflow, F05/F06/F07 | Recover known synthetic overlapping peak areas after a declared baseline correction | Noisy, negative and overlapping peak references, convergence and batch failure tests |
| 6 | Grouped statistics and significance, S01/S06/N03 | Generate adjusted pairwise comparisons and figure labels from a saved analysis | Independent numerical fixtures and stale-result/linkage tests |
| 7 | Matrix/heatmap and dense scatter, G01/N01 | Import a matrix or dense XY data, plot, select, save, reopen and export | Binning conservation, color-scale, performance and persistence tests |
| 8 | Evidence and replay, W03/W05 | Replay two nested sheets with equal column names but different X/Y data and compare output hashes | Fresh-process replay without installed Origin, source-link and atomic-cancel tests |

The highest-value initial product is a reliable import-to-fit-to-editable-figure workflow for a chosen discipline. A spectroscopy focus would move Peak Analyzer ahead of broad statistical modeling. A life-science focus would prioritize grouped data, multiplicity, dose-response and assays.

## Opportunities for differentiation

These proposals require user research and comparative acceptance tests. The evidence does not establish that OriginPro lacks every related capability.

| Proposal | Existing Graphy starting point | Measurable development target |
| --- | --- | --- |
| Research branches and evidence navigation | Command stream, hashes and retained recipes | Compare alternate masks/models without modifying the original, then replay either branch |
| Portable research bundle | Folder storage and ReproducibilityExporter | A fresh machine reproduces the data, analysis and figure with matching declared hashes |
| Stronger publication checks | FigureChecker and journal presets | Detect scientifically misleading metadata and export problems with actionable explanations |
| Inspectable agent actions | PlotforgeSession and local intent proposals | Preview every mutation, preserve input/result links and allow shared undo with the GUI |
| Reviewable scientific changes | Project graph and analysis snapshots | Show changed inputs, parameters, exclusions and impacted figures before accepting a recompute |

Origin already offers publication checks through Graph Publisher, automatic recalculation and operation-oriented reports. The community also has AI bridges. These capabilities are baseline comparison points when validating the proposals above. [Graph Publisher][publisher], [Recalculation][repetition], [Origin MCP][origin-mcp]

## Follow-up validation

Select representative public or synthetic datasets for each accepted work package. Pin reference outputs, model definitions and licenses. Test the latest Origin workflow on the same fixtures, then implement Graphy against independently checked expected values. Archive the precise version, settings and known exceptions with each comparison.

Current source observations should be revisited after implementation. The older interoperability ADR's claim of complete folder-import fidelity exceeds the inspected CSV/manifest importer. Likewise, help text and gallery names overstate several delivered workflows. Track these as documentation and product acceptance gaps when those features are developed.

[release]: https://www.originlab.com/index.aspx?go=COMPANY%2FNEWSANDEVENTS%2FPRESSROOM&pid=5497
[highlights]: https://www.originlab.com/Newst
[versions]: https://www.originlab.com/whatsnew
[comparison]: https://www.originlab.com/productcomparison
[docs-index]: https://docs.originlab.com/
[org]: https://github.com/orgs/originlab/repositories
[python-samples]: https://github.com/originlab/Python-Samples
[apps]: https://github.com/originlab/Apps
[templates]: https://github.com/originlab/Templates
[originpro-repo]: https://github.com/originlab/originpro
[imports]: https://docs.originlab.com/user-guide/import-data/
[graphing]: https://docs.originlab.com/user-guide/graphing/
[customizing]: https://docs.originlab.com/user-guide/customizing-graphs/
[publishing]: https://docs.originlab.com/user-guide/publishing-and-export/
[repetition]: https://docs.originlab.com/user-guide/handling-repetitive-tasks/
[analysis]: https://docs.originlab.com/user-guide/data-analysis/
[statistics]: https://www.originlab.com/index.aspx?go=Products/Origin/Statistics
[peaks]: https://www.originlab.com/index.aspx?go=Products/Origin/DataAnalysis/PeakAnalysis
[peak-help]: https://docs.originlab.com/origin-help/peakanalyzer/
[signals]: https://www.originlab.com/index.aspx?go=Products/Origin/DataAnalysis/SignalProcessing
[timeseries]: https://www.originlab.com/fileExchange/details.aspx?fid=1016
[mixed]: https://www.originlab.com/fileExchange/details.aspx?fid=567
[image]: https://www.originlab.com/index.aspx?go=Products/Origin/DataAnalysis/ImageProcessing
[data-processing]: https://www.originlab.com/index.aspx?go=Products/Origin/DataAnalysis/DataManipulation
[worksheet]: https://docs.originlab.com/labtalk/guide/worksheet-data-manipulation/
[python]: https://docs.originlab.com/python/run-python-in-origin/
[com]: https://docs.originlab.com/com/
[publisher]: https://www.originlab.com/FileExchange/details.aspx?fid=469&v=0
[batch-sample]: https://github.com/originlab/Python-Samples/blob/9d2907866a74c7791b4ad63c6de512ab5793ed1e/5.%20Analysis/Batch%20Fitting%20Multiple%20Data%20Files.py
[sequential-sample]: https://github.com/originlab/Python-Samples/blob/9d2907866a74c7791b4ad63c6de512ab5793ed1e/5.%20Analysis/Sequential%20Fit%20Multiple%20Files.py
[axis-sample]: https://github.com/originlab/Python-Samples/blob/9d2907866a74c7791b4ad63c6de512ab5793ed1e/4.%20Graphing/Custom%20Linked%20Axis.py
[marker-sample]: https://github.com/originlab/Python-Samples/blob/9d2907866a74c7791b4ad63c6de512ab5793ed1e/4.%20Graphing/Plot%20Symbols%20Indexed%20by%20Column%20Values.py
[netcdf-sample]: https://github.com/originlab/Python-Samples/blob/9d2907866a74c7791b4ad63c6de512ab5793ed1e/3.%20Matrix/Import%20NetCDF%20with%20Partial%20Settings.py
[liborigin]: https://github.com/SciDAVis/liborigin/blob/master/README
[liborigin-license]: https://github.com/SciDAVis/liborigin/blob/master/COPYING
[ropj]: https://github.com/cran/Ropj/blob/master/DESCRIPTION
[origin-mcp]: https://github.com/Ge-Shun/origin-mcp
[editaplot]: https://github.com/hang-jin/editaplot
