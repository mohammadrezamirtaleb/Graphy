# Agent Operating Rules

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
