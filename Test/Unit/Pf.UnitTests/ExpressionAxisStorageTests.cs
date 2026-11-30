using Pf.Api;
using Pf.Core;
using Pf.IO;
using Pf.Plot;

namespace Pf.UnitTests;

public sealed class ExpressionAxisStorageTests
{
    [Fact]
    public void ReplacedDelegate_CannotBeSavedAsItsOldExpression()
    {
        string path = Path.Combine(Path.GetTempPath(), "axis-delegate-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = new Project("Original");
            var graph = new GraphModel("Figure");
            project.RootFolder.AddItem(graph);
            var link = new ExpressionAxisLinkage(graph.BottomAxis, "x * 2");
            graph.LeftAxis.Linkage = link;
            ProjectStorage.Save(project, path);
            link.ForwardTransform = value => value * 3;
            Assert.Throws<NotSupportedException>(() => ProjectStorage.Save(project, path));
            var restored = Assert.IsType<GraphModel>(Assert.Single(ProjectStorage.Load(path).RootFolder.Items));
            Assert.Equal(4, restored.LeftAxis.Linkage!.ForwardTransform!(2));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Theory]
    [InlineData("x ^ 2", 3, 9)]
    [InlineData("sqrt(x) + abs(-2)", 9, 5)]
    [InlineData("log10(x)", 100, 2)]
    public void ScalarExpressions_AreCompiled(string text, double input, double expected)
    {
        var link = new ExpressionAxisLinkage(new Axis(AxisPosition.Bottom, new LinearScale()), text);
        Assert.Equal(expected, link.ForwardTransform!(input), 10);
        Assert.Null(link.InverseTransform);
        Assert.True(link.IsPersistable);
        link.ForwardTransform = value => value;
        Assert.False(link.IsPersistable);
    }

    [Theory]
    [InlineData("col(1)")]
    [InlineData("mean(x)")]
    [InlineData("unknown")]
    [InlineData("1 / 0")]
    public void InvalidExpression_DoesNotChangeRangeOrHistory(string text)
    {
        var session = new PlotforgeSession(new Project("Test"));
        var master = new Axis(AxisPosition.Bottom, new LinearScale(0, 100));
        var slave = new Axis(AxisPosition.Left, new LinearScale(-5, 5));
        Assert.Throws<ArgumentException>(() => session.LinkAxesByExpression(slave, master, text));
        Assert.Null(slave.Linkage);
        Assert.Equal(-5, slave.Scale.Min);
        Assert.False(session.Undo());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FormulaLink_ReopensWithLiveMasterAndInverse(bool folderMode)
    {
        string path = Path.Combine(Path.GetTempPath(), "axis-formula-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = new Project("Temperature");
            var graph = new GraphModel("Figure");
            project.RootFolder.AddItem(graph);
            graph.BottomAxis.Scale = new LinearScale(0, 100);
            var session = new PlotforgeSession(project);
            session.LinkAxesByExpression(graph.LeftAxis, graph.BottomAxis, "x * 1.8 + 32", "(x - 32) / 1.8");
            ProjectStorage.Save(project, path, folderMode);
            var restored = Assert.IsType<GraphModel>(Assert.Single(ProjectStorage.Load(path).RootFolder.Items));
            var link = Assert.IsType<ExpressionAxisLinkage>(restored.LeftAxis.Linkage);
            Assert.Same(restored.BottomAxis, link.MasterAxis);
            Assert.Equal(212, link.ForwardTransform!(100), 10);
            Assert.Equal(100, link.InverseTransform!(212), 10);
            restored.BottomAxis.Scale.Max = 200;
            link.ApplyToSlave(restored.LeftAxis);
            Assert.Equal(392, restored.LeftAxis.Scale.Max, 10);
        }
        finally
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
            else if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void LinkUndo_RestoresOriginalUnlinkedRange()
    {
        var master = new Axis(AxisPosition.Bottom, new LinearScale(0, 100));
        var slave = new Axis(AxisPosition.Left, new LinearScale(-5, 5));
        var command = new LinkAxesCommand(slave, AxisLinkage.CreateOffset(master, 10));
        command.Do();
        command.Undo();
        Assert.Null(slave.Linkage);
        Assert.Equal(-5, slave.Scale.Min);
        Assert.Equal(5, slave.Scale.Max);
    }
}
