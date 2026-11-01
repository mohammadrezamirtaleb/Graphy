using System;
using System.Linq;
using Pf.Api;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class ThemesAndTemplatesTests
{
    [Fact]
    public void NatureTheme_AppliesNaturePublicationStandards()
    {
        var graph = new GraphModel("NaturePlot");
        var xCol = new NativeColumn<double>("X", [1.0, 2.0, 3.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0, 30.0]);
        var series = new LineSeries { XColumn = xCol, YColumn = yCol };
        graph.AddSeries(series);

        var nature = GraphTheme.Nature;
        nature.Apply(graph);

        Assert.Equal("Arial", graph.TitleFontFamily);
        Assert.Equal(10f, graph.TitleFontSize);
        Assert.Null(graph.PlotBorderColor); // Unboxed
        Assert.Equal(0f, graph.PlotBorderWidth);

        Assert.False(graph.BottomAxis.ShowMajorGrid);
        Assert.Equal(TickDirection.Inside, graph.BottomAxis.TickDirection);
        Assert.Equal(8.5f, graph.BottomAxis.TitleFontSize);
        Assert.Equal(7.5f, graph.BottomAxis.TickLabelFontSize);

        // First Nature palette color (#E64B35 -> RGB: 230, 75, 53)
        Assert.Equal(new SKColor(230, 75, 53), series.Color);
        Assert.Equal(1.5f, series.StrokeWidth);
    }

    [Fact]
    public void ScienceTheme_AppliesFramedBoxAndInsideTicks()
    {
        var graph = new GraphModel("SciencePlot");
        var xCol = new NativeColumn<double>("X", [1.0, 2.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0]);
        var series = new ScatterSeries { XColumn = xCol, YColumn = yCol };
        graph.AddSeries(series);

        var science = GraphTheme.Science;
        science.Apply(graph);

        Assert.Equal(SKColors.Black, graph.PlotBorderColor);
        Assert.Equal(1f, graph.PlotBorderWidth);
        Assert.True(graph.BottomAxis.ShowOppositeLine);
        Assert.True(graph.BottomAxis.ShowOppositeTicks);
        Assert.Equal(TickDirection.Inside, graph.BottomAxis.TickDirection);

        // First Science color (#3B4992 -> RGB: 59, 73, 146)
        Assert.Equal(new SKColor(59, 73, 146), series.FillColor);
        Assert.Equal(5f, series.Size);
    }

    [Fact]
    public void DarkTheme_AppliesDarkCanvasAndHighContrastPalette()
    {
        var graph = new GraphModel("DarkPlot");
        var xCol = new NativeColumn<double>("X", [1.0, 2.0]);
        var yCol = new NativeColumn<double>("Y", [5.0, 10.0]);
        var series = new LineSeries { XColumn = xCol, YColumn = yCol };
        graph.AddSeries(series);

        var dark = GraphTheme.Dark;
        dark.Apply(graph);

        Assert.Equal(new SKColor(30, 30, 30), graph.BackgroundColor);
        Assert.Equal(new SKColor(40, 40, 40), graph.PlotAreaColor);
        Assert.Equal(new SKColor(220, 220, 220), graph.BottomAxis.LineColor);

        // Bright neon/pastel series color
        Assert.Equal(new SKColor(80, 175, 255), series.Color);
    }

    [Fact]
    public void ColorblindSafeTheme_AppliesOkabeItoPaletteAndDistinctMarkers()
    {
        var graph = new GraphModel("CbfPlot");
        var xCol = new NativeColumn<double>("X", [1.0, 2.0]);
        for (int i = 0; i < 3; i++)
        {
            var yCol = new NativeColumn<double>($"Y{i}", [i * 1.0, (i + 1) * 2.0]);
            graph.AddSeries(new ScatterSeries { XColumn = xCol, YColumn = yCol });
        }

        var cbf = GraphTheme.ColorblindSafe;
        cbf.Apply(graph);

        var s0 = (ScatterSeries)graph.Series[0];
        var s1 = (ScatterSeries)graph.Series[1];
        var s2 = (ScatterSeries)graph.Series[2];

        // Okabe-Ito first colors: Orange #E69F00, SkyBlue #56B4E9, BluishGreen #009E73
        Assert.Equal(new SKColor(230, 159, 0), s0.FillColor);
        Assert.Equal(new SKColor(86, 180, 233), s1.FillColor);
        Assert.Equal(new SKColor(0, 158, 115), s2.FillColor);

        // Distinct marker shapes for colorblind accessibility
        Assert.Equal(MarkerShape.Circle, s0.Shape);
        Assert.Equal(MarkerShape.Square, s1.Shape);
        Assert.Equal(MarkerShape.Diamond, s2.Shape);
    }

    [Fact]
    public void GrayscalePrintTheme_UsesMonochromePatterns()
    {
        var graph = new GraphModel("MonoPlot");
        var xCol = new NativeColumn<double>("X", [0.0, 1.0]);
        for (int i = 0; i < 2; i++)
        {
            var yCol = new NativeColumn<double>($"Y{i}", [i * 1.0, i * 2.0]);
            graph.AddSeries(new LineSeries { XColumn = xCol, YColumn = yCol });
        }

        var mono = GraphTheme.GrayscalePrint;
        mono.Apply(graph);

        var l0 = (LineSeries)graph.Series[0];
        var l1 = (LineSeries)graph.Series[1];

        Assert.Equal(SKColors.Black, l0.Color);
        Assert.Equal(LinePattern.Solid, l0.Pattern);

        Assert.Equal(new SKColor(80, 80, 80), l1.Color);
        Assert.Equal(LinePattern.Dash, l1.Pattern);
    }

    [Fact]
    public void GraphTheme_Registry_ContainsAllTenStandardThemes()
    {
        Assert.Equal(10, GraphTheme.AllNames.Count);
        foreach (var name in GraphTheme.AllNames)
        {
            var theme = GraphTheme.Get(name);
            Assert.NotNull(theme);
            Assert.False(string.IsNullOrEmpty(theme.Name));
        }
    }

    [Fact]
    public void ApplyThemeCommand_SupportsUndoRedoAndRepeat()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("TestGraph") { BackgroundColor = SKColors.AliceBlue };
        session.Project.RootFolder.AddItem(graph);

        session.ApplyTheme(graph, "Nature");
        Assert.Null(graph.PlotBorderColor);

        session.Undo();
        Assert.Equal(SKColors.AliceBlue, graph.BackgroundColor);

        session.Redo();
        Assert.Null(graph.PlotBorderColor);

        // Repeat on another graph
        var graph2 = new GraphModel("TargetGraph");
        session.Project.RootFolder.AddItem(graph2);
        var repeated = session.RepeatLastAction(graph2);
        Assert.NotNull(repeated);
        Assert.Null(graph2.PlotBorderColor);
    }

    [Fact]
    public void Templates_SaveAndApply_PreservesThemeSettings()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("SourceGraph")
        {
            BackgroundColor = SKColors.MintCream,
            TitleFontSize = 19f
        };
        session.Project.RootFolder.AddItem(graph);

        var template = session.SaveTemplate(graph, "MintStyle", "Biomedical");
        Assert.Equal("MintStyle", template.Name);
        Assert.Equal("Biomedical", template.Category);

        var targetGraph = new GraphModel("NewGraph");
        session.Project.RootFolder.AddItem(targetGraph);
        session.ApplyTemplate(targetGraph, template);

        Assert.Equal(SKColors.MintCream, targetGraph.BackgroundColor);
        Assert.Equal(19f, targetGraph.TitleFontSize);

        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
        Assert.True(session.Audit.Entries.Count >= 2);
    }
}
