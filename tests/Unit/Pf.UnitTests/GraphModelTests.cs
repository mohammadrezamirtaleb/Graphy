using System;
using System.IO;
using Pf.Api;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class GraphModelTests
{
    [Fact]
    public void GraphModel_AutoAxisTitles_DerivesFromColumnsAndUnits()
    {
        var xCol = new NativeColumn<double>("Time", [0.0, 1.0, 2.0])
        {
            LongName = "Elapsed Time",
            Units = "s"
        };
        var yCol = new NativeColumn<double>("Voltage", [10.0, 20.0, 30.0])
        {
            LongName = "Sensor Voltage",
            Units = "mV"
        };

        var graph = new GraphModel("Graph1")
        {
            AutoAxisTitles = true
        };
        var series = new LineSeries { XColumn = xCol, YColumn = yCol };
        graph.AddSeries(series);

        var scene = graph.BuildScene(800, 600);

        Assert.Equal("Elapsed Time (s)", graph.BottomAxis.Title);
        Assert.Equal("Sensor Voltage (mV)", graph.LeftAxis.Title);
        Assert.NotNull(scene);
        Assert.Equal(800, scene.Width);
        Assert.Equal(600, scene.Height);
    }

    [Fact]
    public void GraphModel_TightLayout_ComputesValidDataArea()
    {
        var bottomAxis = new Axis(AxisPosition.Bottom, new LinearScale(0, 10)) { Title = "X Axis" };
        var leftAxis = new Axis(AxisPosition.Left, new LinearScale(0, 100)) { Title = "Y Axis" };
        var legend = new Legend { IsVisible = true, Placement = LegendPlacement.OutsideRight };

        var dataArea = TightLayout.ComputeDataArea(
            800, 600, "Experiment Title",
            bottomAxis, leftAxis, null, null, legend);

        Assert.True(dataArea.Left >= 50f);
        Assert.True(dataArea.Top >= 30f);
        Assert.True(dataArea.Right <= 800f - 100f); // Space for outside legend
        Assert.True(dataArea.Bottom <= 600f - 40f);
        Assert.True(dataArea.Width > 200f);
        Assert.True(dataArea.Height > 200f);
    }

    [Fact]
    public void Legend_GeneratesLegendNode_WithCorrectSamplesAndLabels()
    {
        var xCol = new NativeColumn<double>("X", [1.0, 2.0]);
        var yCol1 = new NativeColumn<double>("Y1", [10.0, 20.0]);
        var yCol2 = new NativeColumn<double>("Y2", [15.0, 25.0]);

        var s1 = new LineSeries { XColumn = xCol, YColumn = yCol1, Name = "Line Alpha", Color = SKColors.Blue };
        var s2 = new ScatterSeries { XColumn = xCol, YColumn = yCol2, Name = "Scatter Beta", FillColor = SKColors.Orange };

        var legend = new Legend
        {
            Placement = LegendPlacement.TopRight,
            IsVisible = true
        };

        var dataArea = new SKRect(50, 50, 750, 550);
        var legendNode = legend.GenerateSceneNode([s1, s2], dataArea);

        Assert.IsType<GroupNode>(legendNode);
        var group = (GroupNode)legendNode;
        Assert.True(group.Children.Count >= 3); // Background rect + 2 series items
    }

    [Fact]
    public void GraphModel_BuildScene_RendersFullyToBitmap()
    {
        var xCol = new NativeColumn<double>("X", [0.0, 1.0, 2.0, 3.0, 4.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 25.0, 15.0, 40.0, 30.0]) { Units = "mA" };

        var graph = new GraphModel("MyGraph")
        {
            Title = "Transient Current Response",
            PlotAreaColor = SKColors.GhostWhite,
            PlotBorderColor = SKColors.DarkSlateGray
        };

        graph.AddSeries(new LineAndSymbolSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            Name = "Channel A",
            LineColor = SKColors.Crimson,
            SymbolFillColor = SKColors.Yellow
        });

        graph.AutoFitBounds();

        var scene = graph.BuildScene(800, 600);
        using var bitmap = SkiaRenderer.RenderToBitmap(scene);

        Assert.Equal(800, bitmap.Width);
        Assert.Equal(600, bitmap.Height);

        var pngBytes = SkiaRenderer.RenderToPng(scene);
        Assert.NotEmpty(pngBytes);
    }

    [Fact]
    public void PlotforgeSession_GraphApiParity_CreatesAndExportsGraph()
    {
        var session = PlotforgeSession.Create("GraphProject");
        var sheet = session.AddWorkbook("DataBook").Sheets[0];

        var xCol = session.AddNativeColumn(sheet, "Time", [0.0, 0.5, 1.0, 1.5, 2.0]);
        var yCol = session.AddNativeColumn(sheet, "Signal", [0.0, 0.8, 1.0, 0.7, 0.1]);

        var graph = session.CreateGraph("SignalGraph", "Signal vs Time");
        var series = session.AddLinePlot(graph, yCol, xCol, "Signal A", SKColors.ForestGreen);

        Assert.NotNull(graph);
        Assert.Single(graph.Series);
        Assert.Equal("Signal A", series.Name);

        var png = PlotforgeSession.RenderGraphToPng(graph, 600, 400);
        Assert.NotEmpty(png);

        // Verify audit log tracks graph and plot creation
        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
        Assert.True(session.Audit.Count >= 4);
    }
}
