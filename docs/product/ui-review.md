# Graphy interface review

Scope: desktop shell, Start, worksheet, figure workspace, inspector, analysis and
Smart Formula flows; shared styles across plot setup, customization, layout and
tour dialogs. Findings are heuristic and functional checks, not a usability study.

## Changes delivered

- Compact Start content so primary actions and sample entry points fit a 720×430
  content area; reduce oversized introductory copy and redundant labels.
- Move pane labels to the top, reduce header height and move noisy explorer object
  types into tooltips. Long object names truncate instead of expanding the tree.
- Give the figure workspace a first-action empty state and hide its tools until
  a graph exists. Scientific axes, legends and export styling remain graph data.
- Make worksheet custom drawing and cell editing follow the gray/orange theme.
  Resolve brushes once per render; reuse pens until palette brushes change.
  Display doubles at eight significant digits while retaining full-precision editing
  and copying; regression checks verify the underlying values and editor content.
- In Analysis Studio, show relevant parameters/comparison inputs only; contextual
  help replaces generic rules. Show preview guidance until results exist and hide
  idle cancellation/result actions. Label saved-result selection explicitly.
- Preserve a configured parameter when changing source columns; keep Smart Formula
  source/destination selections independent. Explicit X/Y starter designations
  make initial analysis selection predictable.
- Retain the existing inspector guidance, two-column editing and search affordance.

## Validation and remaining work

Regression checks cover compact Start layout, dynamic worksheet pixels, independent
selectors, parameter persistence, navigation and inspector selection transitions.
Manual review uses a separate preview build to avoid locking build outputs.

The supplied narrow gray/black/light crop does not identify a particular control.
No causal claim is made about its black strip without reproduction. Follow-up
coverage remains for floating/auto-hide docking, high DPI and keyboard traversal
of every legacy dialog; importer progress/error recovery; distinguishing starter
data from user data; and end-user testing of complete import-to-export tasks.
The previously reported 10,000-label rendering budget remains an open performance
issue, outside this UI refinement.

Validation: 736 unit, 22 locale and 2 architecture tests passed in the solution
run; final UI verification covers 50 tests. The performance suite was excluded
from this visual pass; the previously recorded failure is not treated as resolved.
