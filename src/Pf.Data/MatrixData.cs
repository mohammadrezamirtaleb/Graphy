using System;
using System.Globalization;
using Pf.Core;

namespace Pf.Data;

/// <summary>
/// High-performance contiguous 2D numeric matrix for heatmaps, gridded surfaces, and image data.
/// </summary>
public sealed class MatrixData : ProjectObject
{
    private readonly double[] _data;
    private readonly int _rows;
    private readonly int _cols;

    public int RowCount => _rows;
    public int ColumnCount => _cols;
    public double XMin { get; set; }
    public double XMax { get; set; }
    public double YMin { get; set; }
    public double YMax { get; set; }

    public double StepX => _cols > 1 ? (XMax - XMin) / (_cols - 1) : 1.0;
    public double StepY => _rows > 1 ? (YMax - YMin) / (_rows - 1) : 1.0;

    public MatrixData(string name, int rows, int cols, double xMin = 0.0, double xMax = 1.0, double yMin = 0.0, double yMax = 1.0)
        : base(name)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cols);

        _rows = rows;
        _cols = cols;
        _data = new double[rows * cols];
        XMin = xMin;
        XMax = xMax;
        YMin = yMin;
        YMax = yMax;
    }

    public double this[int row, int col]
    {
        get
        {
            if ((uint)row >= (uint)_rows || (uint)col >= (uint)_cols)
            {
                throw new ArgumentOutOfRangeException(nameof(row), "Index was outside the bounds of the matrix.");
            }
            return _data[row * _cols + col];
        }
        set
        {
            if ((uint)row >= (uint)_rows || (uint)col >= (uint)_cols)
            {
                throw new ArgumentOutOfRangeException(nameof(row), "Index was outside the bounds of the matrix.");
            }
            _data[row * _cols + col] = value;
            Touch();
        }
    }

    public ReadOnlySpan<double> AsReadOnlySpan() => _data;
    public Span<double> AsSpan() => _data;

    public double GetX(int col) => XMin + col * StepX;
    public double GetY(int row) => YMin + row * StepY;

    public (double Min, double Max) GetZRange()
    {
        double min = double.MaxValue;
        double max = double.MinValue;
        for (int i = 0; i < _data.Length; i++)
        {
            double v = _data[i];
            if (double.IsFinite(v))
            {
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }
        }
        if (min > max) return (0.0, 1.0);
        return (min, max);
    }

    /// <summary>
    /// Bilinear interpolation of Z at continuous (x, y) coordinates.
    /// </summary>
    public double Interpolate(double x, double y)
    {
        if (x < XMin || x > XMax || y < YMin || y > YMax) return double.NaN;

        double normC = (x - XMin) / (XMax - XMin) * (_cols - 1);
        double normR = (y - YMin) / (YMax - YMin) * (_rows - 1);

        int c0 = Math.Clamp((int)Math.Floor(normC), 0, _cols - 2);
        int r0 = Math.Clamp((int)Math.Floor(normR), 0, _rows - 2);
        int c1 = c0 + 1;
        int r1 = r0 + 1;

        double fracC = normC - c0;
        double fracR = normR - r0;

        double z00 = this[r0, c0];
        double z10 = this[r0, c1];
        double z01 = this[r1, c0];
        double z11 = this[r1, c1];

        double zTop = z00 * (1 - fracC) + z10 * fracC;
        double zBottom = z01 * (1 - fracC) + z11 * fracC;

        return zTop * (1 - fracR) + zBottom * fracR;
    }

    /// <summary>
    /// Extracts a 1D profile cut line between (x1, y1) and (x2, y2).
    /// </summary>
    public (double[] Distances, double[] Values) ExtractProfile(double x1, double y1, double x2, double y2, int sampleCount = 100)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleCount);

        double totalDist = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
        var distances = new double[sampleCount];
        var values = new double[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            double t = (double)i / (sampleCount - 1);
            double curX = x1 + t * (x2 - x1);
            double curY = y1 + t * (y2 - y1);

            distances[i] = t * totalDist;
            values[i] = Interpolate(curX, curY);
        }

        return (distances, values);
    }

    /// <summary>
    /// Grids scattered (X, Y, Z) data points into a regular 2D matrix using Inverse Distance Weighting (IDW).
    /// </summary>
    public static MatrixData FromXYZ(ReadOnlySpan<double> x, ReadOnlySpan<double> y, ReadOnlySpan<double> z, int rows, int cols, double power = 2.0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cols);

        int count = Math.Min(x.Length, Math.Min(y.Length, z.Length));
        if (count == 0) return new MatrixData("Gridded", rows, cols);

        double minX = double.MaxValue, maxX = double.MinValue;
        double minY = double.MaxValue, maxY = double.MinValue;

        for (int i = 0; i < count; i++)
        {
            if (double.IsFinite(x[i]) && double.IsFinite(y[i]))
            {
                minX = Math.Min(minX, x[i]);
                maxX = Math.Max(maxX, x[i]);
                minY = Math.Min(minY, y[i]);
                maxY = Math.Max(maxY, y[i]);
            }
        }

        if (minX >= maxX) { minX -= 1; maxX += 1; }
        if (minY >= maxY) { minY -= 1; maxY += 1; }

        var matrix = new MatrixData("Gridded", rows, cols, minX, maxX, minY, maxY);

        for (int r = 0; r < rows; r++)
        {
            double curY = matrix.GetY(r);
            for (int c = 0; c < cols; c++)
            {
                double curX = matrix.GetX(c);
                double weightSum = 0;
                double valSum = 0;
                bool exact = false;

                for (int i = 0; i < count; i++)
                {
                    double dx = curX - x[i];
                    double dy = curY - y[i];
                    double d2 = dx * dx + dy * dy;

                    if (d2 < 1e-12)
                    {
                        matrix[r, c] = z[i];
                        exact = true;
                        break;
                    }

                    double d = Math.Sqrt(d2);
                    double w = 1.0 / Math.Pow(d, power);
                    weightSum += w;
                    valSum += w * z[i];
                }

                if (!exact)
                {
                    matrix[r, c] = weightSum > 0 ? valSum / weightSum : 0.0;
                }
            }
        }

        return matrix;
    }
}
