using System;
using System.Collections.Generic;
using System.Globalization;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class GraphInteractionTests
{
    private static (GraphModel Graph, NativeColumn<double> XCol, NativeColumn<double> YCol) CreateSampleGraph()
    {
        var xCol = new NativeColumn<double>("Time", [0.0, 1.0, 2.0, 3.0, 4.0, 5.0]) { Units = "s" };
        var yCol = new NativeColumn<double>("Voltage", [0.0, 10.0, 25.0, 40.0, 35.0, 50.0]) { Units = "mV" };

        var graph = new GraphModel("TestGraph") { DefaultPaddingPercent = 0.0 };
        var series = new LineSeries
        {
            Name = "Trace1",
            XColumn = xCol,
            YColumn = yCol
        };

        graph.AddSeries(series);
        graph.AutoFitBounds(0.0);
        // Build scene to populate LastDataArea and LastTransform
        graph.BuildScene(800, 600);

        return (graph, xCol, yCol);
    }

    [Fact]
    public void ZoomToRect_UpdatesAxesRangesCorrectly()
    {
        var (graph, _, _) = CreateSampleGraph();
        var controller = new GraphInteractionController(graph);

        var dataArea = graph.LastDataArea;
        // Drag a rectangle in the middle of the data area
        float left = dataArea.Left + dataArea.Width * 0.25f;
        float right = dataArea.Left + dataArea.Width * 0.75f;
        float top = dataArea.Top + dataArea.Height * 0.25f;
        float bottom = dataArea.Top + dataArea.Height * 0.75f;

        controller.ZoomToRect(new SKRect(left, top, right, bottom));

        // Initial X was [0, 5], 25% to 75% should be approx [1.25, 3.75]
        Assert.True(graph.BottomAxis.Scale.Min > 1.0 && graph.BottomAxis.Scale.Min < 1.5);
        Assert.True(graph.BottomAxis.Scale.Max > 3.5 && graph.BottomAxis.Scale.Max < 4.0);
    }

    [Fact]
    public void ZoomByFactor_MaintainsFocusPointInvariance()
    {
        var (graph, _, _) = CreateSampleGraph();
        var controller = new GraphInteractionController(graph);

        float centerX = graph.LastDataArea.MidX;
        float centerY = graph.LastDataArea.MidY;
        double dataFocusXBefore = graph.LastTransform!.ToDataX(centerX);
        double dataFocusYBefore = graph.LastTransform.ToDataY(centerY);

        // Zoom in by factor 0.5
        controller.ZoomByFactor(centerX, centerY, 0.5, 0.5);

        // Rebuild scene with new scales
        graph.BuildScene(800, 600);

        double dataFocusXAfter = graph.LastTransform!.ToDataX(centerX);
        double dataFocusYAfter = graph.LastTransform.ToDataY(centerY);

        Assert.Equal(dataFocusXBefore, dataFocusXAfter, 5);
        Assert.Equal(dataFocusYBefore, dataFocusYAfter, 5);
    }

    [Fact]
    public void PanByPixels_ShiftsMinAndMaxPreservingSpan()
    {
        var (graph, _, _) = CreateSampleGraph();
        var controller = new GraphInteractionController(graph);

        double initialSpanX = graph.BottomAxis.Scale.Max - graph.BottomAxis.Scale.Min;
        double initialSpanY = graph.LeftAxis.Scale.Max - graph.LeftAxis.Scale.Min;

        // Pan right and down
        controller.PanByPixels(50f, -40f);

        double newSpanX = graph.BottomAxis.Scale.Max - graph.BottomAxis.Scale.Min;
        double newSpanY = graph.LeftAxis.Scale.Max - graph.LeftAxis.Scale.Min;

        Assert.Equal(initialSpanX, newSpanX, 5);
        Assert.Equal(initialSpanY, newSpanY, 5);
    }

    [Fact]
    public void ZoomAxis_ConstrainsZoomToSingleAxis()
    {
        var (graph, _, _) = CreateSampleGraph();
        var controller = new GraphInteractionController(graph);

        double origMinY = graph.LeftAxis.Scale.Min;
        double origMaxY = graph.LeftAxis.Scale.Max;

        // Zoom only bottom axis
        controller.ZoomAxis(AxisPosition.Bottom, 0.5, graph.LastDataArea.MidX);

        // Y axis must remain identical
        Assert.Equal(origMinY, graph.LeftAxis.Scale.Min, 6);
        Assert.Equal(origMaxY, graph.LeftAxis.Scale.Max, 6);

        // X axis should have changed
        Assert.NotEqual(0.0, graph.BottomAxis.Scale.Min);
    }

    [Fact]
    public void ResetZoom_RestoresFullAutoFitBounds()
    {
        var (graph, _, _) = CreateSampleGraph();
        var controller = new GraphInteractionController(graph);

        // Zoom in tightly
        controller.ZoomByFactor(graph.LastDataArea.MidX, graph.LastDataArea.MidY, 0.1, 0.1);
        Assert.True(graph.BottomAxis.Scale.Max - graph.BottomAxis.Scale.Min < 1.0);

        // Reset zoom
        controller.ResetZoom();

        // Should be restored to auto fit bounds (0 to 5)
        Assert.Equal(0.0, graph.BottomAxis.Scale.Min, 3);
        Assert.Equal(5.0, graph.BottomAxis.Scale.Max, 3);
        Assert.Equal(0.0, graph.LeftAxis.Scale.Min, 3);
        Assert.Equal(50.0, graph.LeftAxis.Scale.Max, 3);
    }

    [Fact]
    public void FindNearestPoint_SnapsToClosestDataPoint()
    {
        var (graph, _, _) = CreateSampleGraph();
        var controller = new GraphInteractionController(graph);

        // Point #2 is at (2.0, 25.0)
        var screenPt = graph.LastTransform!.ToScreen(2.0, 25.0);

        // Query slightly offset from point 2 (e.g. +3 pixels)
        var hit = controller.FindNearestPoint(screenPt.X + 3f, screenPt.Y - 2f, maxDistancePixels: 20f);

        Assert.NotNull(hit);
        Assert.Equal(2, hit.Value.Index);
        Assert.Equal(2.0, hit.Value.DataX, 4);
        Assert.Equal(25.0, hit.Value.DataY, 4);
        Assert.Equal("Trace1", hit.Value.Series.Name);
    }

    [Fact]
    public void StepPoint_NavigatesPointsAcrossSeries()
    {
        var (graph, _, _) = CreateSampleGraph();
        var controller = new GraphInteractionController(graph);

        var screenPt = graph.LastTransform!.ToScreen(2.0, 25.0);
        controller.ActiveHit = controller.FindNearestPoint(screenPt.X, screenPt.Y);
        Assert.NotNull(controller.ActiveHit);
        Assert.Equal(2, controller.ActiveHit.Value.Index);

        // Step forward to point #3 (3.0, 40.0)
        bool steppedFwd = controller.StepPoint(1);
        Assert.True(steppedFwd);
        Assert.Equal(3, controller.ActiveHit.Value.Index);
        Assert.Equal(3.0, controller.ActiveHit.Value.DataX, 4);

        // Step backward back to point #2
        bool steppedBack = controller.StepPoint(-1);
        Assert.True(steppedBack);
        Assert.Equal(2, controller.ActiveHit.Value.Index);
    }

    [Fact]
    public void SelectPointsInRect_FindsEnclosedIndices()
    {
        var (graph, _, _) = CreateSampleGraph();
        var controller = new GraphInteractionController(graph);

        // Select points with X between 1.5 and 4.5 -> points at indices 2 (x=2), 3 (x=3), 4 (x=4)
        var p1 = graph.LastTransform!.ToScreen(1.5, 0.0);
        var p2 = graph.LastTransform.ToScreen(4.5, 60.0);

        float left = Math.Min(p1.X, p2.X);
        float right = Math.Max(p1.X, p2.X);
        float top = Math.Min(p1.Y, p2.Y);
        float bottom = Math.Max(p1.Y, p2.Y);

        controller.SelectPointsInRect(new SKRect(left, top, right, bottom));

        Assert.Single(controller.SelectedPoints);
        var selected = controller.SelectedPoints[0];
        Assert.Equal(3, selected.Indices.Count);
        Assert.Contains(2, selected.Indices);
        Assert.Contains(3, selected.Indices);
        Assert.Contains(4, selected.Indices);
    }

    [Fact]
    public void GenerateOverlayNode_ProducesAppropriateOverlayElements()
    {
        var (graph, _, _) = CreateSampleGraph();
        var controller = new GraphInteractionController(graph);

        // 1. ZoomRect mode dragging
        controller.ActiveTool = GraphToolMode.ZoomRect;
        controller.StartDrag(100f, 100f);
        controller.UpdateDrag(200f, 200f);
        var overlay1 = controller.GenerateOverlayNode();
        Assert.NotNull(overlay1);
        Assert.IsType<GroupNode>(overlay1);

        // 2. DataReader mode with hit
        controller.EndDrag(200f, 200f);
        controller.ActiveTool = GraphToolMode.DataReader;
        var pt = graph.LastTransform!.ToScreen(1.0, 10.0);
        controller.UpdateCursor(pt.X, pt.Y);
        var overlay2 = controller.GenerateOverlayNode();
        Assert.NotNull(overlay2);

        // 3. ScreenReader mode inside data area
        controller.ActiveTool = GraphToolMode.ScreenReader;
        controller.UpdateCursor(graph.LastDataArea.MidX, graph.LastDataArea.MidY);
        var overlay3 = controller.GenerateOverlayNode();
        Assert.NotNull(overlay3);
    }

    [Fact]
    public void ZoomAxesRangeCommand_UndoRedoRestoresExactState()
    {
        var (graph, _, _) = CreateSampleGraph();
        var cmdMgr = new CommandManager();
        var controller = new GraphInteractionController(graph, cmdMgr);

        double origMinX = graph.BottomAxis.Scale.Min;
        double origMaxX = graph.BottomAxis.Scale.Max;

        controller.ZoomToRect(new SKRect(200, 150, 400, 350));
        Assert.NotEqual(origMinX, graph.BottomAxis.Scale.Min);

        // Undo
        cmdMgr.Undo();
        Assert.Equal(origMinX, graph.BottomAxis.Scale.Min);
        Assert.Equal(origMaxX, graph.BottomAxis.Scale.Max);

        // Redo
        cmdMgr.Redo();
        Assert.NotEqual(origMinX, graph.BottomAxis.Scale.Min);
    }

    [Fact]
    public void ApiParity_ZoomPanResetNearestAudited()
    {
        var session = PlotforgeSession.Create("InteractiveProject");
        var sheet = session.AddWorkbook("Wb1").Sheets[0];
        var xCol = session.AddNativeColumn(sheet, "X", [1.0, 2.0, 3.0]);
        var yCol = session.AddNativeColumn(sheet, "Y", [10.0, 20.0, 30.0]);

        var graph = session.CreateGraph("Graph1", "Y vs X");
        session.AddLinePlot(graph, yCol, xCol, "Series1");

        // Test API Zoom
        session.ZoomGraph(graph, 1.5, 2.5, 15.0, 25.0);
        Assert.Equal(1.5, graph.BottomAxis.Scale.Min);
        Assert.Equal(2.5, graph.BottomAxis.Scale.Max);

        // Test API Pan
        session.PanGraph(graph, 0.5, -5.0);
        Assert.Equal(2.0, graph.BottomAxis.Scale.Min);
        Assert.Equal(3.0, graph.BottomAxis.Scale.Max);

        // Test API Reset
        session.ResetGraphZoom(graph);
        Assert.True(graph.BottomAxis.Scale.Min <= 1.0);
        Assert.True(graph.BottomAxis.Scale.Max >= 3.0);

        // Verify audit log
        var verify = session.VerifyAuditLog();
        Assert.True(verify.IsValid);
    }
}
