# OriginPro desktop audit

Reviewed OriginPro 2025b on Windows on November 14, 2026. The desktop inspection used an untitled workbook and the built-in example previously used to inspect Plot Details. Menu entries and dialog settings were inspected. Numerical results, connector authentication, export fidelity and batch execution were outside the checks performed here.

| Workflow | Observed in OriginPro | Graphy implementation target |
| --- | --- | --- |
| Data | File and database connectors, re-import, import all connected sources and separate file import | Extend CSV, Excel and ODBC snapshots with saved source mappings, preview of schema changes, explicit refresh and undo |
| Worksheet | Range and worksheet sorting, queries, duplicate handling, reduction by groups and conditional formatting | Start with stable whole-row sorting and filters. Test mixed types, missing values, masks and linked plots |
| Restructure | Join by column or label, append, stack, unstack, pivot, split and transpose | Preview keys, unmatched rows and duplicate matches before producing a separate output worksheet |
| Plot editing | Object Manager shows layers and series. Plot Details exposes individual and group styles, fill, outlines, labels and error bars | Extend the Figure elements picker and Inspector with quick style controls, an explicit source-data jump and multi-selection edits |
| Fitting | Fitting menu lists linear, polynomial, nonlinear, exponential, peak and sigmoidal fits, comparison and ranking. NLFit exposes function and data selection, initialization, parameters, bounds and residual views | Expose validated model families first. Show the fitted curve, residuals, excluded rows, convergence and parameter bounds together |
| Statistics | Descriptive statistics, hypothesis tests, regression, ANOVA, survival, multivariate analysis, power, quality, time series and ROC categories. Stats Advisor triggered an update prompt, so its workflow was not tested | Group implemented analyses around user questions. Validate input assumptions, report effect sizes and preserve analysis settings |
| Batch and templates | Batch Processing accepts the active template or a template file, input files, data and result sheets and an output summary | Replay a saved Graphy analysis across mapped files. Preview mapping and record success or failure per file. Commit successful results as an undoable operation |
| Automation | Connectivity lists R, Rserve and Python consoles, examples and package controls | Use the existing Graphy session API as the replay boundary. Make recorded steps inspectable before execution |

OriginLab's documentation supplements the desktop inspection for [graph editing](https://docs.originlab.com/user-guide/customizing-graphs/), [analysis templates and recalculation](https://docs.originlab.com/user-guide/handling-repetitive-tasks/), and [Peak Analyzer](https://docs.originlab.com/origin-help/peakanalyzer/). Peak Analyzer, 3D rendering quality and specialized analysis results still need dedicated sample-based review.

## Delivery order

1. **Worksheet preparation and source refresh.** Preserve original measurements, expose schema and row changes before committing, and verify that undo restores the previous state.
2. **Fit workspace.** Start with Gaussian and linear fits already exposed in Analysis Studio. Add a side-by-side data and residual view, then extend to bounded nonlinear fits and model comparison after numerical reference tests.
3. **Batch replay.** Start with one saved analysis across a group of CSV files. Store input mappings and report one outcome per file, including failures.
4. **Research History and figure preflight.** From a plotted series, jump to the source worksheet and saved analysis. Compare source revisions and analysis results before recomputing. Check units, label clipping and final output size before exporting.
