# Descriptive statistics

Open **Analysis → Analysis Studio** (Ctrl+Shift+A), choose a Y column, select
Descriptive statistics, and calculate a preview. Save result records the report
through the project command stream. Missing NaNs and masked observations are omitted;
infinities are rejected. Sample SD/variance use N−1; quartiles use type-7 interpolation.

The standalone API is `DescriptiveStatistics.Summarize(values)`. Histogram bin count
0 uses Freedman–Diaconis with a Sturges fallback; the final bin includes its right
endpoint. Constant data receives a nonzero-width bin interval.

The studio also offers normal/exponential maximum-likelihood fits and the
Jarque–Bera normality test. Normal MLE sigma uses population variance. Exponential
fitting fixes location at zero and requires nonnegative observations with positive
mean. Information criteria compare fitted likelihoods, not proof of goodness of fit.
Jarque–Bera uses an asymptotic chi-squared(2) tail; its small-sample p-values can be
inaccurate and are labeled as asymptotic in the result.
