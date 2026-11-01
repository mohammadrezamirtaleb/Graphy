using System;
using System.Linq;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class MultiLayerGraphTests
{
    [Fact]
    public void GraphModel_InitializesWithPrimaryLayer()
    {
        var graph = new GraphModel("TestGraph");

        Assert.Single(graph.Layers);
        Assert.Same(graph.PrimaryLayer, graph.Layers[0]);
        Assert.Same(graph.BottomAxis, graph.PrimaryLayer.BottomAxis);
        Assert.Same(graph.LeftAxis, graph.PrimaryLayer.LeftAxis);
        Assert.Same(graph.Series, graph.PrimaryLayer.Series);
        Assert.Same(graph.Legend, graph.PrimaryLayer.Legend);
    }

    [Fact]
    public void DualYLayer_RendersBothSeriesWithCorrectAxes()
    {
        var sheet = new Worksheet("Data");
        var xCol = new NativeColumn<double>("X", [1.0, 2.0, 3.0]) { Designation = ColumnDesignation.X };
        var y1Col = new NativeColumn<double>("Y1", [10.0, 20.0, 30.0]) { Designation = ColumnDesignation.Y }; // Left Y ~10..30
        var y2Col = new NativeColumn<double>("Y2", [1000.0, 2000.0, 3000.0]) { Designation = ColumnDesignation.Y }; // Right Y ~1000..3000
        sheet.AddColumn(xCol);
        sheet.AddColumn(y1Col);
        sheet.AddColumn(y2Col);

        var graph = new GraphModel("Dual Y Graph");
        var s1 = new LineSeries { Name = "Series 1", XColumn = xCol, YColumn = y1Col, Color = SKColors.Blue };
        graph.AddSeries(s1);

        var layer2 = graph.CreateDualYLayer("Secondary Y");
        var s2 = new LineSeries { Name = "Series 2", XColumn = xCol, YColumn = y2Col, Color = SKColors.Red };
        layer2.AddSeries(s2);

        graph.AutoFitBounds();

        // Layer 1 scale should be near 10..30
        Assert.True(graph.LeftAxis.Scale.Min < 15.0 && graph.LeftAxis.Scale.Max > 25.0);
        // Layer 2 scale should be near 1000..3000
        Assert.NotNull(layer2.RightAxis);
        Assert.True(layer2.RightAxis.Scale.Min < 1500.0 && layer2.RightAxis.Scale.Max > 2500.0);
        // Layer 2 X-axis should be identically linked to Primary X-axis
        Assert.Equal(graph.BottomAxis.Scale.Min, layer2.BottomAxis.Scale.Min);
        Assert.Equal(graph.BottomAxis.Scale.Max, layer2.BottomAxis.Scale.Max);

        // Build scene
        var scene = graph.BuildScene(800f, 600f);
        Assert.NotNull(scene);
        Assert.True(scene.Root.Children.Count > 0);
    }

    [Fact]
    public void LinkedAxes_IdenticalMode_SyncsWhenMasterChanges()
    {
        var masterAxis = new Axis(AxisPosition.Bottom, new LinearScale(0.0, 10.0));
        var slaveAxis = new Axis(AxisPosition.Top, new LinearScale(0.0, 5.0))
        {
            Linkage = AxisLinkage.CreateIdentical(masterAxis)
        };

        slaveAxis.Linkage.ApplyToSlave(slaveAxis);
        Assert.Equal(0.0, slaveAxis.Scale.Min);
        Assert.Equal(10.0, slaveAxis.Scale.Max);

        // Master zooms to 2.5..7.5
        masterAxis.Scale.Min = 2.5;
        masterAxis.Scale.Max = 7.5;

        slaveAxis.Linkage.ApplyToSlave(slaveAxis);
        Assert.Equal(2.5, slaveAxis.Scale.Min);
        Assert.Equal(7.5, slaveAxis.Scale.Max);
    }

    [Fact]
    public void LinkedAxes_OffsetMode_SyncsCelsiusToKelvin()
    {
        // 0 C .. 100 C
        var celsiusAxis = new Axis(AxisPosition.Bottom, new LinearScale(0.0, 100.0));
        // Kelvin = Celsius + 273.15
        var kelvinAxis = new Axis(AxisPosition.Top, new LinearScale(0.0, 10.0))
        {
            Linkage = AxisLinkage.CreateOffset(celsiusAxis, 273.15)
        };

        kelvinAxis.Linkage.ApplyToSlave(kelvinAxis);
        Assert.Equal(273.15, kelvinAxis.Scale.Min, 3);
        Assert.Equal(373.15, kelvinAxis.Scale.Max, 3);

        celsiusAxis.Scale.Min = -50.0;
        celsiusAxis.Scale.Max = 50.0;
        kelvinAxis.Linkage.ApplyToSlave(kelvinAxis);
        Assert.Equal(223.15, kelvinAxis.Scale.Min, 3);
        Assert.Equal(323.15, kelvinAxis.Scale.Max, 3);
    }

    [Fact]
    public void LinkedAxes_FormulaMode_SyncsWavelengthToEnergy()
    {
        // Wavelength: 300 nm .. 800 nm
        var lambdaAxis = new Axis(AxisPosition.Bottom, new LinearScale(300.0, 800.0));
        // Energy (eV) = 1239.84193 / lambda
        var energyAxis = new Axis(AxisPosition.Top, new LinearScale(0.0, 10.0))
        {
            Linkage = AxisLinkage.CreateFormula(
                lambdaAxis,
                forward: l => 1239.84 / l,
                inverse: e => 1239.84 / e)
        };

        energyAxis.Linkage.ApplyToSlave(energyAxis);
        Assert.Equal(1239.84 / 800.0, energyAxis.Scale.Min, 2);
        Assert.Equal(1239.84 / 300.0, energyAxis.Scale.Max, 2);
    }

    [Fact]
    public void InsetLayer_RendersWithinNormalizedBounds()
    {
        var sheet = new Worksheet("Kinetics");
        var xCol = new NativeColumn<double>("Time", [0.0, 1.0, 2.0, 3.0, 4.0, 5.0]) { Designation = ColumnDesignation.X };
        var yCol = new NativeColumn<double>("Signal", [0.1, 0.4, 0.9, 1.6, 2.5, 3.6]) { Designation = ColumnDesignation.Y };
        sheet.AddColumn(xCol);
        sheet.AddColumn(yCol);

        var graph = new GraphModel("Main Graph");
        graph.AddSeries(new LineSeries { Name = "Full Range", XColumn = xCol, YColumn = yCol });

        // Inset in top-right quadrant [left: 0.55, top: 0.1, right: 0.95, bottom: 0.5]
        var insetBounds = new SKRect(0.55f, 0.1f, 0.95f, 0.5f);
        var insetLayer = graph.CreateInsetLayer(insetBounds, "Zoom Inset");
        insetLayer.AddSeries(new ScatterSeries { Name = "Inset Points", XColumn = xCol, YColumn = yCol, FillColor = SKColors.OrangeRed });

        graph.AutoFitBounds();
        var scene = graph.BuildScene(1000f, 800f);

        Assert.NotNull(scene);
        Assert.NotNull(insetLayer.LastTransform);
        // Verify inset data area is positioned in top-right quadrant
        Assert.True(insetLayer.LastDataArea.Left >= 550f);
        Assert.True(insetLayer.LastDataArea.Top >= 80f);
        Assert.True(insetLayer.LastDataArea.Right <= 950f);
        Assert.True(insetLayer.LastDataArea.Bottom <= 400f);
    }

    [Fact]
    public void LayerCommands_SupportUndoRedoAndRepeatLastAction()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("CommandTestGraph");
        session.Project.RootFolder.AddItem(graph);

        var newLayer = new GraphLayer("Extra Layer");
        session.AddLayer(graph, newLayer);
        Assert.Equal(2, graph.Layers.Count);

        // Undo
        session.Undo();
        Assert.Single(graph.Layers);

        // Redo
        session.Redo();
        Assert.Equal(2, graph.Layers.Count);

        // Remove layer
        session.RemoveLayer(graph, newLayer);
        Assert.Single(graph.Layers);

        // Undo removal
        session.Undo();
        Assert.Equal(2, graph.Layers.Count);

        // Repeat Last Action
        var repeated = session.RepeatLastAction(graph);
        Assert.NotNull(repeated);
        Assert.Equal(3, graph.Layers.Count);

        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
    }

    [Fact]
    public void Api_CreateDualYPlot_And_CreateInset_WorkEndToEnd()
    {
        var session = new PlotforgeSession();
        var sheet = session.CreateWorksheet("SensorData");
        var time = new NativeColumn<double>("Time", [1.0, 2.0, 3.0, 4.0]) { Designation = ColumnDesignation.X };
        var volt = new NativeColumn<double>("Voltage", [3.3, 3.2, 3.1, 3.0]) { Designation = ColumnDesignation.Y };
        var temp = new NativeColumn<double>("Temperature", [22.5, 23.0, 24.1, 25.5]) { Designation = ColumnDesignation.Y };
        sheet.AddColumn(time);
        sheet.AddColumn(volt);
        sheet.AddColumn(temp);

        var dualYGraph = session.CreateDualYPlot(sheet, time, volt, temp, "Sensor Dual-Y");
        Assert.Equal(2, dualYGraph.Layers.Count);
        Assert.Single(dualYGraph.Layers[0].Series);
        Assert.Single(dualYGraph.Layers[1].Series);

        var inset = session.CreateInset(dualYGraph, 0.6f, 0.15f, 0.35f, 0.35f, "Details");
        Assert.Equal(3, dualYGraph.Layers.Count);
        Assert.Equal("Details", inset.Name);

        var scene = dualYGraph.BuildScene(800f, 600f);
        Assert.NotNull(scene);

        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
    }
}
