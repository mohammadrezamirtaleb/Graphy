# Graphy product direction and OriginPro comparison

See the [2026-11-30 OriginPro 2027 research](originpro-rnd-2026-11-30.md) for the updated source audit, feature gaps and TDD delivery sequence.

Reviewed 2026-11-01. Competitor features are documented capabilities, not an
independent performance comparison. Graphy findings refer to the repository and
current desktop surface; completed PLAN checkboxes do not establish product parity.

See the [OriginPro 2025b desktop audit](originpro-desktop-audit.md) for observed workflows and implementation priorities.

## Baseline

OriginPro supports constrained, weighted and global fitting, model ranking,
advanced peak analysis, multivariate statistics, survival analysis, wavelets and
STFT. These are baseline competitive capabilities, not unique Graphy proposals.
Sources: [Origin/OriginPro feature table](https://www.originlab.com/index.aspx?PID=1834&go=PRODUCTS)
and [Origin 2026b announcement](https://cloud.originlab.com/index.aspx?go=COMPANY%2FNEWSANDEVENTS%2FPRESSROOM&pid=5496).

| Area | Graphy evidence | Product gap / next acceptance gate |
|---|---|---|
| Scientific fitting | CurveFitting, AdvancedFitting, BioCurveFitting; linear/Gaussian desktop actions | Expose the broader engine through reviewed workflows; certify reference datasets and convergence diagnostics |
| Statistics | HypothesisTests, RankTests, SurvivalAnalysis, EngineeringStats | Verify breadth and edge cases; expose engine functions consistently through API and UI |
| Signal processing | SignalProcessing and Fourier/smoothing desktop actions | Expand validated filters/time-frequency tools; do not claim parity from FFT alone |
| Reproducibility | Commands, analysis recipes, provenance hashes, explicit stale/frozen results | Automatic dependency scheduling, visible lineage, portable replay and change comparison |
| Scientific figures | Plot/render/export layers and multi-panel editor | Verify exported vector fidelity, typography, accessibility and large-data budgets |
| Automation | API, scripting layers, local intent proposals | Validate usable desktop integration and explain all proposed mutations before applying |
| Interface | Graphy charcoal/lavender shared surfaces and rounded controls | Extend floating/auto-hide docking coverage and keyboard/DPI visual regression checks |

## Differentiators to build and validate

These are proposed Graphy experiences, not claims that OriginPro lacks every
underlying capability. They are not implemented by this visual redesign.

1. **Analysis branches.** Duplicate a recipe into independent scenarios; compare
   parameters, exclusions, metrics and residuals side by side. Acceptance: editing
   branch B never mutates A; each branch replays from source with matching hashes.
2. **Evidence map.** Navigate from a figure to its transformations, source revision
   and assumptions. Show downstream changes before recalculation. Acceptance:
   changed inputs identify every affected result, with atomic cancelable recompute.
3. **Figure preflight.** Check final-size text, clipped labels, color contrast,
   missing units, rasterized elements and export dimensions. Acceptance: fixture
   figures produce explainable findings and reversible fixes.
4. **Uncertainty workspace.** Propagate uncertainty and compare plausible models
   with residual checks and sensitivity views. Acceptance: certified synthetic
   references, reproducible seeds and clearly stated assumptions.
5. **Transparent analysis assistant.** Explain recommendations and generate an
   inspectable API recipe with preview, Undo and provenance. Acceptance: no hidden
   mutations; unsupported requests are explicit rather than fabricated results.

Priorities: reliable baseline and UI consistency first; evidence map and figure
preflight next; analysis branches and uncertainty workspace after those contracts
are stable. Measure task completion, errors, replay fidelity and actual latency,
not feature-count or unsupported claims of superiority.
