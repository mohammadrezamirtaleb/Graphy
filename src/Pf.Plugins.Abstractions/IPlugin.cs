using System;
using System.Collections.Generic;

namespace Pf.Plugins.Abstractions;

public interface IPluginHostContext
{
    void RegisterService<TService>(TService service) where TService : class;
    TService? GetService<TService>() where TService : class;
    void Log(string message);
}

public interface IPlugin
{
    string Id { get; }
    string Name { get; }
    string Version { get; }
    string Author { get; }
    string Description { get; }

    void Initialize(IPluginHostContext context);
    void Shutdown();
}

public interface IFitFunctionPlugin : IPlugin
{
    string Category { get; }
    IReadOnlyList<string> ParameterNames { get; }
    IReadOnlyList<double> DefaultInitialGuesses(ReadOnlySpan<double> x, ReadOnlySpan<double> y);
    double Evaluate(double x, ReadOnlySpan<double> parameters);
    void EvaluateDerivatives(double x, ReadOnlySpan<double> parameters, Span<double> gradients);
}

public interface IImporterPlugin : IPlugin
{
    IReadOnlyList<string> SupportedExtensions { get; }
    bool CanImport(string filePath);
}

public interface IExporterPlugin : IPlugin
{
    string FormatName { get; }
    IReadOnlyList<string> SupportedExtensions { get; }
}

public interface IPlotTypePlugin : IPlugin
{
    string PlotCategory { get; }
    string DisplayName { get; }
    string IconKey { get; }
}

public interface IAnalysisToolPlugin : IPlugin
{
    string ToolCategory { get; }
    string ToolName { get; }
}
