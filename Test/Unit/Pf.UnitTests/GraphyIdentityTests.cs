using System.Text.Json.Nodes;
using Pf.Core;
using Pf.IO;
using Pf.Plot;

namespace Pf.UnitTests;

public sealed class GraphyIdentityTests
{
    [Fact]
    public void Manifest_DefaultsToCurrentGraphyIdentity()
    {
        var manifest = new ProjectManifest();
        Assert.Equal("GraphyProject", manifest.Format);
        Assert.Equal(ProjectStorage.CurrentSchemaVersion, manifest.SchemaVersion);
    }

    [Fact]
    public void Schema6Project_RetainsDataAndIsResavedWithGraphyManifest()
    {
        string path = Path.Combine(Path.GetTempPath(), "graphy-identity-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = new Project("Legacy scientific project");
            var graph = new GraphModel("Figure");
            graph.LeftAxis.Linkage = new ExpressionAxisLinkage(graph.BottomAxis, "x * 2");
            project.RootFolder.AddItem(graph);
            ProjectStorage.Save(project, path, true);
            string manifestPath = Path.Combine(path, "manifest.json");
            var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!;
            manifest["SchemaVersion"] = 6;
            manifest["Format"] = "LegacyScientificProject";
            File.WriteAllText(manifestPath, manifest.ToJsonString());
            var restored = ProjectStorage.Load(path);
            var restoredGraph = Assert.IsType<GraphModel>(Assert.Single(restored.RootFolder.Items));
            Assert.Equal(6, restoredGraph.LeftAxis.Linkage!.ForwardTransform!(3));
            ProjectStorage.Save(restored, path, true);
            var saved = JsonNode.Parse(File.ReadAllText(manifestPath))!;
            Assert.Equal("GraphyProject", saved["Format"]!.GetValue<string>());
            Assert.Equal(7, saved["SchemaVersion"]!.GetValue<int>());
            Assert.Equal(project.Name, restored.Name);
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
    }
}
