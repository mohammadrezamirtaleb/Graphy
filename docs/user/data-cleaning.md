# Numeric data cleaning

Analysis Studio provides min–max normalization, sample-SD standardization, and
mean filling of missing values. Preview is non-destructive. Publish a saved result
to a separate worksheet to retain source data.

API clients can also use `DataTools.ConvertUnits(values, scale, offset)`,
`DetectOutliers` (Tukey IQR fences), `UniqueRows` (stable first-occurrence mask),
`ExtractRows` (aligned multi-column copies), and `GroupMeans` (numeric group keys).
Normalization rejects constant data. Missing NaNs remain missing unless an explicit
fill operation is selected. Unit conversion is affine; nonlinear conversions,
general table joins, and pivot/unpivot are not part of these initial kernels.

Use `PlotforgeSession.ExtractFiniteRows(source)` to publish finite, unmasked rows
from equally sized numeric double columns as a separate undoable workbook.
See [numeric batch workflows](batch-workflows.md) for pipeline configuration and execution.
