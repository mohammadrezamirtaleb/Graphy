using System;
using System.Collections.Generic;
using System.Linq;
using Pf.Api;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class AnnotationTests
{
    [Fact]
    public void TextAnnotation_RendersTextAndBackgroundBox()
    {
        var textAnn = new TextAnnotation
        {
            X = 2.0,
            Y = 50.0,
            Text = "Phase transition",
            FontSize = 14f,
            TextColor = SKColors.Navy,
            BackgroundColor = SKColors.LightYellow,
            BorderColor = SKColors.DarkOrange,
            BorderWidth = 1.5f
        };

        var transform = new CoordinateTransform(new SKRect(50, 50, 450, 350), new LinearScale(0, 5), new LinearScale(0, 100));
        var scene = textAnn.GenerateSceneNodes(transform, new SKRect(0, 0, 500, 400));
        var group = Assert.IsType<GroupNode>(scene);

        var rectNode = group.Children.OfType<RectNode>().FirstOrDefault();
        var textNode = group.Children.OfType<TextNode>().FirstOrDefault();

        Assert.NotNull(rectNode);
        Assert.Equal(SKColors.LightYellow, rectNode.FillColor);
        Assert.Equal(SKColors.DarkOrange, rectNode.StrokeColor);

        Assert.NotNull(textNode);
        Assert.Equal("Phase transition", textNode.Text);
        Assert.Equal(SKColors.Navy, textNode.Color);
    }

    [Fact]
    public void ArrowAnnotation_SingleAndDoubleHeaded_GeneratesShaftAndHead()
    {
        var arrow = new ArrowAnnotation
        {
            X1 = 1.0, Y1 = 20.0,
            X2 = 3.0, Y2 = 80.0,
            Color = SKColors.Crimson,
            StrokeWidth = 2f,
            IsDoubleHeaded = true
        };

        var transform = new CoordinateTransform(new SKRect(0, 0, 400, 400), new LinearScale(0, 4), new LinearScale(0, 100));
        var scene = arrow.GenerateSceneNodes(transform, new SKRect(0, 0, 400, 400));
        var group = Assert.IsType<GroupNode>(scene);

        var shaft = group.Children.OfType<LineNode>().FirstOrDefault();
        Assert.NotNull(shaft);
        Assert.Equal(SKColors.Crimson, shaft.Color);

        var arrowHeads = group.Children.OfType<PathNode>().ToList();
        Assert.Equal(2, arrowHeads.Count); // Double headed
    }

    [Fact]
    public void CurlyBraceAnnotation_GeneratesBezierBraceWithLabel()
    {
        var brace = new CurlyBraceAnnotation
        {
            X1 = 1.0, Y1 = 10.0,
            X2 = 4.0, Y2 = 10.0,
            TipOffset = 18f,
            Label = "\\Delta t = 3.0 s",
            Color = SKColors.Black
        };

        var transform = new CoordinateTransform(new SKRect(0, 0, 500, 300), new LinearScale(0, 5), new LinearScale(0, 20));
        var scene = brace.GenerateSceneNodes(transform, new SKRect(0, 0, 500, 300));
        var group = Assert.IsType<GroupNode>(scene);

        var pathNode = group.Children.OfType<PathNode>().FirstOrDefault();
        var labelNode = group.Children.OfType<TextNode>().FirstOrDefault();

        Assert.NotNull(pathNode);
        Assert.False(pathNode.Path!.IsEmpty);
        Assert.NotNull(labelNode);
        Assert.Equal("\\Delta t = 3.0 s", labelNode.Text);
    }

    [Fact]
    public void ScaleBarAnnotation_ComputesPixelWidthFromDataLength()
    {
        var scaleBar = new ScaleBarAnnotation
        {
            X = 0.5,
            Y = 1.0,
            DataLength = 2.0,
            UnitLabel = "nm",
            BarThickness = 4f
        };

        // 0..10 data maps to 0..500 screen -> 1 data unit = 50 screen px.
        // DataLength 2.0 = 100 screen px.
        var transform = new CoordinateTransform(new SKRect(0, 0, 500, 300), new LinearScale(0, 10), new LinearScale(0, 5));
        var scene = scaleBar.GenerateSceneNodes(transform, new SKRect(0, 0, 500, 300));
        var group = Assert.IsType<GroupNode>(scene);

        var lines = group.Children.OfType<LineNode>().ToList();
        Assert.Equal(3, lines.Count); // main bar + 2 end ticks

        var mainBar = lines[0];
        float pixelLen = Math.Abs(mainBar.P2.X - mainBar.P1.X);
        Assert.InRange(pixelLen, 99f, 101f);

        var text = group.Children.OfType<TextNode>().FirstOrDefault();
        Assert.NotNull(text);
        Assert.Equal("2 nm", text.Text);
    }

    [Fact]
    public void CalloutAnnotation_RendersTargetPointerAndBox()
    {
        var callout = new CalloutAnnotation
        {
            TargetX = 5.0,
            TargetY = 50.0,
            BoxX = 7.0,
            BoxY = 70.0,
            Text = "Critical point"
        };

        var transform = new CoordinateTransform(new SKRect(0, 0, 500, 500), new LinearScale(0, 10), new LinearScale(0, 100));
        var scene = callout.GenerateSceneNodes(transform, new SKRect(0, 0, 500, 500));
        var group = Assert.IsType<GroupNode>(scene);

        Assert.NotNull(group.Children.OfType<LineNode>().FirstOrDefault());
        Assert.NotNull(group.Children.OfType<RectNode>().FirstOrDefault());
        var txt = group.Children.OfType<TextNode>().FirstOrDefault();
        Assert.NotNull(txt);
        Assert.Equal("Critical point", txt.Text);
    }

    [Fact]
    public void InkAnnotation_RendersSmoothStrokePath()
    {
        var ink = new InkAnnotation { Color = SKColors.DarkBlue, StrokeWidth = 3f };
        ink.Strokes.Add([new SKPoint(10, 10), new SKPoint(20, 25), new SKPoint(40, 50)]);

        var transform = new CoordinateTransform(new SKRect(0, 0, 200, 200), new LinearScale(0, 10), new LinearScale(0, 10));
        var scene = ink.GenerateSceneNodes(transform, new SKRect(0, 0, 200, 200));
        var pathNode = Assert.IsType<PathNode>(scene);

        Assert.Equal(SKColors.DarkBlue, pathNode.StrokeColor);
        Assert.Equal(3f, pathNode.StrokeWidth);
        Assert.False(pathNode.Path!.IsEmpty);
    }

    [Fact]
    public void AnnotationAligner_AlignLeft_AlignsAnnotationsAccurately()
    {
        var t1 = new TextAnnotation { X = 2.0, Y = 10.0, Text = "Label 1" };
        var t2 = new TextAnnotation { X = 5.0, Y = 20.0, Text = "Label 2" };

        var transform = new CoordinateTransform(new SKRect(0, 0, 500, 500), new LinearScale(0, 10), new LinearScale(0, 100));
        var canvasRect = new SKRect(0, 0, 500, 500);

        AnnotationAligner.Align([t1, t2], AnnotationAlignment.AlignLeft, transform, canvasRect);

        var b1 = t1.GetBoundingBox(transform, canvasRect);
        var b2 = t2.GetBoundingBox(transform, canvasRect);

        Assert.Equal(b1.Left, b2.Left, 1.0);
    }

    [Fact]
    public void AnnotationCommands_UndoRedoAndRepeat_WorkCorrectly()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("AnnotationGraph");
        session.Project.RootFolder.AddItem(graph);

        var ann = session.AddTextAnnotation(graph, "Sample note", 1.0, 2.0);
        Assert.Single(graph.Annotations);

        session.Undo();
        Assert.Empty(graph.Annotations);

        session.Redo();
        Assert.Single(graph.Annotations);

        // Repeat Last Action on another graph
        var graph2 = new GraphModel("OtherGraph");
        session.Project.RootFolder.AddItem(graph2);
        var repeated = session.RepeatLastAction(graph2);
        Assert.NotNull(repeated);
        Assert.Single(graph2.Annotations);

        // Grouping
        var arrow = session.AddArrowAnnotation(graph, 1.0, 1.0, 2.0, 2.0);
        session.GroupAnnotations([ann, arrow], "FeatureGroup");
        Assert.Equal("FeatureGroup", ann.GroupId);
        Assert.Equal("FeatureGroup", arrow.GroupId);

        session.Undo();
        Assert.Null(ann.GroupId);
        Assert.Null(arrow.GroupId);

        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
        Assert.True(session.Audit.Entries.Count >= 3);
    }
}
