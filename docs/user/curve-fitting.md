# Curve fitting

Analysis Studio offers centered linear regression and a Gaussian peak fit.
Choose paired numeric X/Y columns. Masked or missing fit pairs are omitted together.
Gaussian parameters are baseline, amplitude, center, and sigma. Sigma is positive;
FWHM is `2*sqrt(2*ln(2))*sigma`. Outputs retain the filtered X coordinates.

Reports include parameters, approximate standard errors, SSE, R²/adjusted R²,
AIC/BIC, iteration count, and an explicit convergence message. Nonconverged results
are provisional. Perfect fits have negative-infinite AIC/BIC under this Gaussian
residual-likelihood convention. No confidence/prediction bands are implied.

API clients can supply a `FitFunction` and initial parameters to
`CurveFitting.Nonlinear`, with optional strictly ordered box bounds and cancellation.
This implementation uses damped finite-difference Levenberg–Marquardt steps;
projected bounds are not a full trust-region constrained solver.

Initial models: Gaussian, Lorentzian, exponential, Hill, and adsorption. NIST Misra1a
is tested from both certified starts to at least six significant digits. The full
lower/average NIST suite and the planned 100+ model catalog are not yet complete.

Reference: https://www.itl.nist.gov/div898/strd/nls/data/LINKS/DATA/Misra1a.dat

`CurveFitting.Global` concatenates datasets and maps each local model parameter to
a shared global index. The regression suite fits 20 synthetic three-peak spectra
with shared centers/widths and separate amplitudes/baselines. This core API is not
yet a complete GUI global-fit workflow.

`CurveFitting.Weighted` uses positive relative per-point sigma and returns a
separately named weighted chi-squared objective. `OrthogonalLine` implements
constant-error-ratio Deming regression; it does not implement general nonlinear ODR.
Reference: https://www.itl.nist.gov/div898/software/dataplot/refman1/auxillar/demfit.htm
