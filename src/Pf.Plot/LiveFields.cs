using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using Pf.Data;

namespace Pf.Plot;

public class LiveFieldContext
{
    public IColumn? Column { get; set; }
    public Worksheet? Worksheet { get; set; }
    public GraphModel? Graph { get; set; }
    public double? FitR2 { get; set; }
    public double? FitChi2 { get; set; }
    public string? FitEquation { get; set; }

    [SuppressMessage("Usage", "CA2227:Collection properties should be read only", Justification = "Allows setting custom metadata fields directly.")]
    public Dictionary<string, string> CustomFields { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string? GetValue(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;

        if (CustomFields != null && CustomFields.TryGetValue(key, out var customVal))
        {
            return customVal;
        }

        switch (key.ToUpperInvariant())
        {
            case "COL.UNITS":
            case "COL.UNIT":
            case "UNITS":
                return Column?.Units ?? string.Empty;

            case "COL.NAME":
                return Column?.Name ?? string.Empty;

            case "COL.LONGNAME":
                return !string.IsNullOrEmpty(Column?.LongName) ? Column.LongName : (Column?.Name ?? string.Empty);

            case "FIT.R2":
            case "FIT.R^2":
            case "R2":
                return FitR2.HasValue ? FitR2.Value.ToString("F4", CultureInfo.InvariantCulture) : "N/A";

            case "FIT.CHI2":
            case "FIT.CHISQ":
            case "CHI2":
                return FitChi2.HasValue ? FitChi2.Value.ToString("F4", CultureInfo.InvariantCulture) : "N/A";

            case "FIT.EQUATION":
            case "FIT.FORMULA":
                return FitEquation ?? string.Empty;

            case "GRAPH.NAME":
            case "GRAPH.TITLE":
                return Graph?.Title ?? Graph?.Name ?? string.Empty;

            case "SHEET.NAME":
                return Worksheet?.Name ?? ((Column as ColumnBase)?.Parent as Worksheet)?.Name ?? string.Empty;

            default:
                return null;
        }
    }
}

public static class LiveFieldResolver
{
    private static readonly Regex FieldRegex = new(@"\{([a-zA-Z0-9_\.\^\-]+)\}", RegexOptions.Compiled);

    public static string Resolve(string template, LiveFieldContext? context)
    {
        if (string.IsNullOrEmpty(template) || context == null)
        {
            return template ?? string.Empty;
        }

        return FieldRegex.Replace(template, match =>
        {
            string key = match.Groups[1].Value;
            string? val = context.GetValue(key);
            return val ?? match.Value;
        });
    }
}
