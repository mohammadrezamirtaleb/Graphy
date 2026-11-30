# Save scatter color and size mappings

Save Project now preserves continuous scatter color mappings and multidimensional scatter series with numeric color and size columns. Reopen the project to continue editing against its restored worksheet columns.

Saved settings include custom palette names and color stops, stop alpha, palette inversion, explicit scatter color limits and marker styling. Multidimensional scatter saves its size range, shape and opacity. Data remains linked to columns inside the project, so changing a source value changes the plotted mapping.

The API `PlotforgeSession.SetColormap` configures an ordinary scatter series through the shared undo history. These settings survive saving and reopening. Existing multidimensional scatter series can also be saved; this update does not add a desktop creation workflow for that series type.

Project schema 5 introduced these records. Current saves use schema 6, with automatic migration from schemas 1 through 5. Applications supporting only older schemas reject these new files. Keep an original copy when older applications are needed.

Categorical mappings and arbitrary subclasses of colormaps remain unsupported for saving. Source columns must belong to the saved project. A rejected save preserves the existing project file.
