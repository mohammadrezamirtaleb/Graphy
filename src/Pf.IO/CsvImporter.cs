using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Pf.Data;

namespace Pf.IO;

public static class CsvImporter
{
    public static Worksheet Import(string filePath, ImportProfile? profile = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"CSV file not found: {filePath}", filePath);
        }

        string sheetName = Path.GetFileNameWithoutExtension(filePath);
        using var stream = File.OpenRead(filePath);
        if (TabularFileImporter.DetectContainer(stream) != TabularFileImporter.FileContainer.Text)
            throw new InvalidDataException("This file is a workbook or archive. Use Import Data to open an Excel workbook.");
        return ImportFromStream(stream, sheetName, profile);
    }

    public static Worksheet ImportFromStream(Stream stream, string sheetName = "Imported", ImportProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(stream);

        // Read sample or full text
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        string fullText = reader.ReadToEnd();

        profile ??= CsvDetector.AutoDetect(fullText);
        char delimiter = profile.Delimiter ?? ',';
        char decSep = profile.DecimalSeparator ?? '.';

        var rawLines = fullText.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);
        var filteredLines = new List<string>();

        foreach (var l in rawLines)
        {
            string t = l.TrimStart();
            if (string.IsNullOrWhiteSpace(l)) continue;
            if (!string.IsNullOrEmpty(profile.CommentPrefix) && t.StartsWith(profile.CommentPrefix, StringComparison.Ordinal)) continue;
            if (t.StartsWith("//", StringComparison.Ordinal) || t.StartsWith('%')) continue;
            filteredLines.Add(l);
        }

        if (filteredLines.Count == 0)
        {
            return new Worksheet(sheetName);
        }

        // Determine Header & Columns
        var columnHeaders = new List<string>();
        var columnUnits = new List<string>();
        int dataStartLine = 0;

        if (profile.HeaderRowIndex >= 0 && profile.HeaderRowIndex < filteredLines.Count)
        {
            var headerCells = ParseCsvLine(filteredLines[profile.HeaderRowIndex], delimiter);
            foreach (var h in headerCells)
            {
                if (profile.ParseUnitsFromHeaders)
                {
                    var parsed = CsvDetector.ParseHeaderWithUnits(h);
                    columnHeaders.Add(parsed.Name);
                    columnUnits.Add(parsed.Units);
                }
                else
                {
                    columnHeaders.Add(h.Trim());
                    columnUnits.Add(string.Empty);
                }
            }
            dataStartLine = profile.HeaderRowIndex + 1;
        }

        // Check if there is a separate Units row
        if (profile.UnitsRowIndex.HasValue && profile.UnitsRowIndex.Value < filteredLines.Count)
        {
            var uCells = ParseCsvLine(filteredLines[profile.UnitsRowIndex.Value], delimiter);
            for (int i = 0; i < uCells.Count && i < columnUnits.Count; i++)
            {
                columnUnits[i] = uCells[i].Trim(' ', '(', ')', '[', ']');
            }
            if (profile.UnitsRowIndex.Value >= dataStartLine)
            {
                dataStartLine = profile.UnitsRowIndex.Value + 1;
            }
        }

        // Parse Data rows
        int estimatedRowCount = Math.Max(0, filteredLines.Count - dataStartLine);
        var parsedData = new List<double[]>();

        int numCols = columnHeaders.Count;
        for (int lineIdx = dataStartLine; lineIdx < filteredLines.Count; lineIdx++)
        {
            var cells = ParseCsvLine(filteredLines[lineIdx], delimiter);
            if (cells.Count == 0 || (cells.Count == 1 && string.IsNullOrWhiteSpace(cells[0]))) continue;

            if (numCols == 0)
            {
                numCols = cells.Count;
                for (int c = 0; c < numCols; c++)
                {
                    columnHeaders.Add($"Col_{c + 1}");
                    columnUnits.Add(string.Empty);
                }
            }

            var rowValues = new double[numCols];
            for (int c = 0; c < numCols; c++)
            {
                if (c < cells.Count)
                {
                    rowValues[c] = ParseNumeric(cells[c], decSep);
                }
                else
                {
                    rowValues[c] = double.NaN;
                }
            }
            parsedData.Add(rowValues);
        }

        // Build Worksheet
        var worksheet = new Worksheet(sheetName);
        int totalRows = parsedData.Count;

        for (int c = 0; c < numCols; c++)
        {
            var buffer = new double[totalRows];
            for (int r = 0; r < totalRows; r++)
            {
                buffer[r] = parsedData[r][c];
            }

            string origColName = c < columnHeaders.Count && !string.IsNullOrWhiteSpace(columnHeaders[c])
                ? columnHeaders[c]
                : $"Col_{c + 1}";

            string colName = SanitizeColumnName(origColName);

            // Ensure unique column names in worksheet
            string uniqueColName = colName;
            int counter = 1;
            while (worksheet.FindColumn(uniqueColName) != null)
            {
                uniqueColName = $"{colName}_{++counter}";
            }

            var col = new NativeColumn<double>(uniqueColName, buffer)
            {
                LongName = origColName,
                Units = c < columnUnits.Count ? columnUnits[c] : string.Empty,
                Designation = c == 0 ? ColumnDesignation.X : ColumnDesignation.Y
            };
            worksheet.AddColumn(col);
        }

        return worksheet;
    }

    private static string SanitizeColumnName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return "Col";
        char[] forbidden = ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];
        var sb = new StringBuilder(rawName.Length);
        foreach (char ch in rawName)
        {
            sb.Append(forbidden.Contains(ch) ? '_' : ch);
        }
        string sanitized = sb.ToString().Trim(' ', '_');
        return string.IsNullOrWhiteSpace(sanitized) ? "Col" : sanitized;
    }

    public static IReadOnlyList<string[]> GeneratePreview(string fullText, int maxRows = 20, ImportProfile? profile = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullText);
        profile ??= CsvDetector.AutoDetect(fullText);
        char delimiter = profile.Delimiter ?? ',';

        var result = new List<string[]>();
        var lines = fullText.Split(["\r\n", "\r", "\n"], StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
        {
            if (result.Count >= maxRows) break;
            result.Add([.. ParseCsvLine(line, delimiter)]);
        }

        return result;
    }

    public static Workbook ImportFiles(IEnumerable<string> filePaths, string workbookName = "ImportedWorkbook", ImportProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(filePaths);
        var wb = new Workbook(workbookName);
        if (wb.Sheets.Count > 0)
        {
            wb.RemoveSheet(wb.Sheets[0]);
        }

        foreach (var path in filePaths)
        {
            if (File.Exists(path))
            {
                var sheet = Import(path, profile);
                wb.AddSheet(sheet);
            }
        }

        return wb;
    }

    public static IReadOnlyList<string> ParseCsvLine(string line, char delimiter)
    {
        var cells = new List<string>();
        if (line == null) return cells;

        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];

            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++; // skip escaped quote
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == delimiter && !inQuotes)
            {
                cells.Add(sb.ToString().Trim());
                sb.Clear();
            }
            else
            {
                sb.Append(ch);
            }
        }
        cells.Add(sb.ToString().Trim());

        return cells;
    }

    private static double ParseNumeric(string cell, char decimalSeparator)
    {
        if (string.IsNullOrWhiteSpace(cell) ||
            string.Equals(cell, "NaN", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(cell, "null", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(cell, "#N/A", StringComparison.OrdinalIgnoreCase))
        {
            return double.NaN;
        }

        string normalized = cell;
        if (decimalSeparator == ',')
        {
            normalized = normalized.Replace(".", string.Empty, StringComparison.Ordinal)
                                   .Replace(',', '.');
        }
        else
        {
            normalized = normalized.Replace(",", string.Empty, StringComparison.Ordinal);
        }

        if (double.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
        {
            return val;
        }

        return double.NaN;
    }
}
