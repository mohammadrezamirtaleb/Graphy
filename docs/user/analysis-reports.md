# Structured analysis reports

Calculate a preview in Analysis Studio, then **Save result**. Previews do not mutate
project state. Saved results participate in Undo/Redo, retain the operation,
parameters, input IDs/versions, SHA-256 input hash, app version, and creation time.
Save the project to retain results. Reopening it restores recipes and result vectors.

Changing source data marks a result stale. Recalculate updates it explicitly; lock
freezes the snapshot. The studio displays assumptions and provenance beside scalar
metrics. Automatic dependency scheduling and a dependency-graph viewer are not yet
part of this increment.

**Output to worksheet** creates a separate paired X/Result worksheet in one command.
This preserves alignment after omitted fit pairs. **Export report** supports
Markdown, standalone HTML, PDF, and DOCX. Exports include scalar tables and provenance
notes; paired numeric outputs are published separately. Stale exports are labeled.
All exported numbers use invariant formatting, and text is escaped for its format.

The primary (Y) and comparison (X) selectors are independent. Changing operations
resets smoothing to a five-row window and histogram/null-mean parameters to zero.
Editing configuration invalidates the current preview and detaches saved-result
actions until you calculate again or explicitly select a saved result. The
configuration panel scrolls on shorter windows. Dropdowns support keyboard focus,
selection, and editable text using the studio palette.
