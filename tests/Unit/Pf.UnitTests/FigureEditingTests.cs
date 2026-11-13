using System;
using Pf.Api;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public sealed class FigureEditingTests
{
    [Fact]
    public void FigurePicking_UsesRenderedGeometryAndClip()
    {
        using var path = new SKPath();
        path.MoveTo(10, 10);
        path.LineTo(90, 90);
        var node = new PathNode { Path = path, StrokeColor = SKColors.Black, ClipBounds = new SKRect(0, 0, 80, 80) };
        Assert.True(FigureHitTesting.Contains(node, new SKPoint(45, 48)));
        Assert.False(FigureHitTesting.Contains(node, new SKPoint(15, 75)));
        Assert.False(FigureHitTesting.Contains(node, new SKPoint(85, 85)));
    }

    [Fact]
    public void FigureEdits_UseUndoAndRejectInvalidRanges()
    {
        var session = PlotforgeSession.Create();
        var graph = session.CreateGraph("Editable");
        var original = graph.PlotAreaColor;
        session.SetObjectProperty(graph, nameof(GraphModel.PlotAreaColor), "#FF0000");
        Assert.Equal(SKColors.Red, graph.PlotAreaColor);
        session.Commands.Undo();
        Assert.Equal(original, graph.PlotAreaColor);

        var scale = graph.BottomAxis.Scale;
        Assert.Throws<ArgumentOutOfRangeException>(() => session.SetObjectProperty(scale, nameof(IScale.Min), "100"));
        Assert.Equal(0, scale.Min);
    }
}
