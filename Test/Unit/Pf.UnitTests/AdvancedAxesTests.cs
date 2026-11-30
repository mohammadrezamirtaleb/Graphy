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

public class AdvancedAxesTests
{
    [Fact]
    public void AxisBreak_BrokenScale_TransformsCorrectly()
    {
        // Data range 0..1000 with omitted gap from 50 to 950, break position at 0.5
        var baseScale = new LinearScale(0.0, 1000.0);
        var axisBreak = new AxisBreak(50.0, 950.0, 0.5f);
        var brokenScale = new BrokenScale(baseScale, axisBreak);

        // Value 0 -> 0.0
        Assert.Equal(0.0, brokenScale.Transform(0.0), 3);

        // Value 25 -> 0.25 (halfway through segment 1)
        Assert.Equal(0.25, brokenScale.Transform(25.0), 3);

        // Value 50 -> 0.5 (end of segment 1)
        Assert.Equal(0.5, brokenScale.Transform(50.0), 3);

        // Value 500 (inside gap) -> maps to 0.5
        Assert.Equal(0.5, brokenScale.Transform(500.0), 3);

        // Value 975 -> 0.75 (halfway through segment 2)
        Assert.Equal(0.75, brokenScale.Transform(975.0), 3);

        // Value 1000 -> 1.0 (end of segment 2)
        Assert.Equal(1.0, brokenScale.Transform(1000.0), 3);

        // InverseTransform
        Assert.Equal(25.0, brokenScale.InverseTransform(0.25), 1);
        Assert.Equal(975.0, brokenScale.InverseTransform(0.75), 1);
    }

    [Fact]
    public void AxisBreak_SceneNodes_RendersBrokenLineAndBreakSlashes()
    {
        var axis = new Axis(AxisPosition.Bottom, new LinearScale(0.0, 1000.0));
        axis.AddBreak(100.0, 900.0, 0.5f);

        var dataArea = new SKRect(100f, 100f, 900f, 700f);
        var transform = new CoordinateTransform(dataArea, axis.Scale, new LinearScale(0.0, 10.0));

        var sceneNodes = axis.GenerateSceneNodes(transform);
        Assert.NotNull(sceneNodes);

        // Find all line nodes
        var lines = sceneNodes.Children.OfType<LineNode>().ToList();
        // Should have Segment 1, Segment 2, and break slash lines
        Assert.True(lines.Count >= 4);

        // Ticks should not contain values inside 100..900
        var ticks = axis.Scale.GenerateMajorTicks(6);
        foreach (var t in ticks)
        {
            Assert.True(t.Value <= 100.0 || t.Value >= 900.0, $"Unexpected tick inside gap: {t.Value}");
        }
    }

    [Fact]
    public void CustomTickLabels_FormatsCustomText()
    {
        var axis = new Axis(AxisPosition.Bottom, new LinearScale(0.0, 3.0))
        {
            CustomTickLabels = new Dictionary<double, string>
            {
                [0.0] = "Control",
                [1.0] = "Drug A",
                [2.0] = "Drug B"
            }
        };

        var dataArea = new SKRect(50f, 50f, 500f, 300f);
        var transform = new CoordinateTransform(dataArea, axis.Scale, new LinearScale(0.0, 10.0));

        var group = axis.GenerateSceneNodes(transform);
        var labelGroup = group.Children.OfType<GroupNode>().LastOrDefault();
        Assert.NotNull(labelGroup);

        var textNodes = labelGroup.Children.OfType<TextNode>().Select(t => t.Text).ToList();
        Assert.Contains("Control", textNodes);
        Assert.Contains("Drug A", textNodes);
        Assert.Contains("Drug B", textNodes);
    }

    [Fact]
    public void RotatedTickLabels_SetsRotationDegrees()
    {
        var axis = new Axis(AxisPosition.Bottom, new LinearScale(0.0, 10.0))
        {
            TickLabelRotation = 45f
        };

        var dataArea = new SKRect(50f, 50f, 500f, 300f);
        var transform = new CoordinateTransform(dataArea, axis.Scale, new LinearScale(0.0, 10.0));

        var group = axis.GenerateSceneNodes(transform);
        var labelGroup = group.Children.OfType<GroupNode>().LastOrDefault();
        Assert.NotNull(labelGroup);

        var sampleLabel = labelGroup.Children.OfType<TextNode>().FirstOrDefault();
        Assert.NotNull(sampleLabel);
        Assert.Equal(45f, sampleLabel.RotationDegrees);
        Assert.Equal(SKTextAlign.Right, sampleLabel.Alignment);
    }

    [Fact]
    public void OppositeAxisAndTicks_RendersOppositeNodes()
    {
        var axis = new Axis(AxisPosition.Bottom, new LinearScale(0.0, 10.0))
        {
            ShowOppositeLine = true,
            ShowOppositeTicks = true
        };

        var dataArea = new SKRect(50f, 50f, 500f, 300f);
        var transform = new CoordinateTransform(dataArea, axis.Scale, new LinearScale(0.0, 10.0));

        var group = axis.GenerateSceneNodes(transform);
        var lines = group.Children.OfType<LineNode>().ToList();

        // Opposite line should be at Top of data area (y = 50)
        var oppositeLine = lines.FirstOrDefault(l => Math.Abs(l.P1.Y - 50f) < 1f && Math.Abs(l.P2.Y - 50f) < 1f);
        Assert.NotNull(oppositeLine);
    }

    [Fact]
    public void AxisOffset_PushesBaselineOutward()
    {
        var axis = new Axis(AxisPosition.Bottom, new LinearScale(0.0, 10.0))
        {
            AxisOffset = 15f
        };

        var dataArea = new SKRect(50f, 50f, 500f, 300f);
        var transform = new CoordinateTransform(dataArea, axis.Scale, new LinearScale(0.0, 10.0));

        var group = axis.GenerateSceneNodes(transform);
        var lines = group.Children.OfType<LineNode>().ToList();

        // Baseline should be at dataArea.Bottom + 15 = 315
        var baseline = lines.FirstOrDefault(l => Math.Abs(l.P1.Y - 315f) < 1f);
        Assert.NotNull(baseline);
    }

    [Fact]
    public void AxisCommands_SupportUndoRedoAndRepeat()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("BreakTestGraph");
        session.Project.RootFolder.AddItem(graph);

        var axis = graph.BottomAxis;
        session.AddAxisBreak(axis, 20.0, 80.0, 0.4f);

        Assert.NotNull(axis.Break);
        Assert.True(axis.Scale is BrokenScale);

        // Undo
        session.Undo();
        Assert.Null(axis.Break);
        Assert.False(axis.Scale is BrokenScale);

        // Redo
        session.Redo();
        Assert.NotNull(axis.Break);
        Assert.True(axis.Scale is BrokenScale);

        // Repeat on LeftAxis
        var repeated = session.RepeatLastAction(graph.LeftAxis);
        Assert.NotNull(repeated);
        Assert.NotNull(graph.LeftAxis.Break);
        Assert.True(graph.LeftAxis.Scale is BrokenScale);

        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
    }

    [Fact]
    public void Api_ConfigureAxis_WorksEndToEnd()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("AdvancedAxisGraph");
        session.Project.RootFolder.AddItem(graph);

        var axis = graph.BottomAxis;
        session.SetTickLabelRotation(axis, 30f);
        Assert.Equal(30f, axis.TickLabelRotation);

        session.SetAxisOffset(axis, 8f);
        Assert.Equal(8f, axis.AxisOffset);

        session.SetOppositeAxis(axis, showOppositeLine: true, showOppositeTicks: true);
        Assert.True(axis.ShowOppositeLine);
        Assert.True(axis.ShowOppositeTicks);

        var labels = new Dictionary<double, string> { [0.0] = "Zero", [10.0] = "Ten" };
        session.SetCustomTickLabels(axis, labels);
        Assert.NotNull(axis.CustomTickLabels);
        Assert.Equal("Zero", axis.CustomTickLabels[0.0]);

        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
    }
}
