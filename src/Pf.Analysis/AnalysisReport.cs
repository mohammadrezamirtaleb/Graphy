using System.Globalization;
using System.Net;
using System.Text;

namespace Pf.Analysis;

/// <summary>A named scalar result with an optional unit or interpretation.</summary>
public sealed record AnalysisMetric(string Name, double Value, string Unit = "");

/// <summary>A structured analysis result, optionally carrying paired output vectors.</summary>
public sealed record AnalysisReport(string Title, IReadOnlyList<AnalysisMetric> Metrics,
    IReadOnlyList<string> Notes, ReadOnlyMemory<double> X = default, ReadOnlyMemory<double> Output = default);

/// <summary>Culture-independent, escaped report presentation.</summary>
public static class ReportFormatter
{
    /// <summary>Creates Markdown with an escaped scalar table.</summary>
    public static string ToMarkdown(AnalysisReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var text = new StringBuilder().Append("# ").AppendLine(EscapeMarkdown(report.Title)).AppendLine()
            .AppendLine("| Metric | Value | Unit |").AppendLine("| --- | ---: | --- |");
        foreach (var metric in report.Metrics)
            text.Append("| ").Append(EscapeMarkdown(metric.Name)).Append(" | ")
                .Append(metric.Value.ToString("G10", CultureInfo.InvariantCulture)).Append(" | ")
                .Append(EscapeMarkdown(metric.Unit)).AppendLine(" |");
        foreach (string note in report.Notes) text.AppendLine().Append("- ").AppendLine(EscapeMarkdown(note));
        return text.ToString();
    }

    /// <summary>Creates a standalone UTF-8 HTML report; all user-originated strings are encoded.</summary>
    public static string ToHtml(AnalysisReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var text = new StringBuilder("<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><title>")
            .Append(WebUtility.HtmlEncode(report.Title)).Append("</title><style>body{font:16px system-ui;max-width:900px;margin:48px auto;padding:0 24px;color:#17283c}table{border-collapse:collapse;width:100%}td,th{text-align:left;padding:10px;border-bottom:1px solid #dae1e9}th{background:#eff5f7}</style><h1>")
            .Append(WebUtility.HtmlEncode(report.Title)).Append("</h1><table><thead><tr><th>Metric</th><th>Value</th><th>Unit</th></tr></thead><tbody>");
        foreach (var metric in report.Metrics)
            text.Append("<tr><td>").Append(WebUtility.HtmlEncode(metric.Name)).Append("</td><td>")
                .Append(metric.Value.ToString("G10", CultureInfo.InvariantCulture)).Append("</td><td>")
                .Append(WebUtility.HtmlEncode(metric.Unit)).Append("</td></tr>");
        text.Append("</tbody></table><ul>");
        foreach (string note in report.Notes) text.Append("<li>").Append(WebUtility.HtmlEncode(note)).Append("</li>");
        return text.Append("</ul></html>").ToString();
    }

    private static string EscapeMarkdown(string value) => value.Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("|", "&#124;", StringComparison.Ordinal).Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
}
