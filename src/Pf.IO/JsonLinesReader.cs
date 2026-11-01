using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Reader for JSON array files and Newline-Delimited JSON (NDJSON / JSONL) records into worksheets.
/// </summary>
public static class JsonLinesReader
{
    /// <summary>
    /// Reads a JSON or NDJSON stream into a Worksheet.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely handles corrupt or partial JSON records.")]
    public static Worksheet ReadJson(string filePath, string worksheetName = "JsonData")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("JSON file not found", filePath);
        }

        string text = File.ReadAllText(filePath).Trim();
        var records = new List<Dictionary<string, JsonElement>>();

        if (text.StartsWith('['))
        {
            // Standard JSON array of objects
            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Object)
                        {
                            var dict = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                            foreach (var prop in item.EnumerateObject())
                            {
                                dict[prop.Name] = prop.Value.Clone();
                            }
                            records.Add(dict);
                        }
                    }
                }
            }
            catch
            {
                // Fall back to line-by-line parsing if array parse fails
            }
        }

        if (records.Count == 0)
        {
            // Try NDJSON / JSONL (one JSON object per line)
            using var reader = new StringReader(text);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        var dict = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                        foreach (var prop in doc.RootElement.EnumerateObject())
                        {
                            dict[prop.Name] = prop.Value.Clone();
                        }
                        records.Add(dict);
                    }
                }
                catch
                {
                    // Ignore malformed single lines in NDJSON streams
                }
            }
        }

        var sheet = new Worksheet(string.IsNullOrWhiteSpace(worksheetName) ? "JsonData" : worksheetName);
        if (records.Count == 0) return sheet;

        // Discover all unique keys in order of first appearance
        var keyOrder = new List<string>();
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rec in records)
        {
            foreach (var key in rec.Keys)
            {
                if (seenKeys.Add(key))
                {
                    keyOrder.Add(key);
                }
            }
        }

        // Determine if each column is predominantly numeric
        foreach (var key in keyOrder)
        {
            bool isNumeric = true;
            int nonNullCount = 0;

            foreach (var rec in records)
            {
                if (rec.TryGetValue(key, out var elem))
                {
                    if (elem.ValueKind == JsonValueKind.Number)
                    {
                        nonNullCount++;
                    }
                    else if (elem.ValueKind == JsonValueKind.String)
                    {
                        if (double.TryParse(elem.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                        {
                            nonNullCount++;
                        }
                        else
                        {
                            isNumeric = false;
                            break;
                        }
                    }
                    else if (elem.ValueKind != JsonValueKind.Null && elem.ValueKind != JsonValueKind.Undefined)
                    {
                        isNumeric = false;
                        break;
                    }
                }
            }

            if (isNumeric && nonNullCount > 0)
            {
                var numCol = new NativeColumn<double>(key);
                for (int r = 0; r < records.Count; r++)
                {
                    if (records[r].TryGetValue(key, out var elem))
                    {
                        if (elem.ValueKind == JsonValueKind.Number && elem.TryGetDouble(out double d))
                        {
                            numCol[r] = d;
                        }
                        else if (elem.ValueKind == JsonValueKind.String && double.TryParse(elem.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                        {
                            numCol[r] = parsed;
                        }
                        else
                        {
                            numCol[r] = double.NaN;
                        }
                    }
                    else
                    {
                        numCol[r] = double.NaN;
                    }
                }
                sheet.AddColumn(numCol);
            }
            else
            {
                var strCol = new TextColumn(key);
                for (int r = 0; r < records.Count; r++)
                {
                    if (records[r].TryGetValue(key, out var elem))
                    {
                        strCol[r] = elem.ToString();
                    }
                    else
                    {
                        strCol[r] = string.Empty;
                    }
                }
                sheet.AddColumn(strCol);
            }
        }

        return sheet;
    }
}
