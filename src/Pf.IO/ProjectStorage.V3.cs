using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using SkiaSharp;

namespace Pf.IO;

/// <summary>Reads workbook-only schema 2 projects using the optional graph collection in schema 3.</summary>
public sealed class ProjectV2ToV3Migration : IMigration
{
    /// <inheritdoc />
    public int FromVersion => 2;
    /// <inheritdoc />
    public int ToVersion => 3;
    /// <inheritdoc />
    public string Migrate(string projectJson)
    {
        using var document = JsonDocument.Parse(projectJson);
        return document.RootElement.GetRawText();
    }
}

public static partial class ProjectStorage
{
    private sealed record GraphDto(JsonElement Settings, List<LayerDto> Layers, List<AxisLinkDto> Links, List<JsonElement> Annotations);
    private sealed record AxisLinkDto(int Slave, int Master, AxisLinkMode Mode, double Offset, string? Forward = null, string? Inverse = null);
    private sealed record LayerDto(JsonElement Settings, List<JsonElement> Series);

    private static GraphDto CaptureGraph(GraphModel graph, JsonSerializerOptions options)
    {
        if (graph.Layers.Count == 0 || graph.GetType() != typeof(GraphModel))
            throw new NotSupportedException($"Project saving cannot yet preserve all settings of '{graph.Name}'.");
        var axes = GraphAxes(graph);
        var links = new List<AxisLinkDto>();
        for (int i = 0; i < axes.Length; i++)
        {
            if (axes[i]?.Linkage is not { } link) continue;
            int master = Array.IndexOf(axes, link.MasterAxis);
            var expression = link as ExpressionAxisLinkage;
            if (master < 0 || (expression != null ? !expression.IsPersistable :
                link.Mode == AxisLinkMode.Formula || link.ForwardTransform != null || link.InverseTransform != null))
                throw new NotSupportedException($"Project saving cannot yet preserve the axis link in '{graph.Name}'.");
            links.Add(new AxisLinkDto(i, master, link.Mode, link.Offset, expression?.ForwardExpression, expression?.InverseExpression));
        }
        var layers = new List<LayerDto>();
        foreach (var layer in graph.Layers)
        {
            var series = new List<JsonElement>();
            foreach (var plot in layer.Series)
            {
                if (plot is LineSeries { AreaFill.BetweenWithSeries: not null } ||
                    plot is ScatterSeries { CategoricalMapping: not null })
                    throw new NotSupportedException($"Project saving cannot yet preserve advanced series settings in '{graph.Name}'.");
                series.Add(JsonSerializer.SerializeToElement(plot, options));
            }
            layers.Add(new LayerDto(JsonSerializer.SerializeToElement(layer, options), series));
        }
        return new GraphDto(JsonSerializer.SerializeToElement(graph, options), layers, links,
            graph.Annotations.Select(annotation => JsonSerializer.SerializeToElement(annotation, options)).ToList());
    }

    private static void RestoreGraphs(Folder folder, FolderDto dto, JsonSerializerOptions options)
    {
        foreach (var stored in dto.Graphs)
        {
            if (stored.Layers.Count == 0) throw new InvalidDataException("Graph has no layers.");
            var graph = stored.Settings.Deserialize<GraphModel>(options) ?? throw new InvalidDataException("Missing graph settings.");
            graph.Layers.Clear();
            foreach (var storedLayer in stored.Layers)
            {
                var layer = storedLayer.Settings.Deserialize<GraphLayer>(options) ?? throw new InvalidDataException("Missing layer settings.");
                graph.AddLayer(layer);
                foreach (var plot in storedLayer.Series)
                    layer.AddSeries(plot.Deserialize<IPlotSeries>(options) ?? throw new InvalidDataException("Missing plot settings."));
            }
            var axes = GraphAxes(graph);
            foreach (var link in stored.Links)
            {
                if ((uint)link.Slave >= axes.Length || (uint)link.Master >= axes.Length ||
                    axes[link.Slave] is not { } slave || axes[link.Master] is not { } master ||
                    link.Mode is not (AxisLinkMode.None or AxisLinkMode.Identical or AxisLinkMode.Offset or AxisLinkMode.Formula))
                    throw new InvalidDataException("Invalid saved axis link.");
                slave.Linkage = link.Mode == AxisLinkMode.Formula
                    ? new ExpressionAxisLinkage(master, link.Forward ?? throw new InvalidDataException("Missing axis expression."), link.Inverse)
                    : new AxisLinkage(master, link.Mode) { Offset = link.Offset };
            }
            foreach (var annotation in stored.Annotations)
                graph.Annotations.Add(annotation.Deserialize<AnnotationBase>(options) ?? throw new InvalidDataException("Missing graph annotation."));
            folder.AddItem(graph);
        }
        for (int i = 0; i < dto.Subfolders.Count; i++)
            RestoreGraphs(folder.Subfolders[i], dto.Subfolders[i], options);
    }

    private static Axis?[] GraphAxes(GraphModel graph) =>
        graph.Layers.SelectMany(layer => new Axis?[] { layer.BottomAxis, layer.LeftAxis, layer.TopAxis, layer.RightAxis }).ToArray();

    private static JsonSerializerOptions CreateGraphOptions(Folder root)
    {
        var columns = new List<ColumnBase>();
        CollectColumns(root, columns);
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(ConfigureGraphType);
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = resolver,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
        };
        options.Converters.Add(new PlotColumnConverter(columns.ToDictionary(column => column.Id)));
        options.Converters.Add(new PlotColorConverter());
        options.Converters.Add(new ProjectColormapConverter());
        return options;
    }

    private static void ConfigureGraphType(JsonTypeInfo info)
    {
        for (int i = info.Properties.Count - 1; i >= 0; i--)
        {
            var property = info.Properties[i];
            if (property.Set == null && property.Name is not ("Legend" or "Formatter" or "Strokes"))
                info.Properties.RemoveAt(i);
        }

        if (info.Type == typeof(GraphModel))
            RemoveProperties(info, "TopAxis", "RightAxis", "OverlayNode", "Layers", "Annotations", "Series");
        else if (info.Type == typeof(GraphLayer))
        {
            info.CreateObject = static () => new GraphLayer();
            RemoveProperties(info, "Series");
            PopulateProperty(info, "Legend");
        }
        else if (info.Type == typeof(Axis))
        {
            info.CreateObject = static () => new Axis(AxisPosition.Bottom, new LinearScale());
            RemoveProperties(info, "Linkage", "Context");
            PopulateProperty(info, "Formatter");
            info.Properties.Single(property => property.Name == "Scale").CustomConverter = new ProjectScaleConverter();
            info.OnDeserialized = static value =>
            {
                var axis = (Axis)value;
                if (axis.Scale is BrokenScale scale) axis.Break = scale.Break;
            };
        }
        else if (info.Type == typeof(ScatterSeries))
            RemoveProperties(info, "CategoricalMapping");
        else if (info.Type == typeof(AreaFillConfig))
            RemoveProperties(info, "BetweenWithSeries");
        else if (info.Type == typeof(IPlotSeries))
        {
            info.PolymorphismOptions = new JsonPolymorphismOptions();
            foreach (var type in new[] { typeof(LineSeries), typeof(ScatterSeries), typeof(LineAndSymbolSeries),
                typeof(BarSeries), typeof(HistogramPlotSeries), typeof(BoxPlotSeries), typeof(ViolinPlotSeries),
                typeof(MultiDimensionalScatterSeries) })
                info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(type, type.Name));
        }
        else if (info.Type == typeof(AnnotationBase))
        {
            info.PolymorphismOptions = new JsonPolymorphismOptions();
            foreach (var type in new[] { typeof(TextAnnotation), typeof(ArrowAnnotation), typeof(ShapeAnnotation),
                typeof(CurlyBraceAnnotation), typeof(ScaleBarAnnotation), typeof(CalloutAnnotation), typeof(InkAnnotation) })
                info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(type, type.Name));
        }
        else if (info.Type == typeof(InkAnnotation))
        {
            info.CreateObject = static () => new InkAnnotation();
            PopulateProperty(info, "Strokes");
        }
        else if (info.Type == typeof(IScale))
        {
            info.PolymorphismOptions = new JsonPolymorphismOptions();
            foreach (var type in new[] { typeof(LinearScale), typeof(Log10Scale), typeof(Log2Scale),
                typeof(LnScale), typeof(ReciprocalScale), typeof(DateTimeScale) })
                info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(type, type.Name));
        }
        else if (info.Type == typeof(DateTimeScale))
            info.CreateObject = static () => new DateTimeScale(DateTime.UnixEpoch, DateTime.UnixEpoch.AddDays(1));
    }

    private static void PopulateProperty(JsonTypeInfo info, string name) =>
        info.Properties.Single(property => property.Name == name).ObjectCreationHandling = JsonObjectCreationHandling.Populate;

    private static void RemoveProperties(JsonTypeInfo info, params string[] names)
    {
        for (int i = info.Properties.Count - 1; i >= 0; i--)
            if (names.Contains(info.Properties[i].Name, StringComparer.Ordinal)) info.Properties.RemoveAt(i);
    }

    private sealed class PlotColumnConverter(Dictionary<Guid, ColumnBase> columns) : JsonConverter<IColumn>
    {
        public override IColumn Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            columns.TryGetValue(reader.GetGuid(), out var column) ? column : throw new JsonException("Plot source column is missing.");

        public override void Write(Utf8JsonWriter writer, IColumn value, JsonSerializerOptions options)
        {
            if (!columns.TryGetValue(value.Id, out var column) || !ReferenceEquals(column, value))
                throw new NotSupportedException($"Plot source '{value.Name}' is outside this project.");
            writer.WriteStringValue(value.Id);
        }
    }

    private sealed class PlotColorConverter : JsonConverter<SKColor>
    {
        public override SKColor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetUInt32());
        public override void Write(Utf8JsonWriter writer, SKColor value, JsonSerializerOptions options) => writer.WriteNumberValue((uint)value);
    }
}
