# Graphy quality gates

Run from the repository root on Windows with .NET 10 SDK and PowerShell 7.

```powershell
./Test/Run-Tests.ps1 -CultureMatrix -Coverage
./Test/Run-Tests.ps1 -Suite Arch
./Test/Run-Tests.ps1 -Suite Perf
```

The runner builds the entire solution in Release with nullable enabled, analyzers enabled and warnings as errors. It runs suites sequentially, continues collecting failures, and exits 1 if any suite fails. A build failure stops execution immediately. Reports use a unique directory under Test/TestResults for each run. Coverage uses the existing Coverlet collectors in Arch and Unit, and missing coverage reports fail the gate. All suites produce TRX reports.

| Suite | Modules and contracts |
| --- | --- |
| Arch | WPF isolation, foundational dependency allowlists, production project registration, dependency cycles |
| Unit | Core commands, audit, data buffers, expressions, numerical analysis, plot series, render scene, storage and migrations, import/export, API, CLI, COM, scripting and plugins |
| Unit/Integration | All eight worksheet plot kinds through API, analysis, persistence, linked columns, undo/redo and repeated crash-recovery snapshots |
| Ui | View models, menus, theme, shell markup, worksheet editing, navigation, recovery and figure actions |
| Locale | Parsing, hashes and audit under regional settings including Arabic and Persian |
| Perf | Large columns, decimation, markers, text, storage and analytical timing budgets |

The culture matrix reruns the complete Unit assembly under de-DE, fr-FR, tr-TR, ja-JP, fa-IR and ar-SA. Each run has its own TRX report. Timing tests run without coverage instrumentation even when coverage is requested, to preserve meaningful timing budgets.

CI invokes this runner on x64 and uploads reports even after test failures. ARM64 has a build gate. The portable workflow builds release archives separately.

Passing these checks verifies their asserted contracts. Hardware-specific ODBC drivers, native ARM64 execution, accessibility with assistive technology and installer testing on clean Windows machines require dedicated environments. UI tests primarily exercise view models and markup. Coverage reports expose untested code and have no artificial percentage threshold.

The 10,000-label render gate has a 15 ms Release budget and has shown intermittent failures on development hardware. Preserve this limit and investigate failures using the recorded reports.

The renderer now batches compatible vector labels. The gate checks five warmed frames and fewer than 256 managed bytes per frame. See [dense text rendering](../docs/dev/text-rendering.md) for eligibility, invalidation and correctness checks.

Verification on 2026-11-30 completed a Release build with zero warnings and errors, passed all 907 primary cases and all 4,620 culture-matrix cases, and generated Arch and Unit coverage reports. An earlier run exposed a CSV watcher file-release race, now covered by an exclusive-open assertion on reload completion. Earlier runs also exceeded the label-render budget, so a single green run does not establish stable timing across hardware.
