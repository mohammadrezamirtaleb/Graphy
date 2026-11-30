# Create and save worksheet plots

Open a worksheet with data in numeric double columns. Select one column for Y or select two columns for X and Y. Graphy uses the first and last selected numeric columns when the selection spans more than two. Without a selection, it uses worksheet X/Y designations where present. Plots without X use the row index. Histogram, Box Plot and Violin Plot use the Y column.

Choose Line, Scatter, Line + Symbol, Column, Bar, Histogram, Box Plot or Violin Plot from the Plot menu or gallery. Use Plot Setup to choose explicit columns and add multiple series. Use Undo to remove a graph or undo a series addition.

Use File → Save Project and reopen the project. Select its graph in Project Browser to edit it. Graph settings, layers, axis styles and bounds, axis breaks, ordinary and expression-based axis links, annotations and the supported series are stored in schema 7. Graphs reference the original worksheet columns inside the project. Graphy opens projects from schemas 1 through 6. Continuous scatter color mappings and multidimensional scatter color/size mappings also survive saving and reopening.

Save reports an error before writing if a graph contains unsupported settings, such as arbitrary delegate axis links, categorical scatter mappings or series types outside the supported set. Figure export is available from the Plot menu. See [saving editable axis breaks](axis-break-projects.md), [mapped scatter projects](mapped-scatter-projects.md) and [axis expressions](axis-expressions.md) for compatibility details.

## Edit an existing figure

Choose **Pointer** and click a plotted series, title, axis or legend. Graphy highlights the selection on the canvas and opens its properties in the Inspector. Double-click to start editing in the Inspector. The **Figure elements** picker also lists hidden series and lets you select objects in overlapping panels. Use **Reset View** to reset zoom.

Edit labels, visibility, styles and axis ranges in the Inspector. Histogram series also expose bin count and cumulative mode. Undo and redo work through the same history as worksheet changes. The selection outline is only drawn in the canvas view.
