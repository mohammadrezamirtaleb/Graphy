using Pf.Core;
using Pf.Data;
using Pf.IO;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;

namespace Pf.UnitTests;

public sealed class ProjectMappedScatterTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ForeignMappingColumn_IsRejectedWithoutOverwritingProject(bool folderMode, bool sizeMapping)
    {
        string path = Path.Combine(Path.GetTempPath(), "foreign-mapping-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = new Project("Original");
            ProjectStorage.Save(project, path, folderMode);
            var foreign = new NativeColumn<double>("Foreign", [1, 2]);
            var graph = new GraphModel("Figure");
            graph.AddSeries(sizeMapping
                ? new MultiDimensionalScatterSeries { SizeColumn = foreign }
                : new ScatterSeries { ColorColumn = foreign, Colormap = Colormap.Viridis });
            project.RootFolder.AddItem(graph);
            project.Name = "Changed";
            Assert.Throws<NotSupportedException>(() => ProjectStorage.Save(project, path, folderMode));
            Assert.Equal("Original", ProjectStorage.Load(path).Name);
        }
        finally
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
            else if (File.Exists(path)) File.Delete(path);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void MappedScatter_RoundTripPreservesAppearanceAndLiveColumnReferences(bool folderMode, bool bubble)
    {
        var project = new Project("Mapped points");
        var workbook = new Workbook("Data");
        project.RootFolder.AddItem(workbook);
        var x = new NativeColumn<double>("X", [1, 2, 3]);
        var y = new NativeColumn<double>("Y", [4, 5, 6]);
        var color = new NativeColumn<double>("Intensity", [0, 0.4, 1]);
        var size = new NativeColumn<double>("Area", [2, 5, 10]);
        foreach (var column in new[] { x, y, color, size }) workbook[0].AddColumn(column);
        var map = new Colormap("Custom orange", [(0f, new SKColor(20, 40, 60, 100)), (0.3f, SKColors.Orange), (1f, SKColors.White)], true);
        IPlotSeries series = bubble
            ? new MultiDimensionalScatterSeries { XColumn = x, YColumn = y, ColorColumn = color, SizeColumn = size,
                Colormap = map, MinSymbolSize = 4, MaxSymbolSize = 25, Alpha = 170, DefaultShape = MarkerShape.Diamond }
            : new ScatterSeries { XColumn = x, YColumn = y, ColorColumn = color, Colormap = map,
                ColorMin = -0.5, ColorMax = 1.5, Size = 9, Shape = MarkerShape.Square };
        var graph = new GraphModel("Figure");
        graph.AddSeries(series);
        project.RootFolder.AddItem(graph);
        string path = Path.Combine(Path.GetTempPath(), "mapped-" + Guid.NewGuid().ToString("N"));
        try
        {
            ProjectStorage.Save(project, path, folderMode);
            var loaded = ProjectStorage.Load(path);
            var restoredSheet = Assert.Single(loaded.RootFolder.Items.OfType<Workbook>())[0];
            var restored = Assert.Single(Assert.Single(loaded.RootFolder.Items.OfType<GraphModel>()).Series);
            Assert.Same(restoredSheet[0], restored.XColumn);
            Assert.Same(restoredSheet[1], restored.YColumn);
            Colormap restoredMap;
            if (bubble)
            {
                var mapped = Assert.IsType<MultiDimensionalScatterSeries>(restored);
                Assert.Same(restoredSheet[2], mapped.ColorColumn);
                Assert.Same(restoredSheet[3], mapped.SizeColumn);
                restoredMap = mapped.Colormap;
            }
            else
            {
                var mapped = Assert.IsType<ScatterSeries>(restored);
                Assert.Same(restoredSheet[2], mapped.ColorColumn);
                Assert.Equal(-0.5, mapped.ColorMin);
                Assert.Equal(1.5, mapped.ColorMax);
                restoredMap = Assert.IsType<Colormap>(mapped.Colormap);
                var command = new ConfigureColormapCommand(mapped, Colormap.Viridis, restoredSheet[1]);
                command.Do();
                command.Undo();
                Assert.Same(restoredMap, mapped.Colormap);
            }
            Assert.Equal(map.Name, restoredMap.Name);
            Assert.True(restoredMap.IsInverted);
            Assert.Equal(map.Stops, restoredMap.Stops);
            var transform = new CoordinateTransform(new SKRect(0, 0, 400, 300), new LinearScale(0, 4), new LinearScale(0, 7));
            Assert.Equal(Markers(series, transform), Markers(restored, transform));
            Assert.IsType<NativeColumn<double>>(restoredSheet[2])[0] = 0.8;
            Assert.NotEqual(Markers(series, transform), Markers(restored, transform));
        }
        finally
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
            else if (File.Exists(path)) File.Delete(path);
        }
    }

    private static (SKColor Color, float Size, MarkerShape Shape, SKPoint Point)[] Markers(IPlotSeries series, CoordinateTransform transform) =>
        Assert.IsType<GroupNode>(series.GenerateSceneNodes(transform)).Children.Cast<MarkerNode>()
            .SelectMany(marker => Assert.IsAssignableFrom<IEnumerable<SKPoint>>(marker.Points).Select(point => (marker.FillColor, marker.Size, marker.Shape, point))).ToArray();
}
