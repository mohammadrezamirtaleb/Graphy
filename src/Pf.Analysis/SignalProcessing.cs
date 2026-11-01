using System.Numerics;

namespace Pf.Analysis;

/// <summary>Deterministic signal kernels. Coordinate operations require finite, strictly increasing x.</summary>
public static class SignalProcessing
{
    /// <summary>Centered moving average, truncated at edges, omitting missing NaNs.</summary>
    public static double[] MovingAverage(ReadOnlySpan<double> values, int window)
    {
        if (window < 1 || window % 2 == 0) throw new ArgumentOutOfRangeException(nameof(window), "Use a positive odd window.");
        var result = new double[values.Length];
        double sum = 0;
        int count = 0, left = 0, right = 0;
        for (int i = 0; i < values.Length; i++)
        {
            int targetRight = (int)Math.Min(values.Length, (long)i + window / 2 + 1);
            while (right < targetRight)
            {
                double value = values[right++];
                if (double.IsInfinity(value)) throw new ArgumentException("Infinite values are invalid.", nameof(values));
                if (!double.IsNaN(value)) { sum += value; count++; }
            }
            int targetLeft = Math.Max(0, i - window / 2);
            while (left < targetLeft)
            {
                double value = values[left++];
                if (!double.IsNaN(value)) { sum -= value; count--; }
            }
            result[i] = count == 0 ? double.NaN : sum / count;
        }
        return result;
    }

    /// <summary>Centered running median with truncated edges and omitted NaNs.</summary>
    public static double[] MedianFilter(ReadOnlySpan<double> values, int window)
    {
        if (window < 1 || window % 2 == 0 || window > 10001) throw new ArgumentOutOfRangeException(nameof(window));
        var result = new double[values.Length];
        var buffer = new double[Math.Min(window, values.Length)];
        for (int i = 0; i < values.Length; i++)
        {
            int count = 0;
            for (int j = Math.Max(0, i - window / 2); j < Math.Min(values.Length, (long)i + window / 2 + 1); j++)
            {
                if (double.IsInfinity(values[j])) throw new ArgumentException("Infinite values are invalid.", nameof(values));
                if (!double.IsNaN(values[j])) buffer[count++] = values[j];
            }
            Array.Sort(buffer, 0, count);
            result[i] = count == 0 ? double.NaN : count % 2 == 1 ? buffer[count / 2] :
                buffer[count / 2 - 1] / 2 + buffer[count / 2] / 2;
        }
        return result;
    }

    /// <summary>Three-point differentiation on a nonuniform grid, including one-sided endpoints.</summary>
    public static double[] Differentiate(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        ValidateCoordinates(x, y);
        var result = new double[x.Length];
        if (x.Length == 2) { Array.Fill(result, (y[1] - y[0]) / (x[1] - x[0])); return result; }
        for (int i = 0; i < x.Length; i++)
        {
            int a = Math.Clamp(i - 1, 0, x.Length - 3), b = a + 1, c = a + 2;
            result[i] = y[a] * (2 * x[i] - x[b] - x[c]) / ((x[a] - x[b]) * (x[a] - x[c]))
                + y[b] * (2 * x[i] - x[a] - x[c]) / ((x[b] - x[a]) * (x[b] - x[c]))
                + y[c] * (2 * x[i] - x[a] - x[b]) / ((x[c] - x[a]) * (x[c] - x[b]));
        }
        return result;
    }

    /// <summary>Cumulative trapezoidal integration with a zero initial integral.</summary>
    public static double[] Integrate(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        ValidateCoordinates(x, y);
        var result = new double[x.Length];
        for (int i = 1; i < x.Length; i++) result[i] = result[i - 1] + (x[i] - x[i - 1]) * (y[i] / 2 + y[i - 1] / 2);
        return result;
    }

    /// <summary>Linear interpolation without extrapolation; outside queries return NaN.</summary>
    public static double[] Interpolate(ReadOnlySpan<double> x, ReadOnlySpan<double> y, ReadOnlySpan<double> queries)
    {
        ValidateCoordinates(x, y);
        var result = new double[queries.Length];
        for (int i = 0; i < queries.Length; i++)
        {
            double value = queries[i];
            if (!double.IsFinite(value) || value < x[0] || value > x[^1]) { result[i] = double.NaN; continue; }
            int lo = 0, hi = x.Length - 1;
            while (hi - lo > 1) { int mid = lo + (hi - lo) / 2; if (x[mid] <= value) lo = mid; else hi = mid; }
            result[i] = y[lo] + (value - x[lo]) / (x[hi] - x[lo]) * (y[hi] - y[lo]);
        }
        return result;
    }

    /// <summary>Direct full discrete convolution.</summary>
    public static double[] Convolve(ReadOnlySpan<double> first, ReadOnlySpan<double> second)
    {
        if (first.IsEmpty || second.IsEmpty) return [];
        var result = new double[checked(first.Length + second.Length - 1)];
        for (int i = 0; i < first.Length; i++)
            for (int j = 0; j < second.Length; j++) result[i + j] += first[i] * second[j];
        return result;
    }

    /// <summary>In-place radix-2 FFT; inverse applies the 1/N normalization.</summary>
    public static void FourierTransform(Span<Complex> data, bool inverse = false)
    {
        int n = data.Length;
        if (n < 1 || (n & (n - 1)) != 0) throw new ArgumentException("FFT length must be a positive power of two.", nameof(data));
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            while ((j & bit) != 0) { j ^= bit; bit >>= 1; }
            j ^= bit;
            if (i < j) (data[i], data[j]) = (data[j], data[i]);
        }
        for (int length = 2; length <= n; length *= 2)
        {
            var root = Complex.FromPolarCoordinates(1, (inverse ? 2 : -2) * Math.PI / length);
            for (int start = 0; start < n; start += length)
            {
                var weight = Complex.One;
                for (int j = 0; j < length / 2; j++)
                {
                    var a = data[start + j];
                    var b = weight * data[start + j + length / 2];
                    data[start + j] = a + b; data[start + j + length / 2] = a - b;
                    weight *= root;
                }
            }
            if (length == n) break;
        }
        if (inverse) for (int i = 0; i < n; i++) data[i] /= n;
    }

    /// <summary>Finds strict local maxima above a height threshold, excluding endpoints.</summary>
    public static int[] FindPeaks(ReadOnlySpan<double> values, double minimumHeight = double.NegativeInfinity)
    {
        var result = new List<int>();
        for (int i = 1; i < values.Length - 1; i++)
            if (values[i] >= minimumHeight && values[i] > values[i - 1] && values[i] > values[i + 1]) result.Add(i);
        return result.ToArray();
    }

    private static void ValidateCoordinates(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        if (x.Length != y.Length || x.Length < 2) throw new ArgumentException("At least two paired observations are required.", nameof(x));
        for (int i = 0; i < x.Length; i++)
            if (!double.IsFinite(x[i]) || !double.IsFinite(y[i]) || (i > 0 && x[i] <= x[i - 1]))
                throw new ArgumentException("Use finite data with strictly increasing x coordinates.", nameof(x));
    }
}
