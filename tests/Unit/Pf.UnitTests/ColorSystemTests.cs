using System;
using System.Linq;
using Pf.Api;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class ColorSystemTests
{
    [Fact]
    public void ColorblindSimulator_NormalMode_PreservesColor()
    {
        var original = new SKColor(255, 100, 50);
        var simulated = ColorblindSimulator.Simulate(original, ColorblindMode.Normal);
        Assert.Equal(original, simulated);
    }

    [Fact]
    public void ColorblindSimulator_Achromatopsia_ProducesGrayscale()
    {
        var red = new SKColor(255, 0, 0);
        var simRed = ColorblindSimulator.Simulate(red, ColorblindMode.Achromatopsia);
        Assert.Equal(simRed.Red, simRed.Green);
        Assert.Equal(simRed.Green, simRed.Blue);
        Assert.True(simRed.Red > 0);

        var green = new SKColor(0, 255, 0);
        var simGreen = ColorblindSimulator.Simulate(green, ColorblindMode.Achromatopsia);
        Assert.Equal(simGreen.Red, simGreen.Green);
        Assert.Equal(simGreen.Green, simGreen.Blue);
    }

    [Fact]
    public void ColorblindSimulator_DichromacyModes_DifferentiateProperly()
    {
        var pureRed = new SKColor(255, 0, 0);
        var deutRed = ColorblindSimulator.Simulate(pureRed, ColorblindMode.Deuteranopia);
        var protRed = ColorblindSimulator.Simulate(pureRed, ColorblindMode.Protanopia);
        var tritRed = ColorblindSimulator.Simulate(pureRed, ColorblindMode.Tritanopia);

        // Under deuteranopia and protanopia, pure red shifts green/brown
        Assert.True(deutRed.Green > 0);
        Assert.True(protRed.Green > 0);

        // Under tritanopia, red is largely preserved
        Assert.True(tritRed.Red > 200);

        // Color matrix is valid 4x5 array
        var deutMatrix = ColorblindSimulator.GetColorMatrix(ColorblindMode.Deuteranopia);
        Assert.Equal(20, deutMatrix.Length);
    }

    [Fact]
    public void PerceptualPalettes_VerifyOkabeItoAndTolSets()
    {
        var okabe = PerceptualPalettes.OkabeIto;
        Assert.Equal(7, okabe.Count);
        Assert.Equal(new SKColor(230, 159, 0), okabe[0]); // Orange

        var tolBright = PerceptualPalettes.TolBright;
        Assert.Equal(6, tolBright.Count);

        var tolMuted = PerceptualPalettes.TolMuted;
        Assert.Equal(8, tolMuted.Count);

        var cividis = PerceptualPalettes.Cividis;
        var startColor = cividis.Map(0.0, 0.0, 1.0);
        var endColor = cividis.Map(1.0, 0.0, 1.0);
        Assert.Equal(new SKColor(0, 32, 76), startColor);
        Assert.Equal(new SKColor(254, 232, 56), endColor);

        var spectral = PerceptualPalettes.Spectral;
        Assert.Equal(new SKColor(158, 1, 66), spectral.Map(0.0, 0.0, 1.0));
        Assert.Equal(new SKColor(94, 79, 162), spectral.Map(1.0, 0.0, 1.0));
    }

    [Fact]
    public void ColorblindSimulationCommand_UndoRedoRepeat()
    {
        var graph = new GraphModel("TestGraph");
        Assert.Equal(ColorblindMode.Normal, graph.ColorblindMode);

        var cmd = new SetColorblindSimulationCommand(graph, ColorblindMode.Deuteranopia);
        cmd.Do();
        Assert.Equal(ColorblindMode.Deuteranopia, graph.ColorblindMode);

        cmd.Undo();
        Assert.Equal(ColorblindMode.Normal, graph.ColorblindMode);

        cmd.Redo();
        Assert.Equal(ColorblindMode.Deuteranopia, graph.ColorblindMode);

        var graph2 = new GraphModel("Graph2");
        var repeatCmd = Assert.IsAssignableFrom<SetColorblindSimulationCommand>(cmd.CreateRepeatCommand(graph2));
        repeatCmd.Do();
        Assert.Equal(ColorblindMode.Deuteranopia, graph2.ColorblindMode);
    }

    [Fact]
    public void GraphModel_BuildScene_AttachesColorFilterWhenActive()
    {
        var graph = new GraphModel("SceneFilterTest");
        var normalScene = graph.BuildScene(400, 300);
        Assert.Null(normalScene.ColorFilter);

        graph.ColorblindMode = ColorblindMode.Protanopia;
        var filteredScene = graph.BuildScene(400, 300);
        Assert.NotNull(filteredScene.ColorFilter);
    }

    [Fact]
    public void Api_SetColorblindSimulation_And_CreateCustomColormap()
    {
        var session = new PlotforgeSession();
        var graph = session.CreateGraph("ApiColorTest");

        session.SetColorblindSimulation(graph, ColorblindMode.Tritanopia);
        Assert.Equal(ColorblindMode.Tritanopia, graph.ColorblindMode);

        var customMap = session.CreateCustomColormap("NeonHeat",
        [
            (0.0f, new SKColor(0, 0, 0)),
            (0.5f, new SKColor(255, 0, 128)),
            (1.0f, new SKColor(255, 255, 255))
        ]);

        Assert.Equal("NeonHeat", customMap.Name);
        Assert.Equal(3, customMap.Stops.Count);

        var verify = session.VerifyAuditLog();
        Assert.True(verify.IsValid);
        Assert.Contains(session.Audit.Entries, a => a.ActionDescription == "SetColorblindSimulation");
        Assert.Contains(session.Audit.Entries, a => a.ActionDescription == "CreateCustomColormap");
    }
}
