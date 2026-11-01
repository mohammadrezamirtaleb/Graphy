using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Pf.Analysis;
using Pf.Api;

namespace Pf.UnitTests;

public sealed class AnalysisExportTests
{
    [Theory]
    [InlineData(".md")]
    [InlineData(".html")]
    [InlineData(".pdf")]
    [InlineData(".docx")]
    public void ReportExport_PreservesProvenanceAndSupportsOverwrite(string extension)
    {
        var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
        var y = session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3, 4 });
        var result = session.Analyze(sheet, y, AnalysisOperation.Summary);
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        try
        {
            session.ExportAnalysis(result, path); session.ExportAnalysis(result, path);
            if (extension == ".docx")
            {
                using var archive = ZipFile.OpenRead(path);
                Assert.NotNull(archive.GetEntry("[Content_Types].xml"));
                using var stream = archive.GetEntry("word/document.xml")!.Open();
                var document = XDocument.Load(stream);
                Assert.Contains(result.Snapshot.Provenance.InputHash, document.ToString(), StringComparison.Ordinal);
            }
            else if (extension == ".pdf")
                Assert.StartsWith("%PDF", Encoding.ASCII.GetString(File.ReadAllBytes(path).AsSpan(0, 4)), StringComparison.Ordinal);
            else Assert.Contains(result.Snapshot.Provenance.InputHash, File.ReadAllText(path), StringComparison.Ordinal);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void PublishedOutput_IsPairedAndUndoable()
    {
        var session = PlotforgeSession.Create(); var source = session.CreateWorksheet();
        var y = session.AddNativeColumn(source, "Y", new[] { 1.0, 2, 3, 4 });
        var result = session.Analyze(source, y, AnalysisOperation.Normalize);
        var output = session.PublishAnalysisData(result);
        Assert.Equal(2, output.ColumnCount);
        Assert.Equal(4, output.RowCount);
        Assert.Equal("0", output["Result"].GetFormattedValue(0));
        Assert.Equal("1", output["Result"].GetFormattedValue(3));
        Assert.Equal(2, session.Project.RootFolder.Items.Count);
        session.Undo(); Assert.Single(session.Project.RootFolder.Items);
        session.Redo(); Assert.Equal(2, session.Project.RootFolder.Items.Count);
    }
}
