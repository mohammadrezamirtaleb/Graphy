using System;
using System.Collections.Generic;
using System.Linq;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class MultiPanelLayoutTests
{
    [Fact]
    public void MultiPanelLayout_2x2Grid_CalculatesNonOverlappingBounds()
    {
        var graph = new GraphModel("2x2Figure");
        var config = new MultiPanelGridConfig
        {
            Rows = 2,
            Columns = 2,
            LeftMargin = 0.1f,
            RightMargin = 0.05f,
            TopMargin = 0.08f,
            BottomMargin = 0.08f,
            HorizontalGap = 0.05f,
            VerticalGap = 0.06f,
            LetteringFormat = PanelLetteringFormat.LowerParens
        };

        MultiPanelLayout.ApplyGridLayout(graph, config);

        Assert.Equal(4, graph.Layers.Count);

        var pA = graph.Layers[0].NormalizedBounds;
        var pB = graph.Layers[1].NormalizedBounds;
        var pC = graph.Layers[2].NormalizedBounds;
        var pD = graph.Layers[3].NormalizedBounds;

        // Verify row 0 (A and B)
        Assert.Equal(0.1f, pA.Left, 2);
        Assert.Equal(0.08f, pA.Top, 2);
        Assert.True(pA.Right < pB.Left); // Gap between A and B
        Assert.Equal(0.95f, pB.Right, 2);

        // Verify row 1 (C and D)
        Assert.True(pA.Bottom < pC.Top); // Gap between A and C
        Assert.Equal(pA.Left, pC.Left, 2);
        Assert.Equal(pB.Left, pD.Left, 2);
        Assert.Equal(0.92f, pC.Bottom, 2);

        // Verify lettering
        Assert.Equal("(a)", graph.Layers[0].PanelLabel);
        Assert.Equal("(b)", graph.Layers[1].PanelLabel);
        Assert.Equal("(c)", graph.Layers[2].PanelLabel);
        Assert.Equal("(d)", graph.Layers[3].PanelLabel);
    }

    [Theory]
    [InlineData(0, PanelLetteringFormat.LowerParens, "(a)")]
    [InlineData(1, PanelLetteringFormat.LowerParens, "(b)")]
    [InlineData(0, PanelLetteringFormat.UpperParens, "(A)")]
    [InlineData(2, PanelLetteringFormat.UpperBold, "C")]
    [InlineData(3, PanelLetteringFormat.LowerBold, "d")]
    public void FormatPanelLetter_ProducesCorrectFormat(int index, PanelLetteringFormat format, string expected)
    {
        string actual = MultiPanelLayout.FormatPanelLetter(index, format);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void MultiPanelLayout_StackedSharedX_LinksAxesAndHidesUpperTicks()
    {
        var graph = new GraphModel("StackedFigure");
        // Create 3 layers
        graph.AddLayer(new GraphLayer("Layer 2"));
        graph.AddLayer(new GraphLayer("Layer 3"));
        Assert.Equal(3, graph.Layers.Count);

        // Stacked shared X
        MultiPanelLayout.ApplyStackedSharedX(graph, PanelLetteringFormat.LowerParens, verticalGap: 0.02f);

        var topLayer = graph.Layers[0];
        var midLayer = graph.Layers[1];
        var bottomLayer = graph.Layers[2];

        // Upper panels hide bottom tick labels and title
        Assert.False(topLayer.BottomAxis.ShowTickLabels);
        Assert.Equal(string.Empty, topLayer.BottomAxis.Title);
        Assert.NotNull(topLayer.BottomAxis.Linkage);
        Assert.Same(bottomLayer.BottomAxis, topLayer.BottomAxis.Linkage.MasterAxis);

        Assert.False(midLayer.BottomAxis.ShowTickLabels);
        Assert.Equal(string.Empty, midLayer.BottomAxis.Title);
        Assert.NotNull(midLayer.BottomAxis.Linkage);
        Assert.Same(bottomLayer.BottomAxis, midLayer.BottomAxis.Linkage.MasterAxis);

        // Bottom panel retains bottom tick labels
        Assert.True(bottomLayer.BottomAxis.ShowTickLabels);
        Assert.Null(bottomLayer.BottomAxis.Linkage);

        // Zooming master axis updates slave axes
        bottomLayer.BottomAxis.Scale.Min = 100.0;
        bottomLayer.BottomAxis.Scale.Max = 500.0;
        graph.SyncLinkedAxes();

        Assert.Equal(100.0, topLayer.BottomAxis.Scale.Min);
        Assert.Equal(500.0, topLayer.BottomAxis.Scale.Max);
        Assert.Equal(100.0, midLayer.BottomAxis.Scale.Min);
        Assert.Equal(500.0, midLayer.BottomAxis.Scale.Max);
    }

    [Fact]
    public void MultiPanelLayout_MergedCells_SpanningRowsAndCols()
    {
        var graph = new GraphModel("AsymmetricFigure");
        // Panel 0: left side spanning 2 rows
        // Panel 1: top right
        // Panel 2: bottom right
        var cells = new List<PanelCellDefinition>
        {
            new(row: 0, col: 0, rowSpan: 2, colSpan: 1),
            new(row: 0, col: 1, rowSpan: 1, colSpan: 1),
            new(row: 1, col: 1, rowSpan: 1, colSpan: 1)
        };

        var config = new MultiPanelGridConfig
        {
            Rows = 2,
            Columns = 2,
            Cells = cells,
            LetteringFormat = PanelLetteringFormat.UpperBold
        };

        MultiPanelLayout.ApplyGridLayout(graph, config);
        Assert.Equal(3, graph.Layers.Count);

        var pA = graph.Layers[0].NormalizedBounds;
        var pB = graph.Layers[1].NormalizedBounds;
        var pC = graph.Layers[2].NormalizedBounds;

        // Panel A height spans both rows
        Assert.True(pA.Height > pB.Height * 1.5f);
        Assert.Equal("A", graph.Layers[0].PanelLabel);
        Assert.Equal("B", graph.Layers[1].PanelLabel);
        Assert.Equal("C", graph.Layers[2].PanelLabel);

        // Render scene
        var scene = graph.BuildScene(1000f, 800f);
        Assert.NotNull(scene);
        Assert.True(scene.Root.Children.Count > 0);
    }

    [Fact]
    public void MultiPanelCommands_SupportUndoRedoAndRepeatLastAction()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("CommandTest");
        session.Project.RootFolder.AddItem(graph);

        var config = new MultiPanelGridConfig
        {
            Rows = 2,
            Columns = 2,
            LetteringFormat = PanelLetteringFormat.LowerParens
        };

        session.ArrangeMultiPanel(graph, config);
        Assert.Equal(4, graph.Layers.Count);
        Assert.Equal("(a)", graph.Layers[0].PanelLabel);

        // Undo
        session.Undo();
        Assert.Null(graph.Layers[0].PanelLabel);

        // Redo
        session.Redo();
        Assert.Equal("(a)", graph.Layers[0].PanelLabel);

        // Repeat last action on another graph
        var graph2 = new GraphModel("TargetGraph");
        session.Project.RootFolder.AddItem(graph2);
        var repeated = session.RepeatLastAction(graph2);
        Assert.NotNull(repeated);
        Assert.Equal(4, graph2.Layers.Count);
        Assert.Equal("(a)", graph2.Layers[0].PanelLabel);

        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
    }

    [Fact]
    public void Api_SetAutoLettering_UpdatesAllLayers()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("LetteringTest");
        graph.AddLayer(new GraphLayer("L2"));
        graph.AddLayer(new GraphLayer("L3"));

        session.SetAutoLettering(graph, PanelLetteringFormat.UpperParens, PanelLabelPlacement.OutsideTopLeft);
        Assert.Equal("(A)", graph.Layers[0].PanelLabel);
        Assert.Equal("(B)", graph.Layers[1].PanelLabel);
        Assert.Equal("(C)", graph.Layers[2].PanelLabel);
        Assert.Equal(PanelLabelPlacement.OutsideTopLeft, graph.Layers[0].PanelLabelPlacement);

        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
    }
}
