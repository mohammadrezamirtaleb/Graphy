using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pf.Core.Plugins;
using Pf.Plugins.Abstractions;
using Xunit;

namespace Pf.UnitTests;

public class PluginSystemTests
{
    private sealed class MockFitPlugin : IFitFunctionPlugin
    {
        public string Id => "mock.fit.gaussian";
        public string Name => "Gaussian Peak Plugin";
        public string Version => "1.0.0";
        public string Author => "Plotforge Team";
        public string Description => "Standard single-peak Gaussian fitting function";

        public string Category => "Peak Functions";
        public IReadOnlyList<string> ParameterNames => ["Amplitude", "Center", "Width"];

        public bool IsInitialized { get; private set; }
        public bool IsShutdown { get; private set; }

        public IReadOnlyList<double> DefaultInitialGuesses(ReadOnlySpan<double> x, ReadOnlySpan<double> y) => [1.0, 0.0, 1.0];

        public double Evaluate(double x, ReadOnlySpan<double> parameters)
        {
            double a = parameters[0];
            double xc = parameters[1];
            double w = parameters[2];
            double diff = (x - xc) / w;
            return a * Math.Exp(-0.5 * diff * diff);
        }

        public void EvaluateDerivatives(double x, ReadOnlySpan<double> parameters, Span<double> gradients)
        {
            double a = parameters[0];
            double xc = parameters[1];
            double w = parameters[2];
            double diff = (x - xc) / w;
            double expPart = Math.Exp(-0.5 * diff * diff);

            gradients[0] = expPart; // d/da
            gradients[1] = a * expPart * (diff / w); // d/dxc
            gradients[2] = a * expPart * (diff * diff / w); // d/dw
        }

        public void Initialize(IPluginHostContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            IsInitialized = true;
            context.Log($"Initialized {Name}");
        }

        public void Shutdown()
        {
            IsShutdown = true;
        }
    }

    [Fact]
    public void PluginManager_RegistersAndRetrieves_SpecificPluginTypes()
    {
        using var manager = new PluginManager();
        var mockPlugin = new MockFitPlugin();

        manager.RegisterPluginInstance(mockPlugin);

        Assert.True(mockPlugin.IsInitialized);
        Assert.Single(manager.LoadedPlugins);

        var fitPlugins = manager.GetPlugins<IFitFunctionPlugin>().ToList();
        Assert.Single(fitPlugins);
        Assert.Equal("mock.fit.gaussian", fitPlugins[0].Id);
        Assert.Equal("Peak Functions", fitPlugins[0].Category);

        // Verify mathematical evaluation
        double y = fitPlugins[0].Evaluate(0.0, [2.0, 0.0, 1.0]);
        Assert.Equal(2.0, y, precision: 6);

        double[] gradients = new double[3];
        fitPlugins[0].EvaluateDerivatives(0.0, [2.0, 0.0, 1.0], gradients);
        Assert.Equal(1.0, gradients[0], precision: 6);
        Assert.Equal(0.0, gradients[1], precision: 6);
        Assert.Equal(0.0, gradients[2], precision: 6);
    }

    [Fact]
    public void PluginHostContext_AllowsServiceRegistrationAndLogging()
    {
        var host = new PluginHostContext();
        using var dummyService = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);

        host.RegisterService<TextWriter>(dummyService);
        var retrieved = host.GetService<TextWriter>();
        Assert.Same(dummyService, retrieved);

        host.Log("System message test");
        Assert.Single(host.Logs);
        Assert.Contains("System message test", host.Logs[0], StringComparison.Ordinal);
    }

    [Fact]
    public void PluginManager_UnloadPlugin_CallsShutdownAndRemovesFromRegistry()
    {
        using var manager = new PluginManager();
        var mockPlugin = new MockFitPlugin();

        manager.RegisterPluginInstance(mockPlugin);
        Assert.False(mockPlugin.IsShutdown);

        bool removed = manager.UnloadPlugin("mock.fit.gaussian");
        Assert.True(removed);
        Assert.True(mockPlugin.IsShutdown);
        Assert.Empty(manager.LoadedPlugins);
    }

    [Fact]
    public void PluginManager_LoadMissingAssembly_ThrowsFileNotFoundException()
    {
        using var manager = new PluginManager();
        Assert.Throws<FileNotFoundException>(() =>
            manager.LoadPluginFromAssembly("NonExistentPluginAssembly.dll"));
    }
}
