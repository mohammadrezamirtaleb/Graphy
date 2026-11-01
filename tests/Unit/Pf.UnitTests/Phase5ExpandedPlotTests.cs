using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class Phase5ExpandedPlotTests
{
    private static CoordinateTransform CreateDefaultTransform()
    {
        return new CoordinateTransform(
            new SKRect(50, 50, 450, 350),
            new LinearScale(0, 10),
            new LinearScale(0, 10));
    }

    // ==========================================
    // P5-01: Statistical Plots
    // ==========================================

    [Fact]
    public void HistogramPlotSeries_GeneratesBinnedBars()
    {
        var data = new double[] { 1, 2, 2, 3, 3, 3, 4, 4, 5, 8, 9, 10 };
        var col = new NativeColumn<double>("Val", data);

        var hist = new HistogramPlotSeries
        {
            YColumn = col,
            BinCount = 5,
            IsCumulative = false,
            FillColor = SKColors.SkyBlue
        };

        var bounds = hist.GetDataBounds();
        Assert.Equal(1.0, bounds.MinX);
        Assert.Equal(10.0, bounds.MaxX);
        Assert.True(bounds.MaxY > 0);

        var node = hist.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.True(group.Children.Count >= 5);
    }

    [Fact]
    public void BoxPlotSeries_CalculatesQuartilesAndGeneratesBox()
    {
        var data = new double[] { 10, 12, 14, 15, 16, 18, 20, 22, 25, 30, 60 }; // 60 is outlier
        var col = new NativeColumn<double>("Val", data);

        var box = new BoxPlotSeries
        {
            YColumn = col,
            PositionX = 2.0,
            BoxWidth = 0.8f,
            ShowOutliers = true
        };

        var bounds = box.GetDataBounds();
        Assert.True(bounds.MinX <= 2.0 && bounds.MaxX >= 2.0);
        Assert.Equal(10.0, bounds.MinY);
        Assert.Equal(60.0, bounds.MaxY);

        var node = box.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.True(group.Children.Count >= 3); // Box, median line, whiskers, outliers
    }

    [Fact]
    public void ViolinPlotSeries_ComputesKdeAndGeneratesViolin()
    {
        var data = new double[] { 2, 3, 3, 4, 4, 4, 5, 5, 6, 7, 7, 8 };
        var col = new NativeColumn<double>("Val", data);

        var violin = new ViolinPlotSeries
        {
            YColumn = col,
            PositionX = 3.0,
            ViolinWidth = 0.8f
        };

        var node = violin.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.NotEmpty(group.Children);
    }

    [Fact]
    public void DotPlotSeries_SupportsJitterAndPoints()
    {
        var data = new double[] { 1, 2, 3, 4, 5 };
        var col = new NativeColumn<double>("Val", data);

        var dot = new DotPlotSeries
        {
            YColumn = col,
            PositionX = 1.0,
            JitterWidth = 0.2f,
            Shape = MarkerShape.Circle
        };

        var node = dot.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.Single(group.Children);
        var markerNode = Assert.IsType<MarkerNode>(group.Children[0]);
        Assert.NotNull(markerNode.Points);
        Assert.Equal(5, markerNode.Points.Count);
    }

    [Fact]
    public void QQPlotSeries_ComputesNormalQuantiles()
    {
        var data = new double[] { 1.2, 2.3, 3.1, 4.0, 5.2, 6.1, 7.5, 8.9 };
        var col = new NativeColumn<double>("Val", data);

        var qq = new QQPlotSeries
        {
            YColumn = col,
            PointColor = SKColors.Blue
        };

        var bounds = qq.GetDataBounds();
        Assert.True(bounds.MinX < 0 && bounds.MaxX > 0); // Theoretical Z spans negative to positive
        Assert.Equal(1.2, bounds.MinY);
        Assert.Equal(8.9, bounds.MaxY);

        var node = qq.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.Equal(2, group.Children.Count); // reference line (PathNode) + sample points (MarkerNode)
        Assert.IsType<PathNode>(group.Children[0]);
        var marker = Assert.IsType<MarkerNode>(group.Children[1]);
        Assert.NotNull(marker.Points);
        Assert.Equal(data.Length, marker.Points.Count);
    }

    [Fact]
    public void ParetoSeries_CalculatesCumulativePercentages()
    {
        var counts = new double[] { 50, 30, 15, 5 };
        var col = new NativeColumn<double>("Defects", counts);

        var pareto = new ParetoSeries
        {
            YColumn = col,
            BarColor = SKColors.DarkCyan
        };

        var bounds = pareto.GetDataBounds();
        Assert.Equal(0, bounds.MinX);
        Assert.Equal(3, bounds.MaxX);
        Assert.Equal(50, bounds.MaxY);

        var node = pareto.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
    }

    [Fact]
    public void BlandAltmanSeries_ComputesBiasAndAgreementLimits()
    {
        var method1 = new NativeColumn<double>("M1", [10, 20, 30, 40, 50]);
        var method2 = new NativeColumn<double>("M2", [11, 19, 32, 38, 51]);

        var ba = new BlandAltmanSeries
        {
            XColumn = method1,
            YColumn = method2
        };

        var bounds = ba.GetDataBounds();
        Assert.True(bounds.MinX >= 10 && bounds.MaxX <= 51);

        var node = ba.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.Equal(4, group.Children.Count); // Points (MarkerNode) + Bias line + Upper limit line + Lower limit line
        var markerNode = Assert.IsType<MarkerNode>(group.Children[0]);
        Assert.NotNull(markerNode.Points);
        Assert.Equal(5, markerNode.Points.Count);
    }

    [Fact]
    public void KaplanMeierSeries_CalculatesSurvivalSteps()
    {
        var times = new NativeColumn<double>("Time", [2, 5, 8, 12, 15, 20]);
        var events = new NativeColumn<double>("Censor", [1, 1, 0, 1, 0, 1]); // 0=censored, 1=event

        var km = new KaplanMeierSeries
        {
            XColumn = times,
            CensorColumn = events
        };

        var bounds = km.GetDataBounds();
        Assert.Equal(0.0, bounds.MinX);
        Assert.Equal(20.0, bounds.MaxX);
        Assert.Equal(0.0, bounds.MinY);
        Assert.Equal(1.0, bounds.MaxY);

        var node = km.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
    }

    // ==========================================
    // P5-02: Matrix Objects and Gridded Plots
    // ==========================================

    [Fact]
    public void MatrixData_Indexing_Interpolation_AndProfileExtraction()
    {
        var matrix = new MatrixData("TestGrid", 10, 10, 0, 9, 0, 9);
        for (int r = 0; r < 10; r++)
        {
            for (int c = 0; c < 10; c++)
            {
                matrix[r, c] = r + c;
            }
        }

        var (minZ, maxZ) = matrix.GetZRange();
        Assert.Equal(0, minZ);
        Assert.Equal(18, maxZ);

        // Bilinear interpolation at center (4.5, 4.5) -> value should be 9.0
        double interp = matrix.Interpolate(4.5, 4.5);
        Assert.Equal(9.0, interp, 3);

        // Line profile from (0, 0) to (9, 9)
        var profile = matrix.ExtractProfile(0, 0, 9, 9, 10);
        Assert.Equal(10, profile.Distances.Length);
        Assert.Equal(10, profile.Values.Length);
        Assert.Equal(0.0, profile.Values[0], 3);
        Assert.Equal(18.0, profile.Values[9], 3);
    }

    [Fact]
    public void MatrixData_InverseDistanceWeighting_CreatesGrid()
    {
        var x = new double[] { 0, 10, 0, 10, 5 };
        var y = new double[] { 0, 0, 10, 10, 5 };
        var z = new double[] { 100, 100, 0, 0, 50 };

        var matrix = MatrixData.FromXYZ(x, y, z, 5, 5, power: 2.0);
        Assert.Equal(5, matrix.RowCount);
        Assert.Equal(5, matrix.ColumnCount);

        var (minZ, maxZ) = matrix.GetZRange();
        Assert.True(minZ >= 0 && maxZ <= 100);
    }

    [Fact]
    public void HeatmapPlotSeries_RendersGridWithColorBar()
    {
        var matrix = new MatrixData("Heat", 4, 4, 0, 3, 0, 3);
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 4; c++)
                matrix[r, c] = r * 10 + c;

        var heatmap = new HeatmapPlotSeries
        {
            Matrix = matrix,
            Colormap = Colormap.Viridis,
            ShowColorScaleBar = true
        };

        var bounds = heatmap.GetDataBounds();
        Assert.Equal(0, bounds.MinX);
        Assert.Equal(3, bounds.MaxX);

        var node = heatmap.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.True(group.Children.Count >= 16); // 16 cells + color bar
    }

    [Fact]
    public void ContourPlotSeries_GeneratesIsolinesViaMarchingSquares()
    {
        var matrix = new MatrixData("Contour", 6, 6, 0, 5, 0, 5);
        for (int r = 0; r < 6; r++)
            for (int c = 0; c < 6; c++)
                matrix[r, c] = Math.Sin(r) + Math.Cos(c);

        var contour = new ContourPlotSeries
        {
            Matrix = matrix,
            LevelCount = 5,
            Colormap = Colormap.Turbo
        };

        var node = contour.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
    }

    // ==========================================
    // P5-03: Specialized 2D Plots
    // ==========================================

    [Fact]
    public void PolarPlotSeries_TransformsThetaRadiusToScreen()
    {
        var theta = new NativeColumn<double>("Theta", [0, 90, 180, 270]);
        var r = new NativeColumn<double>("R", [1, 2, 1, 2]);

        var polar = new PolarPlotSeries
        {
            XColumn = theta,
            YColumn = r,
            AnglesInDegrees = true,
            LineColor = SKColors.Magenta
        };

        var bounds = polar.GetDataBounds();
        Assert.True(bounds.MinX < 0 && bounds.MaxX > 0);
        Assert.True(bounds.MinY < 0 && bounds.MaxY > 0);

        var node = polar.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
    }

    [Fact]
    public void TernaryPlotSeries_TransformsBarycentricCoordinates()
    {
        var colA = new NativeColumn<double>("A", [0.5, 0.2, 0.3]);
        var colB = new NativeColumn<double>("B", [0.3, 0.6, 0.1]);
        var colC = new NativeColumn<double>("C", [0.2, 0.2, 0.6]);

        var ternary = new TernaryPlotSeries
        {
            XColumn = colA,
            YColumn = colB,
            CColumn = colC
        };

        var bounds = ternary.GetDataBounds();
        Assert.Equal(0.0, bounds.MinX);
        Assert.Equal(1.0, bounds.MaxX);

        var node = ternary.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
    }

    [Fact]
    public void RadarPlotSeries_GeneratesPolygonWeb()
    {
        var vals = new NativeColumn<double>("Metrics", [80, 90, 70, 85]);

        var radar = new RadarPlotSeries
        {
            YColumn = vals,
            FillColor = SKColors.Orange
        };

        var node = radar.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
    }

    [Fact]
    public void QuiverPlotSeries_DrawsVectorArrows()
    {
        var x = new NativeColumn<double>("X", [0, 1, 2]);
        var y = new NativeColumn<double>("Y", [0, 1, 2]);
        var u = new NativeColumn<double>("U", [1, 0, -1]);
        var v = new NativeColumn<double>("V", [0, 1, 0]);

        var quiver = new QuiverPlotSeries
        {
            XColumn = x,
            YColumn = y,
            UColumn = u,
            VColumn = v,
            ArrowScale = 1.0f
        };

        var node = quiver.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
    }

    [Fact]
    public void StepPlotSeries_GeneratesStepGeometry()
    {
        var x = new NativeColumn<double>("X", [0, 1, 2, 3]);
        var y = new NativeColumn<double>("Y", [10, 20, 15, 30]);

        var step = new StepPlotSeries
        {
            XColumn = x,
            YColumn = y,
            Mode = StepMode.Pre
        };

        var node = step.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.NotEmpty(group.Children);
    }

    [Fact]
    public void PieDonutPlotSeries_DrawsSlicesAndDonutHole()
    {
        var values = new NativeColumn<double>("Slices", [40, 30, 20, 10]);

        var pie = new PieDonutPlotSeries
        {
            YColumn = values,
            HoleRatio = 0.5f, // Donut
            ShowPercentageLabels = true
        };

        var node = pie.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.True(group.Children.Count >= 4);
    }

    // ==========================================
    // P5-04: 3D Plots and Projections
    // ==========================================

    [Fact]
    public void Camera3D_ProjectsCoordinatesCorrectly()
    {
        var cam = new Camera3D
        {
            AzimuthDeg = 45f,
            ElevationDeg = 30f,
            Distance = 5f
        };

        var bounds = (-10.0, 10.0, -10.0, 10.0, -10.0, 10.0);
        var viewport = new SKRect(0, 0, 400, 300);

        var (sx1, sy1, depth1) = cam.Project(0, 0, 0, bounds, viewport);
        var (sx2, sy2, depth2) = cam.Project(5, 0, 5, bounds, viewport);

        Assert.Equal(200f, sx1, 1);
        Assert.Equal(150f, sy1, 1);
        Assert.NotEqual(sx1, sx2);
        Assert.NotEqual(depth1, depth2);
    }

    [Fact]
    public void Scatter3D_And_Trajectory3D_GenerateSceneNodes()
    {
        var x = new NativeColumn<double>("X", [0, 1, 2, 3]);
        var y = new NativeColumn<double>("Y", [0, 1, 4, 9]);
        var z = new NativeColumn<double>("Z", [1, 2, 3, 4]);

        var scatter3d = new Scatter3DSeries
        {
            XColumn = x,
            YColumn = y,
            ZColumn = z,
            PointSize = 4f
        };

        var traj3d = new Trajectory3DSeries
        {
            XColumn = x,
            YColumn = y,
            ZColumn = z,
            LineWidth = 2f
        };

        var trans = CreateDefaultTransform();
        var sn1 = scatter3d.GenerateSceneNodes(trans);
        var sn2 = traj3d.GenerateSceneNodes(trans);

        Assert.IsType<GroupNode>(sn1);
        Assert.IsType<GroupNode>(sn2);
        Assert.NotEmpty(((GroupNode)sn2).Children);
    }

    [Fact]
    public void Surface3DSeries_GeneratesWireframe()
    {
        var matrix = new MatrixData("Surf", 5, 5, -2, 2, -2, 2);
        for (int r = 0; r < 5; r++)
            for (int c = 0; c < 5; c++)
                matrix[r, c] = r * r + c * c;

        var surf = new Surface3DSeries
        {
            Matrix = matrix,
            Colormap = Colormap.Inferno,
            ShowWireframe = true
        };

        var node = surf.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
    }

    [Fact]
    public void Html3DExporter_GeneratesValidHtmlPayload()
    {
        var matrix = new MatrixData("TestSurface", 4, 4, 0, 3, 0, 3);
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 4; c++)
                matrix[r, c] = r * c;

        string html = Html3DExporter.ExportToHtml(matrix, "Test 3D Export");
        Assert.Contains("<!DOCTYPE html>", html, StringComparison.Ordinal);
        Assert.Contains("Test 3D Export", html, StringComparison.Ordinal);
        Assert.Contains("canvas id=\"cv\"", html, StringComparison.Ordinal);
    }

    // ==========================================
    // P5-05: Multi-Dimensional and Parallel Coordinates
    // ==========================================

    [Fact]
    public void MultiDimensionalScatter_MapsSizeAndColor()
    {
        var x = new NativeColumn<double>("X", [1, 2, 3]);
        var y = new NativeColumn<double>("Y", [10, 20, 30]);
        var size = new NativeColumn<double>("Size", [5, 10, 20]);
        var col = new NativeColumn<double>("Col", [100, 200, 300]);

        var series = new MultiDimensionalScatterSeries
        {
            XColumn = x,
            YColumn = y,
            SizeColumn = size,
            ColorColumn = col,
            Colormap = Colormap.Plasma,
            MinSymbolSize = 3f,
            MaxSymbolSize = 15f
        };

        var node = series.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.Equal(3, group.Children.Count);
    }

    [Fact]
    public void ParallelCoordinatesSeries_RendersMultipleAxes()
    {
        var col1 = new NativeColumn<double>("Dim1", [1, 2, 3]);
        var col2 = new NativeColumn<double>("Dim2", [10, 20, 30]);
        var col3 = new NativeColumn<double>("Dim3", [100, 200, 300]);

        var pc = new ParallelCoordinatesSeries();
        pc.AddDimension(col1);
        pc.AddDimension(col2);
        pc.AddDimension(col3);

        var node = pc.GenerateSceneNodes(CreateDefaultTransform());
        Assert.IsType<GroupNode>(node);
        var group = (GroupNode)node;
        Assert.True(group.Children.Count >= 6); // 3 axes + 3 headers + 3 observation lines
    }

    // ==========================================
    // P5-06: Linked Brushing
    // ==========================================

    [Fact]
    public void LinkedBrushingController_SelectsRowsAndMasksPoints()
    {
        var ws = new Worksheet("DataSheet");
        var xCol = new NativeColumn<double>("X", [1.0, 2.0, 3.0, 4.0, 5.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0, 30.0, 40.0, 50.0]);

        ws.AddColumn(xCol);
        ws.AddColumn(yCol);

        var graph = new GraphModel("BrushGraph");
        var scatter = new ScatterSeries
        {
            XColumn = xCol,
            YColumn = yCol
        };
        graph.Layers[0].AddSeries(scatter);

        var controller = new LinkedBrushingController(graph, ws);
        bool eventFired = false;
        controller.SelectionSynchronized += (s, e) => eventFired = true;

        var transform = new CoordinateTransform(
            new SKRect(0, 0, 500, 500),
            new LinearScale(0, 6),
            new LinearScale(0, 60));

        // Screen rect around point (2.0, 20.0) -> screen coord
        var pt = transform.ToScreen(2.0, 20.0);
        var brushRect = new SKRect(pt.X - 10, pt.Y - 10, pt.X + 10, pt.Y + 10);

        int selectedCount = controller.BrushScreenRect(brushRect, transform);
        Assert.Equal(1, selectedCount);
        Assert.True(eventFired);

        // Now mask brushed points
        controller.MaskBrushedPoints(brushRect, transform);
        Assert.True(yCol.Mask.IsMasked(1)); // row index 1 has value (2.0, 20.0)
        Assert.False(yCol.Mask.IsMasked(0));
    }
}
