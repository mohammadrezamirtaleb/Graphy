using Pf.Core;
using Pf.IO;
using Pf.Plot;

namespace Pf.UnitTests;

public sealed class ProjectV4Tests
{
    [Fact]
    public void Schema3Graph_MigratesWithoutAddingABreak()
    {
        string path = Path.Combine(Path.GetTempPath(), "pfv3-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = new Project("Legacy graph");
            var graph = new GraphModel("Figure");
            graph.BottomAxis.Scale = new Log2Scale(1, 128);
            project.RootFolder.AddItem(graph);
            ProjectStorage.Save(project, path, true);
            string manifestPath = Path.Combine(path, "manifest.json");
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(manifestPath))!;
            manifest["SchemaVersion"] = 3;
            File.WriteAllText(manifestPath, manifest.ToJsonString());
            var restored = Assert.IsType<GraphModel>(Assert.Single(ProjectStorage.Load(path).RootFolder.Items));
            Assert.IsType<Log2Scale>(restored.BottomAxis.Scale);
            Assert.Equal(128, restored.BottomAxis.Scale.Max);
            Assert.Null(restored.BottomAxis.Break);
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AxisBreak_RoundTripPreservesScaleAndRemainsEditable(bool folderMode)
    {
        var project = new Project("Broken axis");
        var graph = new GraphModel("Figure");
        project.RootFolder.AddItem(graph);
        graph.BottomAxis.Scale = new Log10Scale(1, 1000);
        graph.BottomAxis.AddBreak(10, 100, 0.4f);
        graph.BottomAxis.Break!.GapPixels = 18;
        graph.BottomAxis.Break.Style = BreakStyle.StraightGap;
        graph.BottomAxis.Scale.IsInverted = true;
        string path = Path.Combine(Path.GetTempPath(), "pfv4-" + Guid.NewGuid().ToString("N"));
        try
        {
            ProjectStorage.Save(project, path, folderMode);
            var restored = Assert.IsType<GraphModel>(Assert.Single(ProjectStorage.Load(path).RootFolder.Items));
            var scale = Assert.IsType<BrokenScale>(restored.BottomAxis.Scale);
            Assert.IsType<Log10Scale>(scale.BaseScale);
            Assert.Same(restored.BottomAxis.Break, scale.Break);
            Assert.Equal(18, scale.Break.GapPixels);
            Assert.Equal(BreakStyle.StraightGap, scale.Break.Style);
            Assert.True(scale.IsInverted);
            Assert.False(scale.BaseScale.IsInverted);
            Assert.Equal(4, ProjectStorage.CurrentSchemaVersion);
            Assert.Equal(graph.BottomAxis.Scale.Transform(500), scale.Transform(500));
            var command = new RemoveAxisBreakCommand(restored.BottomAxis);
            command.Do();
            Assert.IsType<Log10Scale>(restored.BottomAxis.Scale);
            command.Undo();
            Assert.Same(scale, restored.BottomAxis.Scale);
        }
        finally
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
            else if (File.Exists(path)) File.Delete(path);
        }
    }
}
