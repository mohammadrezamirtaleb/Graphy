using System;
using System.IO;
using System.Text;
using Pf.Api;
using Pf.Data;
using Pf.Plot;
using Xunit;

namespace Pf.UnitTests;

public class ExportTests
{
    private static GraphModel CreateSampleGraph()
    {
        var xCol = new NativeColumn<double>("X", 10);
        var yCol = new NativeColumn<double>("Y", 10);
        for (int i = 0; i < 10; i++)
        {
            xCol[i] = i * 0.5;
            yCol[i] = Math.Sin(i * 0.5);
        }

        var graph = new GraphModel("TestGraph");
        graph.AddSeries(new LineSeries
        {
            Name = "SineWave",
            XColumn = xCol,
            YColumn = yCol
        });
        graph.AutoFitBounds();
        return graph;
    }

    [Fact]
    public void RenderGraphToSvg_ProducesValidSvgString()
    {
        var graph = CreateSampleGraph();
        string svg = PlotforgeSession.RenderGraphToSvg(graph, 800, 600);

        Assert.NotNull(svg);
        Assert.NotEmpty(svg);
        Assert.Contains("<svg", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("</svg>", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RenderGraphToPdf_ProducesValidPdfBytes()
    {
        var graph = CreateSampleGraph();
        byte[] pdf = PlotforgeSession.RenderGraphToPdf(graph, 800, 600);

        Assert.NotNull(pdf);
        Assert.True(pdf.Length > 100);
        // Standard PDF header begins with %PDF-
        string header = Encoding.ASCII.GetString(pdf.AsSpan(0, 5));
        Assert.Equal("%PDF-", header);
    }

    [Fact]
    public void RenderGraphToPng_ProducesValidPngBytes()
    {
        var graph = CreateSampleGraph();
        byte[] png = PlotforgeSession.RenderGraphToPng(graph, 800, 600, scale: 2f);

        Assert.NotNull(png);
        Assert.True(png.Length > 100);
        // PNG magic bytes: 0x89 0x50 0x4E 0x47
        Assert.Equal(0x89, png[0]);
        Assert.Equal(0x50, png[1]); // P
        Assert.Equal(0x4E, png[2]); // N
        Assert.Equal(0x47, png[3]); // G
    }

    [Fact]
    public void ExportGraphToFile_ExportsAllSupportedFormats()
    {
        var graph = CreateSampleGraph();
        string tempDir = Path.Combine(Path.GetTempPath(), "PlotforgeExportTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            string svgPath = Path.Combine(tempDir, "plot.svg");
            string pdfPath = Path.Combine(tempDir, "plot.pdf");
            string pngPath = Path.Combine(tempDir, "plot.png");

            PlotforgeSession.ExportGraphToFile(graph, svgPath, 800, 600);
            PlotforgeSession.ExportGraphToFile(graph, pdfPath, 800, 600);
            PlotforgeSession.ExportGraphToFile(graph, pngPath, 800, 600, dpi: 300f);

            Assert.True(File.Exists(svgPath));
            Assert.True(new FileInfo(svgPath).Length > 0);

            Assert.True(File.Exists(pdfPath));
            Assert.True(new FileInfo(pdfPath).Length > 0);

            Assert.True(File.Exists(pngPath));
            Assert.True(new FileInfo(pngPath).Length > 0);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }

    [Fact]
    public void ExportGraphToFile_UnsupportedExtension_ThrowsNotSupportedException()
    {
        var graph = CreateSampleGraph();
        string tempFile = Path.Combine(Path.GetTempPath(), "test.bmp");

        Assert.Throws<NotSupportedException>(() =>
        {
            PlotforgeSession.ExportGraphToFile(graph, tempFile, 800, 600);
        });
    }
}
