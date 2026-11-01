using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Exporter for worksheets and analysis tables into LaTeX tabular, GitHub-flavored Markdown, HTML, and Word DOCX XML formats.
/// </summary>
public static class TableDataExporter
{
    /// <summary>
    /// Exports a worksheet to a LaTeX tabular snippet.
    /// </summary>
    public static string ToLatex(Worksheet worksheet, int maxRows = 1000)
    {
        ArgumentNullException.ThrowIfNull(worksheet);
        var sb = new StringBuilder();
        int cols = worksheet.ColumnCount;
        int rows = Math.Min(worksheet.RowCount, maxRows);

        if (cols == 0) return @"\begin{tabular}{c}\end{tabular}";

        sb.Append(@"\begin{tabular}{");
        for (int i = 0; i < cols; i++) sb.Append('l');
        sb.AppendLine(@"}");
        sb.AppendLine(@"\hline");

        // Headers
        for (int i = 0; i < cols; i++)
        {
            if (i > 0) sb.Append(" & ");
            sb.Append(EscapeLatex(worksheet.Columns[i].Name));
        }
        sb.AppendLine(@" \\");
        sb.AppendLine(@"\hline");

        // Rows
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                if (c > 0) sb.Append(" & ");
                sb.Append(FormatCellValue(worksheet.Columns[c], r));
            }
            sb.AppendLine(@" \\");
        }

        sb.AppendLine(@"\hline");
        sb.AppendLine(@"\end{tabular}");
        return sb.ToString();
    }

    /// <summary>
    /// Exports a worksheet to a Markdown table.
    /// </summary>
    public static string ToMarkdown(Worksheet worksheet, int maxRows = 1000)
    {
        ArgumentNullException.ThrowIfNull(worksheet);
        var sb = new StringBuilder();
        int cols = worksheet.ColumnCount;
        int rows = Math.Min(worksheet.RowCount, maxRows);

        if (cols == 0) return string.Empty;

        // Header
        sb.Append('|');
        for (int i = 0; i < cols; i++)
        {
            sb.Append(string.Format(CultureInfo.InvariantCulture, " {0} |", worksheet.Columns[i].Name));
        }
        sb.AppendLine();

        // Separator
        sb.Append('|');
        for (int i = 0; i < cols; i++)
        {
            sb.Append(" --- |");
        }
        sb.AppendLine();

        // Rows
        for (int r = 0; r < rows; r++)
        {
            sb.Append('|');
            for (int c = 0; c < cols; c++)
            {
                sb.Append(string.Format(CultureInfo.InvariantCulture, " {0} |", FormatCellValue(worksheet.Columns[c], r)));
            }
            sb.AppendLine();
        }

        return sb.ToString();
    }

    /// <summary>
    /// Exports a worksheet to a styled HTML table.
    /// </summary>
    public static string ToHtml(Worksheet worksheet, int maxRows = 1000)
    {
        ArgumentNullException.ThrowIfNull(worksheet);
        var sb = new StringBuilder();
        int cols = worksheet.ColumnCount;
        int rows = Math.Min(worksheet.RowCount, maxRows);

        sb.AppendLine(@"<table class=""pf-table"" border=""1"" cellpadding=""4"" cellspacing=""0"">");
        sb.AppendLine("  <thead><tr>");
        for (int i = 0; i < cols; i++)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "    <th>{0}</th>", System.Net.WebUtility.HtmlEncode(worksheet.Columns[i].Name)));
        }
        sb.AppendLine("  </tr></thead>");
        sb.AppendLine("  <tbody>");

        for (int r = 0; r < rows; r++)
        {
            sb.AppendLine("    <tr>");
            for (int c = 0; c < cols; c++)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "      <td>{0}</td>", System.Net.WebUtility.HtmlEncode(FormatCellValue(worksheet.Columns[c], r))));
            }
            sb.AppendLine("    </tr>");
        }

        sb.AppendLine("  </tbody>");
        sb.AppendLine("</table>");
        return sb.ToString();
    }

    /// <summary>
    /// Exports a worksheet to Word OpenXML table format (<w:tbl>...</w:tbl>).
    /// </summary>
    public static string ToDocxTableXml(Worksheet worksheet, int maxRows = 1000)
    {
        ArgumentNullException.ThrowIfNull(worksheet);
        var sb = new StringBuilder();
        int cols = worksheet.ColumnCount;
        int rows = Math.Min(worksheet.RowCount, maxRows);

        sb.AppendLine("<w:tbl xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">");
        sb.AppendLine("  <w:tblPr><w:tblBorders><w:top w:val=\"single\" w:sz=\"4\"/><w:bottom w:val=\"single\" w:sz=\"4\"/><w:insideH w:val=\"single\" w:sz=\"4\"/></w:tblBorders></w:tblPr>");

        // Header Row
        sb.AppendLine("  <w:tr>");
        for (int i = 0; i < cols; i++)
        {
            sb.Append(string.Format(CultureInfo.InvariantCulture, "    <w:tc><w:p><w:r><w:rPr><w:b/></w:rPr><w:t>{0}</w:t></w:r></w:p></w:tc>", System.Net.WebUtility.HtmlEncode(worksheet.Columns[i].Name)));
        }
        sb.AppendLine("  </w:tr>");

        // Data Rows
        for (int r = 0; r < rows; r++)
        {
            sb.AppendLine("  <w:tr>");
            for (int c = 0; c < cols; c++)
            {
                sb.Append(string.Format(CultureInfo.InvariantCulture, "    <w:tc><w:p><w:r><w:t>{0}</w:t></w:r></w:p></w:tc>", System.Net.WebUtility.HtmlEncode(FormatCellValue(worksheet.Columns[c], r))));
            }
            sb.AppendLine("  </w:tr>");
        }

        sb.AppendLine("</w:tbl>");
        return sb.ToString();
    }

    private static string FormatCellValue(ColumnBase column, int row)
    {
        if (row >= column.RowCount) return string.Empty;

        if (column is NativeColumn<double> nc)
        {
            double val = nc[row];
            if (double.IsNaN(val)) return "NaN";
            if (double.IsInfinity(val)) return double.IsPositiveInfinity(val) ? "Inf" : "-Inf";
            return val.ToString("G6", CultureInfo.InvariantCulture);
        }

        return column.GetFormattedValue(row);
    }

    private static string EscapeLatex(string text)
    {
        return text.Replace("_", @"\_", StringComparison.Ordinal)
                   .Replace("%", @"\%", StringComparison.Ordinal)
                   .Replace("$", @"\$", StringComparison.Ordinal)
                   .Replace("&", @"\&", StringComparison.Ordinal);
    }
}
