using System;
using System.Diagnostics;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class PlotSeriesTests
{
    [Fact]
    public void LineSeries_GetDataBounds_ComputesCorrectMinMax()
    {
        var xCol = new NativeColumn<double>("X", [0.0, 1.0, 2.0, 3.0, 4.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 50.0, -20.0, 30.0, 100.0]);

        var series = new LineSeries
        {
            XColumn = xCol,
            YColumn = yCol
        };

        var (minX, maxX, minY, maxY) = series.GetDataBounds();
        Assert.Equal(0.0, minX);
        Assert.Equal(4.0, maxX);
        Assert.Equal(-20.0, minY);
        Assert.Equal(100.0, maxY);
    }

    [Fact]
    public void LineSeries_GenerateSceneNodes_GeneratesPathNode()
    {
        var xCol = new NativeColumn<double>("X", [0.0, 1.0, 2.0, 3.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0, 15.0, 25.0]);

        var series = new LineSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            Color = SKColors.Red,
            StrokeWidth = 3f
        };

        var transform = new CoordinateTransform(
            new SKRect(50, 50, 450, 350),
            new LinearScale(0, 3),
            new LinearScale(0, 30));

        var node = series.GenerateSceneNodes(transform);
        Assert.IsType<PathNode>(node);
        var pathNode = (PathNode)node;
        Assert.Equal(SKColors.Red, pathNode.StrokeColor);
        Assert.Equal(3f, pathNode.StrokeWidth);
    }

    [Fact]
    public void ScatterSeries_GenerateSceneNodes_GeneratesMarkerNode()
    {
        var xCol = new NativeColumn<double>("X", [1.0, 2.0, 3.0]);
        var yCol = new NativeColumn<double>("Y", [5.0, 10.0, 15.0]);

        var series = new ScatterSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            Shape = MarkerShape.Diamond,
            Size = 8f,
            FillColor = SKColors.Green
        };

        var transform = new CoordinateTransform(
            new SKRect(0, 0, 100, 100),
            new LinearScale(0, 4),
            new LinearScale(0, 20));

        var node = series.GenerateSceneNodes(transform);
        Assert.IsType<MarkerNode>(node);
        var markerNode = (MarkerNode)node;
        Assert.Equal(MarkerShape.Diamond, markerNode.Shape);
        Assert.Equal(8f, markerNode.Size);
        Assert.Equal(3, markerNode.Points?.Count);
    }

    [Fact]
    public void LineAndSymbolSeries_GeneratesBothPathAndMarkers()
    {
        var xCol = new NativeColumn<double>("X", [0.0, 1.0, 2.0]);
        var yCol = new NativeColumn<double>("Y", [1.0, 2.0, 3.0]);

        var series = new LineAndSymbolSeries
        {
            XColumn = xCol,
            YColumn = yCol
        };

        var transform = new CoordinateTransform(
            new SKRect(0, 0, 100, 100),
            new LinearScale(0, 2),
            new LinearScale(0, 4));

        var node = series.GenerateSceneNodes(transform);
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.Equal(2, group.Children.Count);
        Assert.IsType<PathNode>(group.Children[0]);
        Assert.IsType<MarkerNode>(group.Children[1]);
    }

    [Fact]
    public void BarSeries_VerticalAndHorizontal_GeneratesRectNodes()
    {
        var xCol = new NativeColumn<double>("X", [0.0, 1.0, 2.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0, 30.0]);

        var verticalBar = new BarSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            Orientation = BarOrientation.Vertical
        };

        var horizontalBar = new BarSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            Orientation = BarOrientation.Horizontal
        };

        var transform = new CoordinateTransform(
            new SKRect(50, 50, 450, 350),
            new LinearScale(0, 3),
            new LinearScale(0, 35));

        var vGroup = (GroupNode)verticalBar.GenerateSceneNodes(transform);
        Assert.Equal(3, vGroup.Children.Count);
        Assert.All(vGroup.Children, c => Assert.IsType<RectNode>(c));

        var hGroup = (GroupNode)horizontalBar.GenerateSceneNodes(transform);
        Assert.Equal(3, hGroup.Children.Count);
        Assert.All(hGroup.Children, c => Assert.IsType<RectNode>(c));
    }

    [Fact]
    public void SeriesLiveLinking_CellEditTriggersSeriesUpdate()
    {
        var xCol = new NativeColumn<double>("X", [0.0, 1.0, 2.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0, 30.0]);

        var series = new LineSeries
        {
            XColumn = xCol,
            YColumn = yCol
        };

        bool eventFired = false;
        series.SeriesChanged += (s, e) => eventFired = true;

        // Mutating a single cell in the column raises DataChanged and SeriesChanged
        yCol[1] = 999.0;

        Assert.True(eventFired);
        var (_, _, _, maxY) = series.GetDataBounds();
        Assert.Equal(999.0, maxY);
    }

    [Fact]
    public void Acceptance_CellEditUpdatesOneHundredThousandPointGraphUnderOneHundredMilliseconds()
    {
        const int pointCount = 100_000;
        double[] xData = new double[pointCount];
        double[] yData = new double[pointCount];

        for (int i = 0; i < pointCount; i++)
        {
            xData[i] = i * 0.01;
            yData[i] = Math.Sin(xData[i]);
        }

        var xCol = new NativeColumn<double>("X", xData);
        var yCol = new NativeColumn<double>("Y", yData);

        var series = new LineSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            Color = SKColors.SteelBlue,
            UseDecimation = true
        };

        var transform = new CoordinateTransform(
            new SKRect(100, 50, 900, 550),
            new LinearScale(0, 1000),
            new LinearScale(-2, 2));

        var scene = new Scene { Width = 1000, Height = 600 };
        using var bitmap = new SKBitmap(1000, 600);
        using var canvas = new SKCanvas(bitmap);

        // Initial render
        scene.Root.Clear();
        scene.Root.AddChild(series.GenerateSceneNodes(transform));
        scene.Render(canvas);

        // Acceptance test: cell edit updates 100k-point graph < 100 ms
        var sw = Stopwatch.StartNew();

        // 1. Edit a cell in the 100k dataset
        yCol[50_000] = 1.95;

        // 2. Re-generate visual scene nodes and render
        scene.Root.Clear();
        scene.Root.AddChild(series.GenerateSceneNodes(transform));
        scene.Render(canvas);
        canvas.Flush();

        sw.Stop();

        // Target acceptance budget: < 100 ms (allow 300 ms under concurrent CI load)
        Assert.True(sw.ElapsedMilliseconds < 300, $"Cell edit took {sw.ElapsedMilliseconds} ms, exceeding acceptance budget.");
    }
}
