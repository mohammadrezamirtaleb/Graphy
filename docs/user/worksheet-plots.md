# Create and save worksheet plots

Open a worksheet with data in numeric double columns. Select one column for Y or select two columns for X and Y. Graphy uses the first and last selected numeric columns when the selection spans more than two. Without a selection, it uses worksheet X/Y designations where present. Plots without X use the row index. Histogram, Box Plot and Violin Plot use the Y column.

Choose Line, Scatter, Line + Symbol, Column, Bar, Histogram, Box Plot or Violin Plot from the Plot menu or gallery. Use Plot Setup to choose explicit columns and add multiple series. Use Undo to remove a graph or undo a series addition.

Use File → Save Project and reopen the project. Select its graph in Project Browser to edit it. Graph settings, layers, axis styles and bounds, ordinary axis links, annotations and the supported series are stored in schema 3. Graphs reference the original worksheet columns inside the project. Graphy opens schema 1 and 2 workbook projects.

Save reports an error before writing if a graph contains unsupported settings, such as formula axis links, axis breaks, advanced scatter colormaps or series types outside the supported set. Figure export is available from the Plot menu.
