namespace Pf.Analysis;

/// <summary>A scalar model evaluated without per-observation objects.</summary>
public delegate double FitFunction(double x, ReadOnlySpan<double> parameters);

/// <summary>Writes analytic derivatives for one observation into a caller-owned span.</summary>
public delegate void FitGradient(double x, ReadOnlySpan<double> parameters, Span<double> derivatives);

/// <summary>Least-squares estimates and diagnostics; standard errors use residual variance scaling.</summary>
public sealed record FitResult(ReadOnlyMemory<double> Parameters, ReadOnlyMemory<double> StandardErrors,
    ReadOnlyMemory<double> Predicted, ReadOnlyMemory<double> Residuals, double SumSquaredError,
    double RSquared, double AdjustedRSquared, double Aic, double Bic, int DegreesOfFreedom,
    int Iterations, bool Converged);

/// <summary>Centered linear regression and damped nonlinear least squares with box bounds.</summary>
public static partial class CurveFitting
{
    /// <summary>Fits y = intercept + slope*x with centered sums to avoid large-offset cancellation.</summary>
    public static FitResult Linear(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        Validate(x, y, 2);
        double mx = 0, my = 0, xx = 0, xy = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double dx = x[i] - mx, dy = y[i] - my;
            mx += dx / (i + 1); my += dy / (i + 1);
            xx += dx * (x[i] - mx); xy += dx * (y[i] - my);
        }
        if (xx <= 0) throw new ArgumentException("X must vary to estimate a slope.", nameof(x));
        double slope = xy / xx;
        double[] parameters = [my - slope * mx, slope];
        var result = BuildResult(x, y, static (value, p) => p[0] + p[1] * value, parameters, 1, true);
        double variance = result.SumSquaredError / result.DegreesOfFreedom;
        double[] errors = [Math.Sqrt(variance * (1.0 / x.Length + mx * mx / xx)), Math.Sqrt(variance / xx)];
        return result with { StandardErrors = errors };
    }

    /// <summary>Fits finite paired data using scaled Levenberg–Marquardt steps; optional bounds project each trial.</summary>
    public static FitResult Nonlinear(ReadOnlySpan<double> x, ReadOnlySpan<double> y, FitFunction model,
        ReadOnlySpan<double> initial, ReadOnlySpan<double> lowerBounds = default,
        ReadOnlySpan<double> upperBounds = default, int maximumIterations = 500,
        FitGradient? gradientFunction = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        Validate(x, y, initial.Length);
        if (initial.IsEmpty || initial.Length > 256) throw new ArgumentException("Use 1 to 256 parameters.", nameof(initial));
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumIterations, 1);
        int m = initial.Length;
        if ((!lowerBounds.IsEmpty && lowerBounds.Length != m) || (!upperBounds.IsEmpty && upperBounds.Length != m))
            throw new ArgumentException("Bounds must match the parameter count.", nameof(lowerBounds));
        var p = initial.ToArray();
        for (int j = 0; j < m; j++)
        {
            double low = lowerBounds.IsEmpty ? double.NegativeInfinity : lowerBounds[j];
            double high = upperBounds.IsEmpty ? double.PositiveInfinity : upperBounds[j];
            if (!double.IsFinite(p[j]) || double.IsNaN(low) || double.IsNaN(high) || low >= high || p[j] < low || p[j] > high)
                throw new ArgumentException("Initial parameters must be finite and inside strictly ordered bounds.", nameof(initial));
        }
        double error = Error(x, y, model, p), damping = 1e-3;
        if (!double.IsFinite(error)) throw new ArgumentException("The model is non-finite at the initial parameters.", nameof(initial));
        var hessian = new double[m * m]; var gradient = new double[m]; var derivatives = new double[m];
        bool converged = error == 0;
        int iteration = 0;
        for (; iteration < maximumIterations && !converged; iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            NormalEquations(x, y, model, p, hessian, gradient, derivatives, gradientFunction);
            var damped = (double[])hessian.Clone();
            for (int j = 0; j < m; j++) damped[j * m + j] += damping * Math.Max(hessian[j * m + j], 1e-24);
            var delta = Solve(damped, gradient);
            var trial = new double[m];
            double relativeStep = 0;
            for (int j = 0; j < m; j++)
            {
                trial[j] = Math.Clamp(p[j] + delta[j], lowerBounds.IsEmpty ? double.NegativeInfinity : lowerBounds[j],
                    upperBounds.IsEmpty ? double.PositiveInfinity : upperBounds[j]);
                relativeStep = Math.Max(relativeStep, Math.Abs(trial[j] - p[j]) / Math.Max(Math.Abs(p[j]), 1e-6));
            }
            double nextError = Error(x, y, model, trial);
            if (double.IsFinite(nextError) && nextError <= error)
            {
                double improvement = error - nextError;
                p = trial; error = nextError; damping = Math.Max(damping / 3, 1e-15);
                converged = error == 0 || (relativeStep < 1e-9 && improvement <= 1e-12 * Math.Max(1, error));
            }
            else damping *= 10;
            if (damping > 1e20) break;
        }
        var result = BuildResult(x, y, model, p, iteration, converged);
        NormalEquations(x, y, model, p, hessian, gradient, derivatives, gradientFunction);
        var standardErrors = new double[m];
        for (int j = 0; j < m; j++)
        {
            var unit = new double[m]; unit[j] = 1;
            try { standardErrors[j] = Math.Sqrt(Math.Max(0, Solve(hessian, unit)[j]) * error / result.DegreesOfFreedom); }
            catch (ArithmeticException) { standardErrors[j] = double.NaN; }
        }
        return result with { StandardErrors = standardErrors };
    }

    private static void NormalEquations(ReadOnlySpan<double> x, ReadOnlySpan<double> y, FitFunction model,
        double[] p, double[] hessian, double[] gradient, double[] derivatives, FitGradient? gradientFunction)
    {
        Array.Clear(hessian); Array.Clear(gradient);
        int m = p.Length;
        for (int i = 0; i < x.Length; i++)
        {
            double residual = y[i] - model(x[i], p);
            if (gradientFunction != null) gradientFunction(x[i], p, derivatives);
            else for (int j = 0; j < m; j++)
            {
                double value = p[j], step = 6e-6 * Math.Max(Math.Abs(value), 1e-3);
                p[j] = value + step; double plus = model(x[i], p);
                p[j] = value - step; double minus = model(x[i], p);
                p[j] = value; derivatives[j] = (plus - minus) / (2 * step);
            }
            for (int j = 0; j < m; j++)
            {
                if (derivatives[j] == 0) continue;
                gradient[j] += derivatives[j] * residual;
                for (int k = 0; k < m; k++) hessian[j * m + k] += derivatives[j] * derivatives[k];
            }
        }
    }

    private static double[] Solve(double[] coefficients, double[] right)
    {
        int n = right.Length;
        var a = (double[])coefficients.Clone(); var b = (double[])right.Clone();
        for (int k = 0; k < n; k++)
        {
            int pivot = k;
            for (int i = k + 1; i < n; i++) if (Math.Abs(a[i * n + k]) > Math.Abs(a[pivot * n + k])) pivot = i;
            if (!double.IsFinite(a[pivot * n + k]) || Math.Abs(a[pivot * n + k]) < 1e-280)
                throw new ArithmeticException("The fit is singular; choose identifiable parameters or different initial values.");
            for (int j = k; j < n; j++) (a[k * n + j], a[pivot * n + j]) = (a[pivot * n + j], a[k * n + j]);
            (b[k], b[pivot]) = (b[pivot], b[k]);
            for (int i = k + 1; i < n; i++)
            {
                double factor = a[i * n + k] / a[k * n + k];
                for (int j = k; j < n; j++) a[i * n + j] -= factor * a[k * n + j];
                b[i] -= factor * b[k];
            }
        }
        for (int i = n - 1; i >= 0; i--)
        {
            for (int j = i + 1; j < n; j++) b[i] -= a[i * n + j] * b[j];
            b[i] /= a[i * n + i];
        }
        return b;
    }

    private static FitResult BuildResult(ReadOnlySpan<double> x, ReadOnlySpan<double> y, FitFunction model, double[] p, int iterations, bool converged)
    {
        var predicted = new double[x.Length]; var residuals = new double[x.Length];
        double mean = 0;
        for (int i = 0; i < y.Length; i++) mean += (y[i] - mean) / (i + 1);
        double sse = 0, total = 0;
        for (int i = 0; i < x.Length; i++)
        {
            predicted[i] = model(x[i], p); residuals[i] = y[i] - predicted[i];
            sse += residuals[i] * residuals[i]; total += (y[i] - mean) * (y[i] - mean);
        }
        double r2 = total > 0 ? 1 - sse / total : double.NaN;
        double likelihood = x.Length * Math.Log(sse / x.Length);
        return new(p, new double[p.Length], predicted, residuals, sse, r2,
            1 - (1 - r2) * (x.Length - 1) / (x.Length - p.Length), likelihood + 2 * p.Length,
            likelihood + p.Length * Math.Log(x.Length), x.Length - p.Length, iterations, converged);
    }

    private static double Error(ReadOnlySpan<double> x, ReadOnlySpan<double> y, FitFunction model, double[] p)
    {
        double sum = 0;
        for (int i = 0; i < x.Length; i++) { double residual = y[i] - model(x[i], p); sum += residual * residual; }
        return sum;
    }

    private static void Validate(ReadOnlySpan<double> x, ReadOnlySpan<double> y, int parameters)
    {
        if (x.Length != y.Length || x.Length <= parameters) throw new ArgumentException("Use paired observations with positive residual degrees of freedom.", nameof(x));
        for (int i = 0; i < x.Length; i++)
            if (!double.IsFinite(x[i]) || !double.IsFinite(y[i])) throw new ArgumentException("Fit inputs must be finite.", nameof(x));
    }
}
