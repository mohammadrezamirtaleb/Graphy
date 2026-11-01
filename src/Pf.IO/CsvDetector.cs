using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Pf.IO;

public readonly record struct HeaderParseResult(string Name, string Units);

public static partial class CsvDetector
{
    private static readonly char[] CandidateDelimiters = [',', ';', '\t', '|', ' '];
    private static readonly Regex UnitsRegex = CreateUnitsRegex();

    public static Encoding DetectEncoding(byte[] sample)
    {
        ArgumentNullException.ThrowIfNull(sample);
        if (sample.Length >= 3 && sample[0] == 0xEF && sample[1] == 0xBB && sample[2] == 0xBF)
        {
            return Encoding.UTF8;
        }
        if (sample.Length >= 2 && sample[0] == 0xFF && sample[1] == 0xFE)
        {
            return Encoding.Unicode; // UTF-16 LE
        }
        if (sample.Length >= 2 && sample[0] == 0xFE && sample[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode; // UTF-16 BE
        }
        return Encoding.UTF8;
    }

    public static ImportProfile AutoDetect(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var lines = text.Split(["\r\n", "\r", "\n"], StringSplitOptions.RemoveEmptyEntries);
        var profile = new ImportProfile();

        // 1. Find non-comment lines
        var contentLines = new List<string>();
        int commentLinesCount = 0;
        foreach (var l in lines)
        {
            string trimmed = l.TrimStart();
            if (trimmed.StartsWith('#') || trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('%'))
            {
                if (contentLines.Count == 0) commentLinesCount++;
                continue;
            }
            contentLines.Add(l);
            if (contentLines.Count >= 20) break;
        }

        if (contentLines.Count == 0) return profile;

        // 2. Detect Delimiter
        char bestDelimiter = ',';
        int maxConsistencyScore = -1;

        foreach (char del in CandidateDelimiters)
        {
            var counts = contentLines.Select(line => CountDelimiter(line, del)).ToList();
            int commonCount = counts.GroupBy(c => c).OrderByDescending(g => g.Count()).First().Key;
            if (commonCount > 0)
            {
                int score = counts.Count(c => c == commonCount) * commonCount;
                if (counts.All(c => c == commonCount))
                {
                    score += 1000;
                }
                if (score > maxConsistencyScore)
                {
                    maxConsistencyScore = score;
                    bestDelimiter = del;
                }
            }
        }
        profile.Delimiter = bestDelimiter;

        // 3. Detect Headers & Data Start (relative to filtered lines)
        int headerRow = 0;
        int dataStartRow = 1;

        if (contentLines.Count > 1)
        {
            var row0Cells = contentLines[0].Split(bestDelimiter);
            var row1Cells = contentLines[1].Split(bestDelimiter);

            bool row0HasText = row0Cells.Any(c => !double.TryParse(c.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out _));
            bool row1HasNumbers = row1Cells.Any(c => double.TryParse(c.Trim().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out _));

            if (row0HasText && row1HasNumbers)
            {
                headerRow = 0;
                dataStartRow = 1;
            }
            else if (!row0HasText)
            {
                // No header row, data starts immediately
                headerRow = -1;
                dataStartRow = 0;
            }
        }

        profile.HeaderRowIndex = headerRow;
        profile.DataStartRowIndex = dataStartRow;

        // 4. Detect Decimal Separator (. vs ,)
        int periodDecimals = 0;
        int commaDecimals = 0;
        for (int i = 1; i < contentLines.Count; i++)
        {
            var parts = contentLines[i].Split(bestDelimiter);
            foreach (var p in parts)
            {
                string s = p.Trim();
                if (s.Contains('.', StringComparison.Ordinal) && double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out _))
                {
                    periodDecimals++;
                }
                if (s.Contains(',', StringComparison.Ordinal) && bestDelimiter != ',' && double.TryParse(s.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out _))
                {
                    commaDecimals++;
                }
            }
        }

        profile.DecimalSeparator = commaDecimals > periodDecimals ? ',' : '.';
        return profile;
    }

    public static HeaderParseResult ParseHeaderWithUnits(string? rawHeader)
    {
        if (string.IsNullOrWhiteSpace(rawHeader))
        {
            return new HeaderParseResult("Col", string.Empty);
        }
        string trimmed = rawHeader.Trim();

        var match = UnitsRegex.Match(trimmed);
        if (match.Success)
        {
            string name = match.Groups[1].Value.Trim();
            string units = match.Groups[2].Value.Trim();
            return new HeaderParseResult(name, units);
        }

        return new HeaderParseResult(trimmed, string.Empty);
    }

    private static int CountDelimiter(string line, char delimiter)
    {
        int count = 0;
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"') inQuotes = !inQuotes;
            else if (ch == delimiter && !inQuotes) count++;
        }
        return count;
    }

    [GeneratedRegex(@"^(.+?)\s*[\(\[\{](.+?)[\)\]\}]$")]
    private static partial Regex CreateUnitsRegex();
}
