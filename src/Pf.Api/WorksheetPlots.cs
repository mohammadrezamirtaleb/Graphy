using System.Globalization;
using Pf.Core;
using Pf.Data;
using Pf.Plot;

namespace Pf.Api;

/// <summary>Plot types that can be created directly from worksheet columns.</summary>
public enum PlotKind
{
    Line, Scatter, LineAndSymbol, Column, Bar, Histogram, Box, Violin
}

public sealed partial class PlotforgeSession
{
    /// <summary>Creates and attaches an undoable plot using columns from this project.</summary>
    public GraphModel CreateWorksheetPlot(PlotKind kind, NativeColumn<double> y, NativeColumn<double>? x = null)
    {
        ArgumentNullException.ThrowIfNull(y);
        bool distribution = kind is PlotKind.Histogram or PlotKind.Box or PlotKind.Violin;
        if (distribution) x = null;
        if (!OwnsObject(y) || y.RowCount == 0 || (x != null && (!OwnsObject(x) || x.RowCount == 0)))
            throw new ArgumentException("Select numeric columns with data from the current project.");

        PlotSeriesBase series = kind switch
        {
            PlotKind.Line => new LineSeries(),
            PlotKind.Scatter => new ScatterSeries(),
            PlotKind.LineAndSymbol => new LineAndSymbolSeries(),
            PlotKind.Column => new BarSeries(),
            PlotKind.Bar => new BarSeries { Orientation = BarOrientation.Horizontal },
            PlotKind.Histogram => new HistogramPlotSeries(),
            PlotKind.Box => new BoxPlotSeries(),
            PlotKind.Violin => new ViolinPlotSeries(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string yLabel = Label(y);
        series.Name = yLabel;
        series.XColumn = x;
        series.YColumn = y;
        var graph = new GraphModel(NextGraphName()) { Title = distribution ? yLabel : $"{yLabel} vs {Label(x)}" };
        if (kind == PlotKind.Bar)
        {
            graph.BottomAxis.Title = yLabel;
            graph.LeftAxis.Title = Label(x);
        }
        else if (kind == PlotKind.Histogram)
        {
            graph.BottomAxis.Title = yLabel;
            graph.LeftAxis.Title = "Frequency";
        }
        graph.AddSeries(series);
        graph.AutoFitBounds();
        AttachGraph(graph);
        return graph;
    }

    /// <summary>Creates and attaches the configured plot from Plot Setup.</summary>
    public GraphModel CreateConfiguredPlot(PlotSuggestion suggestion)
    {
        ValidatePlotSuggestion(suggestion);
        var graph = suggestion.CreateGraph(NextGraphName());
        AttachGraph(graph);
        return graph;
    }

    /// <summary>Adds the configured series to an existing graph as one undoable action.</summary>
    public void AppendConfiguredPlot(GraphModel graph, PlotSuggestion suggestion)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (!OwnsObject(graph)) throw new ArgumentException("Select a graph from this project.", nameof(graph));
        ValidatePlotSuggestion(suggestion);
        var command = new AppendPlotCommand(graph, suggestion.CreateSeries());
        Commands.Execute(command);
        Audit.Append(Environment.UserName, "AppendConfiguredPlot", command.ToScript(), graph.Id.ToString("N"));
    }

    private void ValidatePlotSuggestion(PlotSuggestion suggestion)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        if (suggestion.YColumns.Count == 0 || suggestion.YColumns.Any(column => !IsPlotSource(column)) ||
            (suggestion.XColumn != null && !IsPlotSource(suggestion.XColumn)) ||
            (suggestion.YErrorColumn != null && !IsPlotSource(suggestion.YErrorColumn)))
            throw new ArgumentException("Select numeric columns with data from the current project.", nameof(suggestion));
    }

    private bool IsPlotSource(IColumn column) => column is NativeColumn<double> { RowCount: > 0 } source && OwnsObject(source);

    private string NextGraphName()
    {
        var folder = Project.RootFolder;
        int index = folder.Items.Count;
        string name;
        do { name = "Graph" + (++index).ToString(CultureInfo.InvariantCulture); }
        while (folder.Items.Any(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)));
        return name;
    }

    /// <summary>Attaches a newly prepared graph to the project as one undoable action.</summary>
    public void AttachGraph(GraphModel graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (graph.Parent != null) throw new ArgumentException("Graph already belongs to a folder.", nameof(graph));
        var command = new AttachGraphCommand(Project.RootFolder, graph);
        Commands.Execute(command);
        Audit.Append(Environment.UserName, "AttachGraph", command.ToScript(), graph.Id.ToString("N"));
    }

    private bool OwnsObject(ProjectObject item)
    {
        ProjectObject? root = item;
        while (root?.Parent != null) root = root.Parent;
        return ReferenceEquals(root, Project) || ReferenceEquals(root, Project.RootFolder);
    }

    private static string Label(IColumn? column) => column == null ? "Index" :
        string.IsNullOrWhiteSpace(column.LongName) ? column.Name : column.LongName;

    private sealed class AppendPlotCommand(GraphModel graph, IReadOnlyList<IPlotSeries> series) : ICommand
    {
        private readonly (IScale Scale, double Min, double Max)[] _previousBounds = graph.Layers
            .SelectMany(layer => new Axis?[] { layer.BottomAxis, layer.LeftAxis, layer.TopAxis, layer.RightAxis })
            .OfType<Axis>().Select(axis => (axis.Scale, axis.Scale.Min, axis.Scale.Max)).ToArray();

        public string Description => "Add plot series to " + graph.Name;
        public void Do()
        {
            foreach (var plot in series) graph.AddSeries(plot);
            graph.AutoFitBounds();
        }
        public void Undo()
        {
            foreach (var plot in series) graph.PrimaryLayer.RemoveSeries(plot);
            foreach (var (scale, min, max) in _previousBounds)
            {
                scale.Min = min;
                scale.Max = max;
            }
            graph.Touch();
        }
        public bool TryMerge(ICommand nextCommand) => false;
        public string ToScript() => $"AppendConfiguredPlot({graph.Id:N})";
    }

    private sealed class AttachGraphCommand(Folder folder, GraphModel graph) : ICommand
    {
        public string Description => "Create graph " + graph.Name;
        public void Do() => folder.AddItem(graph);
        public void Undo() => folder.RemoveItem(graph);
        public bool TryMerge(ICommand nextCommand) => false;
        public string ToScript() => $"AttachGraph({graph.Id:N})";
    }
}
