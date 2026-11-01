# Hypothesis tests

Analysis Studio offers one-sample t, paired t, Welch independent t, and Pearson
correlation. Select Y as the primary sample and X as the comparison sample where
needed. Enter the null mean for a one-sample test. Reports include an effect size.

`HypothesisTests.OneWayAnova(groups)` and pooled-variance t-tests are also available
to API clients. P-values are two-sided for t/correlation tests and upper-tail for
ANOVA. Tests reject constant or insufficient samples. Pairwise missing observations
are omitted together; independent samples omit their missing values separately.

Check independence, pairing, and distribution assumptions before interpretation.
These operations do not implement multifactor ANOVA, post-hoc comparisons, or
significance annotations. Their delivery remains tracked in Phase 4.

Reference: https://www.itl.nist.gov/div898/handbook/eda/section3/eda353.htm
