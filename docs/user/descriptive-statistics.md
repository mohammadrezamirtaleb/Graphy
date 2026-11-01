# Descriptive statistics

Open **Analysis → Analysis Studio** (Ctrl+Shift+A), choose a Y column, select
Descriptive statistics, and calculate a preview. Save result records the report
through the project command stream. Missing NaNs and masked observations are omitted;
infinities are rejected. Sample SD/variance use N−1; quartiles use type-7 interpolation.

The standalone API is `DescriptiveStatistics.Summarize(values)`. Histogram bin count
0 uses Freedman–Diaconis with a Sturges fallback; the final bin includes its right
endpoint. Constant data receives a nonzero-width bin interval.
