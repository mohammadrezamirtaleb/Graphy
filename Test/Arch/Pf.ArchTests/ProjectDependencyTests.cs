using System.Xml.Linq;

namespace Pf.ArchTests;

public sealed class ProjectDependencyTests
{
    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Plotforge.slnx")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Run architecture tests from a Graphy checkout.");
    }

    [Fact]
    public void EveryProductionProject_IsIncludedInSolution_AndHasNoDependencyCycle()
    {
        string root = FindRoot();
        var paths = Directory.GetFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories);
        var solution = XDocument.Load(Path.Combine(root, "Plotforge.slnx"));
        var included = solution.Descendants("Project")
            .Select(project => Path.GetFullPath(Path.Combine(root, (string)project.Attribute("Path")!)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var dependencies = paths.ToDictionary(Path.GetFullPath, path => XDocument.Load(path)
            .Descendants("ProjectReference")
            .Select(reference => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, (string)reference.Attribute("Include")!)))
            .ToArray(), StringComparer.OrdinalIgnoreCase);

        foreach (var project in dependencies.Keys)
        {
            Assert.Contains(project, included);
            Visit(project, new HashSet<string>(StringComparer.OrdinalIgnoreCase), dependencies);
        }
    }

    private static void Visit(string project, HashSet<string> ancestors, Dictionary<string, string[]> dependencies)
    {
        Assert.True(ancestors.Add(project), "Project dependency cycle through " + project);
        Assert.True(dependencies.TryGetValue(project, out var references), "Unknown project reference " + project);
        foreach (var reference in references!)
            Visit(reference, ancestors, dependencies);
        ancestors.Remove(project);
    }

    [Theory]
    [InlineData("Pf.Core", "Pf.Plugins.Abstractions")]
    [InlineData("Pf.Data", "Pf.Core")]
    [InlineData("Pf.Expr", "Pf.Core,Pf.Data")]
    [InlineData("Pf.Analysis", "")]
    [InlineData("Pf.Render", "")]
    [InlineData("Pf.Plot", "Pf.Core,Pf.Data,Pf.Expr,Pf.Render")]
    [InlineData("Pf.IO", "Pf.Core,Pf.Data,Pf.Plot")]
    [InlineData("Pf.Plugins.Abstractions", "")]
    public void FoundationalProjects_OnlyReferenceApprovedLayers(string project, string allowed)
    {
        var document = XDocument.Load(Path.Combine(FindRoot(), "src", project, project + ".csproj"));
        var names = document.Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension((string)reference.Attribute("Include")!));
        foreach (string name in names)
            Assert.Contains(name, allowed.Split(',', StringSplitOptions.RemoveEmptyEntries));
        Assert.DoesNotContain(document.Descendants("UseWPF"), element => element.Value == "true");
    }
}
