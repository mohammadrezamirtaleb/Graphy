using System;
using System.Collections.Generic;
using System.Globalization;

namespace Pf.Plot;

public enum ScaleType
{
    Linear,
    Log10,
    Log2,
    Ln,
    Reciprocal,
    DateTime
}

public readonly record struct Tick(double Value, string Label, bool IsMajor);

public interface IScale
{
    ScaleType Type { get; }
    double Min { get; set; }
    double Max { get; set; }
    bool IsInverted { get; set; }
    double Transform(double dataValue);
    double InverseTransform(double normalizedValue);
    IReadOnlyList<Tick> GenerateMajorTicks(int targetCount);
    IReadOnlyList<Tick> GenerateMinorTicks(IReadOnlyList<Tick> majorTicks);
}

public abstract class ScaleBase : IScale
{
    public abstract ScaleType Type { get; }
    public double Min { get; set; }
    public double Max { get; set; }
    public bool IsInverted { get; set; }

    protected ScaleBase(double min, double max)
    {
        if (double.IsNaN(min) || double.IsInfinity(min)) min = 0.0;
        if (double.IsNaN(max) || double.IsInfinity(max)) max = 1.0;
        if (Math.Abs(max - min) < 1e-12) max = min + 1.0;

        Min = min;
        Max = max;
    }

    public abstract double Transform(double dataValue);
    public abstract double InverseTransform(double normalizedValue);
    public abstract IReadOnlyList<Tick> GenerateMajorTicks(int targetCount);
    public abstract IReadOnlyList<Tick> GenerateMinorTicks(IReadOnlyList<Tick> majorTicks);

    protected double ApplyInversion(double normalized) => IsInverted ? 1.0 - normalized : normalized;
    protected double RemoveInversion(double normalized) => IsInverted ? 1.0 - normalized : normalized;
}

public class LinearScale : ScaleBase
{
    public override ScaleType Type => ScaleType.Linear;

    public LinearScale(double min = 0.0, double max = 1.0) : base(min, max) { }

    public override double Transform(double dataValue)
    {
        double range = Max - Min;
        if (Math.Abs(range) < 1e-12) return ApplyInversion(0.0);
        double normalized = (dataValue - Min) / range;
        return ApplyInversion(normalized);
    }

    public override double InverseTransform(double normalizedValue)
    {
        double norm = RemoveInversion(normalizedValue);
        return Min + (norm * (Max - Min));
    }

    public override IReadOnlyList<Tick> GenerateMajorTicks(int targetCount)
    {
        int count = Math.Clamp(targetCount, 2, 50);
        double range = NiceNumber(Max - Min, false);
        double d = NiceNumber(range / (count - 1), true);
        double graphMin = Math.Floor(Min / d) * d;
        double graphMax = Math.Ceiling(Max / d) * d;

        var ticks = new List<Tick>();
        for (double v = graphMin; v <= graphMax + (0.5 * d); v += d)
        {
            if (v >= Min - (1e-9 * d) && v <= Max + (1e-9 * d))
            {
                // Round tiny floating precision artifacts
                double rounded = Math.Round(v, 10);
                ticks.Add(new Tick(rounded, rounded.ToString(CultureInfo.InvariantCulture), true));
            }
        }

        return ticks;
    }

    public override IReadOnlyList<Tick> GenerateMinorTicks(IReadOnlyList<Tick> majorTicks)
    {
        var minorTicks = new List<Tick>();
        if (majorTicks == null || majorTicks.Count < 2) return minorTicks;

        for (int i = 0; i < majorTicks.Count - 1; i++)
        {
            double start = majorTicks[i].Value;
            double end = majorTicks[i + 1].Value;
            double step = (end - start) / 5.0; // 4 minor ticks dividing interval into 5

            for (int k = 1; k < 5; k++)
            {
                double v = start + (k * step);
                if (v >= Min && v <= Max)
                {
                    double rounded = Math.Round(v, 10);
                    minorTicks.Add(new Tick(rounded, string.Empty, false));
                }
            }
        }

        return minorTicks;
    }

    public static double NiceNumber(double range, bool round)
    {
        if (range <= 0.0 || double.IsNaN(range) || double.IsInfinity(range)) return 1.0;
        double exponent = Math.Floor(Math.Log10(range));
        double fraction = range / Math.Pow(10, exponent);
        double niceFraction;

        if (round)
        {
            if (fraction < 1.5) niceFraction = 1.0;
            else if (fraction < 3.0) niceFraction = 2.0;
            else if (fraction < 7.0) niceFraction = 5.0;
            else niceFraction = 10.0;
        }
        else
        {
            if (fraction <= 1.0) niceFraction = 1.0;
            else if (fraction <= 2.0) niceFraction = 2.0;
            else if (fraction <= 5.0) niceFraction = 5.0;
            else niceFraction = 10.0;
        }

        return niceFraction * Math.Pow(10, exponent);
    }
}

public class Log10Scale : ScaleBase
{
    public override ScaleType Type => ScaleType.Log10;

    public Log10Scale(double min = 0.1, double max = 1000.0) : base(EnsurePositive(min), EnsurePositive(max)) { }

    private static double EnsurePositive(double v) => v <= 0.0 ? 1e-4 : v;

    public override double Transform(double dataValue)
    {
        double safeVal = EnsurePositive(dataValue);
        double logMin = Math.Log10(Min);
        double logMax = Math.Log10(Max);
        double range = logMax - logMin;
        if (Math.Abs(range) < 1e-12) return ApplyInversion(0.0);
        double normalized = (Math.Log10(safeVal) - logMin) / range;
        return ApplyInversion(normalized);
    }

    public override double InverseTransform(double normalizedValue)
    {
        double norm = RemoveInversion(normalizedValue);
        double logMin = Math.Log10(Min);
        double logMax = Math.Log10(Max);
        double logVal = logMin + (norm * (logMax - logMin));
        return Math.Pow(10, logVal);
    }

    public override IReadOnlyList<Tick> GenerateMajorTicks(int targetCount)
    {
        var ticks = new List<Tick>();
        int minDecade = (int)Math.Floor(Math.Log10(Min));
        int maxDecade = (int)Math.Ceiling(Math.Log10(Max));

        for (int dec = minDecade; dec <= maxDecade; dec++)
        {
            double val = Math.Pow(10, dec);
            if (val >= Min * 0.999 && val <= Max * 1.001)
            {
                string label = dec switch
                {
                    0 => "1",
                    1 => "10",
                    -1 => "0.1",
                    _ => $"10^{{{dec}}}"
                };
                ticks.Add(new Tick(val, label, true));
            }
        }

        return ticks;
    }

    public override IReadOnlyList<Tick> GenerateMinorTicks(IReadOnlyList<Tick> majorTicks)
    {
        var minorTicks = new List<Tick>();
        int minDecade = (int)Math.Floor(Math.Log10(Min));
        int maxDecade = (int)Math.Ceiling(Math.Log10(Max));

        for (int dec = minDecade; dec <= maxDecade; dec++)
        {
            double baseVal = Math.Pow(10, dec);
            for (int factor = 2; factor <= 9; factor++)
            {
                double v = factor * baseVal;
                if (v >= Min && v <= Max)
                {
                    minorTicks.Add(new Tick(v, string.Empty, false));
                }
            }
        }

        return minorTicks;
    }
}

public class Log2Scale : ScaleBase
{
    public override ScaleType Type => ScaleType.Log2;

    public Log2Scale(double min = 1.0, double max = 64.0) : base(EnsurePositive(min), EnsurePositive(max)) { }

    private static double EnsurePositive(double v) => v <= 0.0 ? 1.0 : v;

    public override double Transform(double dataValue)
    {
        double safeVal = EnsurePositive(dataValue);
        double logMin = Math.Log2(Min);
        double logMax = Math.Log2(Max);
        double range = logMax - logMin;
        if (Math.Abs(range) < 1e-12) return ApplyInversion(0.0);
        double normalized = (Math.Log2(safeVal) - logMin) / range;
        return ApplyInversion(normalized);
    }

    public override double InverseTransform(double normalizedValue)
    {
        double norm = RemoveInversion(normalizedValue);
        double logMin = Math.Log2(Min);
        double logMax = Math.Log2(Max);
        double logVal = logMin + (norm * (logMax - logMin));
        return Math.Pow(2, logVal);
    }

    public override IReadOnlyList<Tick> GenerateMajorTicks(int targetCount)
    {
        var ticks = new List<Tick>();
        int minExp = (int)Math.Floor(Math.Log2(Min));
        int maxExp = (int)Math.Ceiling(Math.Log2(Max));

        for (int exp = minExp; exp <= maxExp; exp++)
        {
            double val = Math.Pow(2, exp);
            if (val >= Min * 0.999 && val <= Max * 1.001)
            {
                ticks.Add(new Tick(val, $"2^{{{exp}}}", true));
            }
        }

        return ticks;
    }

    public override IReadOnlyList<Tick> GenerateMinorTicks(IReadOnlyList<Tick> majorTicks)
    {
        var minorTicks = new List<Tick>();
        if (majorTicks == null) return minorTicks;
        for (int i = 0; i < majorTicks.Count - 1; i++)
        {
            double mid = (majorTicks[i].Value + majorTicks[i + 1].Value) / 2.0;
            if (mid >= Min && mid <= Max)
            {
                minorTicks.Add(new Tick(mid, string.Empty, false));
            }
        }
        return minorTicks;
    }
}

public class LnScale : ScaleBase
{
    public override ScaleType Type => ScaleType.Ln;

    public LnScale(double min = 1.0, double max = 20.0) : base(EnsurePositive(min), EnsurePositive(max)) { }

    private static double EnsurePositive(double v) => v <= 0.0 ? 1e-4 : v;

    public override double Transform(double dataValue)
    {
        double safeVal = EnsurePositive(dataValue);
        double lnMin = Math.Log(Min);
        double lnMax = Math.Log(Max);
        double range = lnMax - lnMin;
        if (Math.Abs(range) < 1e-12) return ApplyInversion(0.0);
        double normalized = (Math.Log(safeVal) - lnMin) / range;
        return ApplyInversion(normalized);
    }

    public override double InverseTransform(double normalizedValue)
    {
        double norm = RemoveInversion(normalizedValue);
        double lnMin = Math.Log(Min);
        double lnMax = Math.Log(Max);
        double lnVal = lnMin + (norm * (lnMax - lnMin));
        return Math.Exp(lnVal);
    }

    public override IReadOnlyList<Tick> GenerateMajorTicks(int targetCount)
    {
        var ticks = new List<Tick>();
        int minE = (int)Math.Floor(Math.Log(Min));
        int maxE = (int)Math.Ceiling(Math.Log(Max));

        for (int e = minE; e <= maxE; e++)
        {
            double val = Math.Exp(e);
            if (val >= Min * 0.999 && val <= Max * 1.001)
            {
                ticks.Add(new Tick(val, $"e^{{{e}}}", true));
            }
        }

        return ticks;
    }

    public override IReadOnlyList<Tick> GenerateMinorTicks(IReadOnlyList<Tick> majorTicks)
    {
        var minorTicks = new List<Tick>();
        if (majorTicks == null) return minorTicks;
        for (int i = 0; i < majorTicks.Count - 1; i++)
        {
            double mid = (majorTicks[i].Value + majorTicks[i + 1].Value) / 2.0;
            if (mid >= Min && mid <= Max)
            {
                minorTicks.Add(new Tick(mid, string.Empty, false));
            }
        }
        return minorTicks;
    }
}

public class ReciprocalScale : ScaleBase
{
    public override ScaleType Type => ScaleType.Reciprocal;

    public ReciprocalScale(double min = 1.0, double max = 100.0) : base(EnsureNonZero(min), EnsureNonZero(max)) { }

    private static double EnsureNonZero(double v) => Math.Abs(v) < 1e-6 ? (v >= 0 ? 1e-6 : -1e-6) : v;

    public override double Transform(double dataValue)
    {
        double safe = EnsureNonZero(dataValue);
        double invMin = 1.0 / Min;
        double invMax = 1.0 / Max;
        double range = invMax - invMin;
        if (Math.Abs(range) < 1e-12) return ApplyInversion(0.0);
        double normalized = ( (1.0 / safe) - invMin ) / range;
        return ApplyInversion(normalized);
    }

    public override double InverseTransform(double normalizedValue)
    {
        double norm = RemoveInversion(normalizedValue);
        double invMin = 1.0 / Min;
        double invMax = 1.0 / Max;
        double invVal = invMin + (norm * (invMax - invMin));
        return 1.0 / EnsureNonZero(invVal);
    }

    public override IReadOnlyList<Tick> GenerateMajorTicks(int targetCount)
    {
        // Generate linear ticks in data domain or reciprocal domain
        var lin = new LinearScale(Min, Max);
        return lin.GenerateMajorTicks(targetCount);
    }

    public override IReadOnlyList<Tick> GenerateMinorTicks(IReadOnlyList<Tick> majorTicks)
    {
        var lin = new LinearScale(Min, Max);
        return lin.GenerateMinorTicks(majorTicks);
    }
}

public class DateTimeScale : ScaleBase
{
    public override ScaleType Type => ScaleType.DateTime;

    public DateTimeScale(DateTime minDate, DateTime maxDate)
        : base(minDate.ToOADate(), maxDate.ToOADate())
    {
    }

    public override double Transform(double dataValue)
    {
        double range = Max - Min;
        if (Math.Abs(range) < 1e-12) return ApplyInversion(0.0);
        double normalized = (dataValue - Min) / range;
        return ApplyInversion(normalized);
    }

    public override double InverseTransform(double normalizedValue)
    {
        double norm = RemoveInversion(normalizedValue);
        return Min + (norm * (Max - Min));
    }

    public override IReadOnlyList<Tick> GenerateMajorTicks(int targetCount)
    {
        var ticks = new List<Tick>();
        DateTime start = DateTime.FromOADate(Min);
        DateTime end = DateTime.FromOADate(Max);
        TimeSpan span = end - start;

        if (span.TotalDays > 365 * 2)
        {
            // Years
            for (int y = start.Year; y <= end.Year; y++)
            {
                var dt = new DateTime(y, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                double oa = dt.ToOADate();
                if (oa >= Min && oa <= Max)
                    ticks.Add(new Tick(oa, y.ToString(CultureInfo.InvariantCulture), true));
            }
        }
        else if (span.TotalDays > 60)
        {
            // Months
            var cur = new DateTime(start.Year, start.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            while (cur <= end)
            {
                double oa = cur.ToOADate();
                if (oa >= Min && oa <= Max)
                    ticks.Add(new Tick(oa, cur.ToString("MMM yyyy", CultureInfo.InvariantCulture), true));
                cur = cur.AddMonths(1);
            }
        }
        else if (span.TotalDays > 2)
        {
            // Days
            var cur = start.Date;
            while (cur <= end)
            {
                double oa = cur.ToOADate();
                if (oa >= Min && oa <= Max)
                    ticks.Add(new Tick(oa, cur.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), true));
                cur = cur.AddDays(1);
            }
        }
        else
        {
            // Hours / minutes
            var lin = new LinearScale(Min, Max);
            var linTicks = lin.GenerateMajorTicks(targetCount);
            foreach (var t in linTicks)
            {
                var dt = DateTime.FromOADate(t.Value);
                ticks.Add(new Tick(t.Value, dt.ToString("HH:mm:ss", CultureInfo.InvariantCulture), true));
            }
        }

        return ticks;
    }

    public override IReadOnlyList<Tick> GenerateMinorTicks(IReadOnlyList<Tick> majorTicks)
    {
        var minorTicks = new List<Tick>();
        if (majorTicks == null || majorTicks.Count < 2) return minorTicks;

        for (int i = 0; i < majorTicks.Count - 1; i++)
        {
            double mid = (majorTicks[i].Value + majorTicks[i + 1].Value) / 2.0;
            if (mid >= Min && mid <= Max)
            {
                minorTicks.Add(new Tick(mid, string.Empty, false));
            }
        }

        return minorTicks;
    }
}
