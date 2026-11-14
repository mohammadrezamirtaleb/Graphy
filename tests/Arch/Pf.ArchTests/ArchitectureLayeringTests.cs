using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace Pf.ArchTests;

public class ArchitectureLayeringTests
{
    private static readonly Assembly[] NonUiAssemblies =
    [
        typeof(Core.DummyCore).Assembly,
        typeof(Data.DummyData).Assembly,
        typeof(Expr.DummyExpr).Assembly,
        typeof(Analysis.DummyAnalysis).Assembly,
        typeof(Plot.DummyPlot).Assembly,
        typeof(Render.DummyRender).Assembly,
        typeof(IO.DummyIO).Assembly,
        typeof(Api.PlotforgeSession).Assembly,
        typeof(Scripting.ScriptEngine).Assembly,
        typeof(Plugins.Abstractions.IPlugin).Assembly
    ];

    [Fact]
    public void CoreAssemblies_MustNeverReference_WpfOrSystemWindows()
    {
        var forbiddenDependencies = new[]
        {
            "PresentationFramework",
            "PresentationCore",
            "WindowsBase",
            "System.Windows",
            "Pf.App"
        };

        foreach (var assembly in NonUiAssemblies)
        {
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(),
                reference => forbiddenDependencies.Contains(reference.Name, StringComparer.Ordinal));
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenDependencies)
                .GetResult();

            Assert.True(
                result.IsSuccessful, 
                $"Assembly {assembly.GetName().Name} violates architectural layering by referencing forbidden UI dependencies.");
        }
    }

    [Fact]
    public void CoreLibrary_MustNotDependOn_HigherLevelLibraries()
    {
        var forbiddenForCore = new[]
        {
            "Pf.Data",
            "Pf.Expr",
            "Pf.Analysis",
            "Pf.Plot",
            "Pf.Render",
            "Pf.IO",
            "Pf.Api",
            "Pf.App",
            "Pf.Cli",
            "Pf.Com"
        };

        var result = Types.InAssembly(typeof(Core.DummyCore).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenForCore)
            .GetResult();

        Assert.True(result.IsSuccessful, "Pf.Core must be the foundational library without upwards dependencies.");
    }
}
