# Save editable axis breaks

Axis breaks added through the graph controls or `PlotforgeSession.AddAxisBreak` now survive saving and reopening a project. This works with compressed `.pfp` files and folder projects.

Graphy preserves the underlying scale, the omitted interval, break position, gap width, style, enabled state and scale inversion. The restored axis and its scale share the same break object. Removing a restored break through the API participates in the usual undo and redo history.

Axis break persistence was introduced in schema 4. Current saves use schema 6; existing projects from schemas 1 through 5 migrate automatically when opened. Earlier Graphy versions cannot open newer project schemas. Keep an original copy if an older version must remain usable.

Arbitrary delegate axis links and unsupported advanced series configurations still report a save error rather than silently dropping their settings. Continuous scatter color mappings and multidimensional scatter color/size mappings are supported since schema 5; expression-based axis links are supported since schema 6.
