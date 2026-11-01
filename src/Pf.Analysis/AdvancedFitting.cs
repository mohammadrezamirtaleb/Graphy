namespace Pf.Analysis;

/// <summary>A dataset whose local model parameters map to shared global parameter indices.</summary>
public sealed record GlobalFitDataset(ReadOnlyMemory<double> X, ReadOnlyMemory<double> Y, FitFunction Model, IReadOnlyList<int> ParameterMap);

/// <summary>Weighted fit with an explicit weighted residual chi-squared objective.</summary>
public sealed record WeightedFitResult(FitResult Fit, double ChiSquared);

/// <summary>Deming regression estimates and the adjusted coordinates on the fitted line.</summary>
public sealed record OrthogonalLineFit(double Intercept, double Slope, ReadOnlyMemory<double> AdjustedX, ReadOnlyMemory<double> AdjustedY, double Objective);

public static partial class CurveFitting
{
    /// <summary>Fits multiple datasets jointly. Repeated global indices share parameters; output vectors are concatenated in dataset order.</summary>
    public static FitResult Global(IReadOnlyList<GlobalFitDataset> datasets, ReadOnlySpan<double> initial,
        ReadOnlySpan<double> lowerBounds = default, ReadOnlySpan<double> upperBounds = default, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(datasets);
        if (datasets.Count == 0) throw new ArgumentException("At least one dataset is required.", nameof(datasets));
        int length = 0, parameterCount = initial.Length;
        foreach (var dataset in datasets)
        {
            ArgumentNullException.ThrowIfNull(dataset.Model);
            if (dataset.X.Length != dataset.Y.Length || dataset.ParameterMap.Count is < 1 or > 64 || dataset.Y.IsEmpty ||
                dataset.ParameterMap.Any(index => index < 0 || index >= parameterCount))
                throw new ArgumentException("Each dataset needs paired observations and valid local-to-global parameter indices.", nameof(datasets));
            length = checked(length + dataset.Y.Length);
        }
        var rowIndices = new double[length]; var originalX = new double[length]; var y = new double[length]; var groupIndices = new int[length];
        int offset = 0;
        for (int group = 0; group < datasets.Count; group++)
        {
            var dataset = datasets[group];
            for (int i = 0; i < dataset.Y.Length; i++)
            {
                rowIndices[offset] = offset; originalX[offset] = dataset.X.Span[i]; y[offset] = dataset.Y.Span[i]; groupIndices[offset++] = group;
            }
        }
        FitFunction model = (row, p) =>
        {
            int index = (int)row;
            var dataset = datasets[groupIndices[index]];
            Span<double> local = stackalloc double[dataset.ParameterMap.Count];
            for (int j = 0; j < local.Length; j++) local[j] = p[dataset.ParameterMap[j]];
            return dataset.Model(originalX[index], local);
        };
        return Nonlinear(rowIndices, y, model, initial, lowerBounds, upperBounds, cancellationToken: cancellationToken);
    }

    /// <summary>Nonlinear least squares with positive per-observation relative sigma. Parameter errors scale by reduced weighted chi-squared.</summary>
    public static WeightedFitResult Weighted(ReadOnlySpan<double> x, ReadOnlySpan<double> y, ReadOnlySpan<double> sigma,
        FitFunction model, ReadOnlySpan<double> initial, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (sigma.Length != y.Length || x.Length != y.Length) throw new ArgumentException("X, Y, and sigma lengths must match.", nameof(sigma));
        var originalX = x.ToArray(); var scales = sigma.ToArray();
        var index = new double[x.Length]; var weightedY = new double[y.Length];
        for (int i = 0; i < y.Length; i++)
        {
            if (!double.IsFinite(scales[i]) || scales[i] <= 0) throw new ArgumentException("Every sigma must be finite and positive.", nameof(sigma));
            index[i] = i; weightedY[i] = y[i] / scales[i];
        }
        FitFunction weightedModel = (row, p) => model(originalX[(int)row], p) / scales[(int)row];
        var weighted = Nonlinear(index, weightedY, weightedModel, initial, cancellationToken: cancellationToken);
        var fit = BuildResult(x, y, model, weighted.Parameters.ToArray(), weighted.Iterations, weighted.Converged)
            with { StandardErrors = weighted.StandardErrors };
        return new(fit, weighted.SumSquaredError);
    }

    /// <summary>Closed-form orthogonal line regression with constant positive X/Y error standard deviations (Deming regression).</summary>
    public static OrthogonalLineFit OrthogonalLine(ReadOnlySpan<double> x, ReadOnlySpan<double> y, double sigmaX = 1, double sigmaY = 1)
    {
        Validate(x, y, 2);
        if (!double.IsFinite(sigmaX) || !double.IsFinite(sigmaY) || sigmaX <= 0 || sigmaY <= 0)
            throw new ArgumentException("Error standard deviations must be finite and positive.", nameof(sigmaX));
        double mx = 0, my = 0, xx = 0, yy = 0, xy = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double dx = x[i] - mx, dy = y[i] - my;
            mx += dx / (i + 1); my += dy / (i + 1);
            xx += dx * (x[i] - mx); yy += dy * (y[i] - my); xy += dx * (y[i] - my);
        }
        if (xx <= 0 || yy <= 0 || xy == 0) throw new ArgumentException("A finite, identifiable nonvertical line is required.", nameof(x));
        double delta = Math.Pow(sigmaY / sigmaX, 2), difference = yy - delta * xx;
        double root = Math.Sqrt(difference * difference + 4 * delta * xy * xy);
        double slope = difference >= 0 ? (difference + root) / (2 * xy) : 2 * delta * xy / (root - difference);
        double intercept = my - slope * mx, objective = 0;
        var adjustedX = new double[x.Length]; var adjustedY = new double[x.Length];
        for (int i = 0; i < x.Length; i++)
        {
            adjustedX[i] = (delta * x[i] + slope * (y[i] - intercept)) / (delta + slope * slope);
            adjustedY[i] = intercept + slope * adjustedX[i];
            objective += Math.Pow((x[i] - adjustedX[i]) / sigmaX, 2) + Math.Pow((y[i] - adjustedY[i]) / sigmaY, 2);
        }
        return new(intercept, slope, adjustedX, adjustedY, objective);
    }
}
