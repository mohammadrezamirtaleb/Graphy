using System;
using System.IO;
using System.Linq;
using Pf.Api;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class SeriesCustomizationTests
{
    [Fact]
    public void ErrorBars_SymmetricY_ExpandsBoundsAndRendersCaps()
    {
        var xCol = new NativeColumn<double>("X", [1.0, 2.0, 3.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0, 30.0]);
        var errCol = new NativeColumn<double>("Err", [2.0, 5.0, 3.0]);

        var series = new ScatterSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            ErrorBars = new ErrorBarConfig
            {
                Direction = ErrorBarDirection.Y,
                Type = ErrorBarType.Column,
                UpperYErrorColumn = errCol,
                IsSymmetric = true,
                CapSize = 8f,
                ShowCaps = true
            }
        };

        var bounds = series.GetDataBounds();
        Assert.Equal(1.0, bounds.MinX);
        Assert.Equal(3.0, bounds.MaxX);
        Assert.Equal(8.0, bounds.MinY); // 10.0 - 2.0
        Assert.Equal(33.0, bounds.MaxY); // 30.0 + 3.0

        var transform = new CoordinateTransform(new SKRect(0, 0, 400, 300), new LinearScale(0, 5), new LinearScale(0, 40));
        var scene = series.GenerateSceneNodes(transform);
        Assert.IsType<GroupNode>(scene);

        var group = (GroupNode)scene;
        // Contains marker node and error bar path node
        Assert.True(group.Children.Count >= 2);
        var errPath = group.Children.OfType<PathNode>().FirstOrDefault();
        Assert.NotNull(errPath);
        Assert.NotNull(errPath.Path);
        Assert.False(errPath.Path.IsEmpty);
    }

    [Fact]
    public void ErrorBars_Asymmetric_ComputesSeparateUpperAndLowerBounds()
    {
        var xCol = new NativeColumn<double>("X", [1.0, 2.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0]);
        var upCol = new NativeColumn<double>("Up", [1.0, 4.0]);
        var dnCol = new NativeColumn<double>("Dn", [3.0, 2.0]);

        var series = new LineSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            ErrorBars = new ErrorBarConfig
            {
                Direction = ErrorBarDirection.Y,
                Type = ErrorBarType.Column,
                UpperYErrorColumn = upCol,
                LowerYErrorColumn = dnCol,
                IsSymmetric = false
            }
        };

        var bounds = series.GetDataBounds();
        Assert.Equal(7.0, bounds.MinY); // 10.0 - 3.0
        Assert.Equal(24.0, bounds.MaxY); // 20.0 + 4.0
    }

    [Fact]
    public void AreaFill_ToZeroBaseline_GeneratesClosedPath()
    {
        var xCol = new NativeColumn<double>("X", [0.0, 1.0, 2.0]);
        var yCol = new NativeColumn<double>("Y", [5.0, 15.0, 5.0]);

        var series = new LineSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            AreaFill = new AreaFillConfig
            {
                Mode = FillMode.ToZeroBaseline,
                FillColor = new SKColor(100, 150, 200, 120)
            }
        };

        var transform = new CoordinateTransform(new SKRect(0, 0, 500, 300), new LinearScale(0, 3), new LinearScale(0, 20));
        var scene = series.GenerateSceneNodes(transform);
        var group = Assert.IsType<GroupNode>(scene);

        var fillPathNode = group.Children.OfType<PathNode>().FirstOrDefault(p => p.FillColor.HasValue);
        Assert.NotNull(fillPathNode);
        Assert.Equal(new SKColor(100, 150, 200, 120), fillPathNode.FillColor);
        Assert.NotNull(fillPathNode.Path);
        Assert.False(fillPathNode.Path.IsEmpty);
    }

    [Fact]
    public void AreaFill_BetweenTwoSeries_FillsConfidenceBand()
    {
        var xCol = new NativeColumn<double>("X", [0.0, 1.0, 2.0]);
        var yUpper = new NativeColumn<double>("YUp", [10.0, 20.0, 15.0]);
        var yLower = new NativeColumn<double>("YDn", [8.0, 16.0, 12.0]);

        var lowerSeries = new LineSeries { XColumn = xCol, YColumn = yLower };
        var upperSeries = new LineSeries
        {
            XColumn = xCol,
            YColumn = yUpper,
            AreaFill = new AreaFillConfig
            {
                Mode = FillMode.BetweenSeries,
                BetweenWithSeries = lowerSeries,
                FillColor = new SKColor(50, 200, 50, 80)
            }
        };

        var transform = new CoordinateTransform(new SKRect(0, 0, 500, 300), new LinearScale(0, 3), new LinearScale(0, 25));
        var scene = upperSeries.GenerateSceneNodes(transform);
        var group = Assert.IsType<GroupNode>(scene);

        var fillPathNode = group.Children.OfType<PathNode>().FirstOrDefault(p => p.FillColor.HasValue);
        Assert.NotNull(fillPathNode);
        Assert.Equal(new SKColor(50, 200, 50, 80), fillPathNode.FillColor);
        Assert.False(fillPathNode.Path!.IsEmpty);
    }

    [Fact]
    public void Colormap_ViridisAndPlasma_InterpolatesSmoothly()
    {
        var viridis = Colormap.Viridis;
        Assert.Equal("Viridis", viridis.Name);

        var c0 = viridis.Map(0.0, 0.0, 100.0);
        var c50 = viridis.Map(50.0, 0.0, 100.0);
        var c100 = viridis.Map(100.0, 0.0, 100.0);

        Assert.NotEqual(c0, c100);
        Assert.NotEqual(c0, c50);
        Assert.NotEqual(c50, c100);

        var samples = viridis.Sample(5);
        Assert.Equal(5, samples.Length);
        Assert.Equal(c0, samples[0]);
        Assert.Equal(c100, samples[4]);

        var plasma = Colormap.Get("Plasma");
        Assert.Equal("Plasma", plasma.Name);
    }

    [Fact]
    public void ScatterSeries_WithColormap_GroupsMarkersByColor()
    {
        var xCol = new NativeColumn<double>("X", [1.0, 2.0, 3.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0, 30.0]);
        var cCol = new NativeColumn<double>("ColorMetric", [0.0, 50.0, 100.0]);

        var series = new ScatterSeries
        {
            XColumn = xCol,
            YColumn = yCol,
            ColorColumn = cCol,
            Colormap = Colormap.Turbo
        };

        var transform = new CoordinateTransform(new SKRect(0, 0, 500, 300), new LinearScale(0, 4), new LinearScale(0, 35));
        var scene = series.GenerateSceneNodes(transform);
        var group = Assert.IsType<GroupNode>(scene);

        var markerNodes = group.Children.OfType<MarkerNode>().ToList();
        Assert.Equal(3, markerNodes.Count);
        // Each marker node has a distinct mapped Turbo color
        Assert.NotEqual(markerNodes[0].FillColor, markerNodes[1].FillColor);
        Assert.NotEqual(markerNodes[1].FillColor, markerNodes[2].FillColor);
    }

    [Fact]
    public void CategoricalMapping_AssignsDistinctStylesToGroups()
    {
        var mapping = new CategoricalMapping();
        var styleA = mapping.GetStyle("Control");
        var styleB = mapping.GetStyle("Treatment-1");
        var styleA2 = mapping.GetStyle("Control");

        Assert.Equal(styleA.Color, styleA2.Color);
        Assert.Equal(styleA.Shape, styleA2.Shape);
        Assert.NotEqual(styleA.Color, styleB.Color);
        Assert.NotEqual(styleA.Shape, styleB.Shape);
    }

    [Fact]
    public void Commands_UndoRedoAndRepeat_ErrorBarsAndFill()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("SeriesGraph");
        session.Project.RootFolder.AddItem(graph);

        var series = new LineSeries { Name = "TestSeries" };
        graph.AddSeries(series);

        var newErr = new ErrorBarConfig
        {
            Direction = ErrorBarDirection.Y,
            Type = ErrorBarType.Percentage,
            Value = 10.0,
            CapSize = 5f
        };

        session.SetErrorBars(series, newErr);

        Assert.Equal(ErrorBarDirection.Y, series.ErrorBars.Direction);
        Assert.Equal(10.0, series.ErrorBars.Value);

        session.Undo();
        Assert.Equal(ErrorBarDirection.None, series.ErrorBars.Direction);

        session.Redo();
        Assert.Equal(ErrorBarDirection.Y, series.ErrorBars.Direction);

        // Repeat Last Action on another series
        var otherSeries = new LineSeries { Name = "OtherSeries" };
        graph.AddSeries(otherSeries);
        var repeated = session.RepeatLastAction(otherSeries);
        Assert.NotNull(repeated);
        Assert.Equal(ErrorBarDirection.Y, otherSeries.ErrorBars.Direction);
        Assert.Equal(10.0, otherSeries.ErrorBars.Value);
    }

    [Fact]
    public void Api_SetErrorBarsAndAreaFill_CreatesAuditLogEntries()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("CustomGraph");
        session.Project.RootFolder.AddItem(graph);

        var lineSeries = new LineSeries { Name = "SignalSeries" };
        graph.AddSeries(lineSeries);

        session.SetErrorBars(lineSeries, new ErrorBarConfig
        {
            Direction = ErrorBarDirection.Y,
            Type = ErrorBarType.Percentage,
            Value = 5.0
        });

        session.SetAreaFill(lineSeries, new AreaFillConfig
        {
            Mode = FillMode.ToZeroBaseline,
            FillColor = new SKColor(0, 0, 255, 100)
        });

        Assert.Equal(ErrorBarDirection.Y, lineSeries.ErrorBars.Direction);
        Assert.Equal(FillMode.ToZeroBaseline, lineSeries.AreaFill.Mode);

        var verification = session.VerifyAuditLog();
        Assert.True(verification.IsValid);
        Assert.True(session.Audit.Entries.Count >= 2);
    }
}
