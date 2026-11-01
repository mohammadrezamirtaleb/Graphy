using System;
using System.IO;
using Pf.App.Rendering;
using Pf.Data;
using Pf.Plot;
using Xunit;

namespace Pf.UiTests;

public class ClipboardExportTests
{
    private static GraphModel CreateSampleGraph()
    {
        var xCol = new NativeColumn<double>("X", 10);
        var yCol = new NativeColumn<double>("Y", 10);
        for (int i = 0; i < 10; i++)
        {
            xCol[i] = i;
            yCol[i] = i * 2.0;
        }

        var graph = new GraphModel("EmfTestGraph");
        graph.AddSeries(new LineSeries
        {
            Name = "Line1",
            XColumn = xCol,
            YColumn = yCol
        });
        graph.AutoFitBounds();
        return graph;
    }

    [Fact]
    public void EmfRenderer_CreatesValidGdiMetafileHandle()
    {
        var graph = CreateSampleGraph();
        var scene = graph.BuildScene(800, 600);

        IntPtr hEmf = EmfRenderer.RenderToEmfHandle(scene);
        Assert.NotEqual(IntPtr.Zero, hEmf);

        bool deleted = NativeGdi.DeleteEnhMetaFile(hEmf);
        Assert.True(deleted);
    }

    [Fact]
    public void GraphExportManager_ExportsSvgAndPdfAndPng()
    {
        var graph = CreateSampleGraph();
        string tempDir = Path.Combine(Path.GetTempPath(), "PlotforgeManagerExportTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            string svgPath = Path.Combine(tempDir, "export.svg");
            string pdfPath = Path.Combine(tempDir, "export.pdf");
            string pngPath = Path.Combine(tempDir, "export.png");

            GraphExportManager.ExportToFile(graph, svgPath, 800, 600);
            GraphExportManager.ExportToFile(graph, pdfPath, 800, 600);
            GraphExportManager.ExportToFile(graph, pngPath, 800, 600, dpi: 300f);

            Assert.True(File.Exists(svgPath));
            Assert.True(File.Exists(pdfPath));
            Assert.True(File.Exists(pngPath));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}
