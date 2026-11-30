using System;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class GraphInspectorTests
{
    private static GraphModel CreateSampleGraph()
    {
        var xCol = new NativeColumn<double>("X", [1.0, 2.0, 3.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0, 30.0]);

        var graph = new GraphModel("TestGraph")
        {
            Title = "Initial Title"
        };
        graph.AddSeries(new LineSeries
        {
            Name = "S1",
            XColumn = xCol,
            YColumn = yCol,
            Color = SKColors.Blue,
            StrokeWidth = 1.5f
        });
        graph.AddSeries(new LineSeries
        {
            Name = "S2",
            XColumn = xCol,
            YColumn = yCol,
            Color = SKColors.Green,
            StrokeWidth = 1.0f
        });
        return graph;
    }

    [Fact]
    public void SetObjectPropertyCommand_ChangesGraphTitle_AndUndoRestores()
    {
        var graph = CreateSampleGraph();
        var cmdManager = new CommandManager();

        var cmd = new SetObjectPropertyCommand(graph, nameof(GraphModel.Title), "New Publication Title");
        cmdManager.Execute(cmd);

        Assert.Equal("New Publication Title", graph.Title);

        cmdManager.Undo();
        Assert.Equal("Initial Title", graph.Title);

        cmdManager.Redo();
        Assert.Equal("New Publication Title", graph.Title);
    }

    [Fact]
    public void SetObjectPropertyCommand_ChangesAxisProperties()
    {
        var graph = CreateSampleGraph();
        var cmdManager = new CommandManager();

        var cmd = new SetObjectPropertyCommand(graph.BottomAxis, nameof(Axis.LineWidth), 3.2f);
        cmdManager.Execute(cmd);
        Assert.Equal(3.2f, graph.BottomAxis.LineWidth);

        cmdManager.Undo();
        Assert.Equal(1.2f, graph.BottomAxis.LineWidth);
    }

    [Fact]
    public void SetObjectPropertyCommand_ChangesSeriesProperties()
    {
        var graph = CreateSampleGraph();
        var series = (LineSeries)graph.Series[0];
        var cmdManager = new CommandManager();

        var cmd = new SetObjectPropertyCommand(series, nameof(LineSeries.StrokeWidth), 4.5f);
        cmdManager.Execute(cmd);
        Assert.Equal(4.5f, series.StrokeWidth);

        cmdManager.Undo();
        Assert.Equal(1.5f, series.StrokeWidth);
    }

    [Fact]
    public void SetObjectPropertyCommand_TryMerge_MergesConsecutiveEdits()
    {
        var graph = CreateSampleGraph();
        var cmdManager = new CommandManager();

        cmdManager.Execute(new SetObjectPropertyCommand(graph, nameof(GraphModel.Title), "Draft 1"));
        cmdManager.Execute(new SetObjectPropertyCommand(graph, nameof(GraphModel.Title), "Draft 2"));
        cmdManager.Execute(new SetObjectPropertyCommand(graph, nameof(GraphModel.Title), "Final"));

        Assert.Equal("Final", graph.Title);

        // All merged into a single undo step
        cmdManager.Undo();
        Assert.Equal("Initial Title", graph.Title);
    }

    [Fact]
    public void SetObjectPropertyCommand_RepeatsOnAnotherElement()
    {
        var graph = CreateSampleGraph();
        var s1 = (LineSeries)graph.Series[0];
        var s2 = (LineSeries)graph.Series[1];
        var cmdManager = new CommandManager();

        cmdManager.Execute(new SetObjectPropertyCommand(s1, nameof(LineSeries.StrokeWidth), 5.0f));
        Assert.Equal(5.0f, s1.StrokeWidth);

        var repeated = cmdManager.RepeatLastAction(s2);
        Assert.NotNull(repeated);
        Assert.Equal(5.0f, s2.StrokeWidth);
    }

    [Fact]
    public void FormatPainter_CopiesAndPastesSeriesStyle()
    {
        var graph = CreateSampleGraph();
        var s1 = (LineSeries)graph.Series[0];
        var s2 = (LineSeries)graph.Series[1];
        var cmdManager = new CommandManager();

        s1.Color = SKColors.Red;
        s1.StrokeWidth = 3.5f;

        var painter = new FormatPainter();
        painter.CopyFormat(s1);
        Assert.True(painter.HasFormat);
        Assert.True(painter.CanApplyTo(s2));

        var applyCmd = painter.CreateApplyCommand(s2);
        cmdManager.Execute(applyCmd);

        Assert.Equal(SKColors.Red, s2.Color);
        Assert.Equal(3.5f, s2.StrokeWidth);

        // Undo restores original green color and 1.0f width
        cmdManager.Undo();
        Assert.Equal(SKColors.Green, s2.Color);
        Assert.Equal(1.0f, s2.StrokeWidth);
    }

    [Fact]
    public void FormatPainter_CopiesAndPastesAxisStyle()
    {
        var graph = CreateSampleGraph();
        var bottom = graph.BottomAxis;
        var left = graph.LeftAxis;
        var cmdManager = new CommandManager();

        bottom.MajorTickLength = 10f;
        bottom.ShowMajorGrid = true;
        bottom.MajorGridColor = SKColors.DarkGray;

        var painter = new FormatPainter();
        painter.CopyFormat(bottom);
        Assert.True(painter.CanApplyTo(left));

        var cmd = painter.CreateApplyCommand(left);
        cmdManager.Execute(cmd);

        Assert.Equal(10f, left.MajorTickLength);
        Assert.True(left.ShowMajorGrid);
        Assert.Equal(SKColors.DarkGray, left.MajorGridColor);

        cmdManager.Undo();
        Assert.False(left.ShowMajorGrid);
        Assert.Equal(6f, left.MajorTickLength);
    }

    [Fact]
    public void PlotforgeSession_FormatPainterAndProperties_AuditLogged()
    {
        var session = new PlotforgeSession("InspectorSession");
        var graph = CreateSampleGraph();
        session.Project.RootFolder.AddItem(graph);

        session.SetObjectProperty(graph, nameof(GraphModel.Title), "Audited Title");
        Assert.Equal("Audited Title", graph.Title);

        var s1 = graph.Series[0];
        var s2 = graph.Series[1];

        session.CopyFormat(s1);
        session.ApplyFormat(s2);

        var verification = session.VerifyAuditLog();
        Assert.True(verification.IsValid);
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "SetObjectProperty");
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "CopyFormat");
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "ApplyFormat");
    }
}
