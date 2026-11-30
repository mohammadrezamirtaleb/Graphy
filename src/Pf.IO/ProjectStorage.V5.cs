using System.Text.Json;
using System.Text.Json.Serialization;
using Pf.Plot;
using SkiaSharp;

namespace Pf.IO;

/// <summary>Upgrades schema 4 projects; absent marker mappings retain their previous defaults.</summary>
public sealed class ProjectV4ToV5Migration : IMigration
{
    /// <inheritdoc />
    public int FromVersion => 4;
    /// <inheritdoc />
    public int ToVersion => 5;
    /// <inheritdoc />
    public string Migrate(string projectJson)
    {
        using var document = JsonDocument.Parse(projectJson);
        return document.RootElement.GetRawText();
    }
}

public static partial class ProjectStorage
{
    private sealed class ProjectColormapConverter : JsonConverter<Colormap>
    {
        private sealed record StopDto(float Position, SKColor Color);
        private sealed record ColormapDto(string Name, bool IsInverted, StopDto[] Stops);

        public override Colormap Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var stored = JsonSerializer.Deserialize<ColormapDto>(ref reader, options);
            if (stored?.Name == null || stored.Stops == null)
                throw new JsonException("Missing saved colormap settings.");
            return new Colormap(stored.Name, stored.Stops.Select(stop => (stop.Position, stop.Color)).ToArray(), stored.IsInverted);
        }

        public override void Write(Utf8JsonWriter writer, Colormap value, JsonSerializerOptions options)
        {
            if (value.GetType() != typeof(Colormap))
                throw new NotSupportedException("Project saving cannot preserve a custom colormap implementation.");
            JsonSerializer.Serialize(writer, new ColormapDto(value.Name, value.IsInverted,
                value.Stops.Select(stop => new StopDto(stop.Stop, stop.Color)).ToArray()), options);
        }
    }
}
