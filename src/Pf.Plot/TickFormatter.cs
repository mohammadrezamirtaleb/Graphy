using System;
using System.Globalization;

namespace Pf.Plot;

public enum TickFormatStyle
{
    Auto,
    FixedDecimal,
    Scientific,
    Engineering,
    SIPrefix,
    DateTime
}

public class TickFormatter
{
    public TickFormatStyle Style { get; set; } = TickFormatStyle.Auto;
    public int Precision { get; set; } = 2;
    public string CustomFormat { get; set; } = string.Empty;

    public string Format(double value)
    {
        if (double.IsNaN(value)) return "NaN";
        if (double.IsPositiveInfinity(value)) return "\u221E";
        if (double.IsNegativeInfinity(value)) return "-\u221E";

        return Style switch
        {
            TickFormatStyle.FixedDecimal => FormatDecimal(value),
            TickFormatStyle.Scientific => FormatScientific(value),
            TickFormatStyle.Engineering => FormatEngineering(value),
            TickFormatStyle.SIPrefix => FormatSI(value),
            TickFormatStyle.DateTime => FormatDateTime(value),
            _ => FormatAuto(value)
        };
    }

    private string FormatAuto(double value)
    {
        if (Math.Abs(value) < 1e-12) return "0";
        double abs = Math.Abs(value);
        if (abs >= 1e5 || abs < 1e-3)
        {
            return FormatScientific(value);
        }

        // Clean decimal representation
        double rounded = Math.Round(value, 6);
        return rounded.ToString("G", CultureInfo.InvariantCulture);
    }

    private string FormatDecimal(double value)
    {
        string fmt = "F" + Precision.ToString(CultureInfo.InvariantCulture);
        return value.ToString(fmt, CultureInfo.InvariantCulture);
    }

    private string FormatScientific(double value)
    {
        if (Math.Abs(value) < 1e-12) return "0";
        int exponent = (int)Math.Floor(Math.Log10(Math.Abs(value)));
        double mantissa = value / Math.Pow(10, exponent);
        string mantissaStr = mantissa.ToString("F" + Precision.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return string.Create(CultureInfo.InvariantCulture, $"{mantissaStr} \\times 10^{{{exponent}}}");
    }

    private string FormatEngineering(double value)
    {
        if (Math.Abs(value) < 1e-12) return "0";
        int exp = (int)Math.Floor(Math.Log10(Math.Abs(value)));
        int engExp = exp >= 0 ? (exp / 3) * 3 : ((exp - 2) / 3) * 3;
        double mantissa = value / Math.Pow(10, engExp);
        string mantissaStr = mantissa.ToString("F" + Precision.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return engExp == 0 ? mantissaStr : string.Create(CultureInfo.InvariantCulture, $"{mantissaStr}e{engExp}");
    }

    private static readonly (double threshold, string prefix)[] SIPrefixes =
    [
        (1e24, "Y"),
        (1e21, "Z"),
        (1e18, "E"),
        (1e15, "P"),
        (1e12, "T"),
        (1e9, "G"),
        (1e6, "M"),
        (1e3, "k"),
        (1.0, ""),
        (1e-3, "m"),
        (1e-6, "\u03BC"), // µ
        (1e-9, "n"),
        (1e-12, "p"),
        (1e-15, "f"),
        (1e-18, "a"),
        (1e-21, "z"),
        (1e-24, "y")
    ];

    private string FormatSI(double value)
    {
        if (Math.Abs(value) < 1e-12) return "0";
        double abs = Math.Abs(value);

        for (int i = 0; i < SIPrefixes.Length; i++)
        {
            var (thresh, prefix) = SIPrefixes[i];
            if (abs >= thresh * 0.999999)
            {
                double scaled = value / thresh;
                string s = scaled.ToString("F" + Precision.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                return string.IsNullOrEmpty(prefix) ? s : $"{s} {prefix}";
            }
        }

        return FormatScientific(value);
    }

    private string FormatDateTime(double oaDate)
    {
        try
        {
            var dt = DateTime.FromOADate(oaDate);
            string fmt = string.IsNullOrEmpty(CustomFormat) ? "yyyy-MM-dd" : CustomFormat;
            return dt.ToString(fmt, CultureInfo.InvariantCulture);
        }
        catch (ArgumentException)
        {
            return oaDate.ToString(CultureInfo.InvariantCulture);
        }
    }
}
