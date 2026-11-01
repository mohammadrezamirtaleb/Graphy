using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Pf.Analysis;
using SkiaSharp;

namespace Pf.Api;

public sealed partial class PlotforgeSession
{
    /// <summary>Exports a session result as Markdown, HTML, PDF, or DOCX, including provenance notes.</summary>
    public void ExportAnalysis(AnalysisEntry entry, string path)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!_analyses.Contains(entry)) throw new ArgumentException("Analysis does not belong to this session.", nameof(entry));
        var report = entry.Snapshot.Report;
        if (entry.IsStale) report = report with { Notes = report.Notes.Append("STALE RESULT: source data changed after this report was calculated.").ToArray() };
        switch (Path.GetExtension(path).ToUpperInvariant())
        {
            case ".MD": File.WriteAllText(path, ReportFormatter.ToMarkdown(report), Encoding.UTF8); break;
            case ".HTML": File.WriteAllText(path, ReportFormatter.ToHtml(report), Encoding.UTF8); break;
            case ".PDF": WritePdf(report, path); break;
            case ".DOCX": WriteDocx(report, path); break;
            default: throw new ArgumentException("Supported report formats: .md, .html, .pdf, .docx.", nameof(path));
        }
        Audit.Append(Environment.UserName, "ExportAnalysis", path, entry.Snapshot.Provenance.InputHash);
    }

    private static void WritePdf(AnalysisReport report, string path)
    {
        using var output = File.Create(path);
        using var document = SKDocument.CreatePdf(output);
        using var paint = new SKPaint { Color = new SKColor(23, 40, 60), TextSize = 11, IsAntialias = true };
        var canvas = document.BeginPage(595, 842);
        canvas.Clear(SKColors.White);
        float top = 48;
        var lines = new List<string> { report.Title, string.Empty };
        lines.AddRange(report.Metrics.Select(metric => string.Create(CultureInfo.InvariantCulture,
            $"{metric.Name}: {metric.Value:G10} {metric.Unit}")));
        lines.Add(string.Empty); lines.AddRange(report.Notes);
        foreach (string line in lines)
        {
            string remaining = line.Replace('\r', ' ').Replace('\n', ' ');
            do
            {
                int count = remaining.Length;
                while (count > 1 && paint.MeasureText(remaining[..count]) > 499) count--;
                if (top > 790)
                {
                    document.EndPage(); canvas = document.BeginPage(595, 842); canvas.Clear(SKColors.White); top = 48;
                }
                canvas.DrawText(remaining[..count], 48, top, paint);
                top += 18;
                remaining = remaining[count..];
            } while (remaining.Length > 0);
        }
        document.EndPage(); document.Close();
    }

    private static void WriteDocx(AnalysisReport report, string path)
    {
        XNamespace word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        XElement Paragraph(string text) => new(word + "p", new XElement(word + "r", new XElement(word + "t", text)));
        var body = new XElement(word + "body", new XElement(word + "p",
            new XElement(word + "r", new XElement(word + "rPr", new XElement(word + "b"), new XElement(word + "sz", new XAttribute(word + "val", "36"))),
                new XElement(word + "t", report.Title))));
        var table = new XElement(word + "tbl");
        foreach (var metric in report.Metrics)
            table.Add(new XElement(word + "tr", new XElement(word + "tc", Paragraph(metric.Name)),
                new XElement(word + "tc", Paragraph(metric.Value.ToString("G10", CultureInfo.InvariantCulture))),
                new XElement(word + "tc", Paragraph(metric.Unit))));
        body.Add(table);
        foreach (string note in report.Notes) body.Add(Paragraph(note));
        body.Add(new XElement(word + "sectPr", new XElement(word + "pgSz", new XAttribute(word + "w", "11906"), new XAttribute(word + "h", "16838")),
            new XElement(word + "pgMar", new XAttribute(word + "top", "1134"), new XAttribute(word + "bottom", "1134"),
                new XAttribute(word + "left", "1134"), new XAttribute(word + "right", "1134"))));
        using var stream = File.Create(path);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        WriteEntry(archive, "word/document.xml", new XDocument(new XElement(word + "document", body)).ToString());
        WriteEntry(archive, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
        WriteEntry(archive, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
    }

    private static void WriteEntry(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
