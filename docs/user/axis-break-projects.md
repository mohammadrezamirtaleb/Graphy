# Save editable axis breaks

Axis breaks added through the graph controls or `PlotforgeSession.AddAxisBreak` now survive saving and reopening a project. This works with compressed `.pfp` files and folder projects.

Graphy preserves the underlying scale, the omitted interval, break position, gap width, style, enabled state and scale inversion. The restored axis and its scale share the same break object. Removing a restored break through the API participates in the usual undo and redo history.

Projects saved by this version use schema 4. Existing schema 1, 2 and 3 projects migrate automatically when opened. Earlier Graphy versions cannot open schema 4 projects. Keep an original copy if an older version must remain usable.

This update concerns axis breaks. Formula axis links and unsupported advanced series configurations still report a save error rather than silently dropping their settings.
