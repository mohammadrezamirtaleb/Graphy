using System.Text.Json;
using System.Text.Json.Serialization;
using Pf.Plot;

namespace Pf.IO;

/// <summary>Upgrades schema 3 projects; existing unbroken axes retain their settings.</summary>
public sealed class ProjectV3ToV4Migration : IMigration
{
    /// <inheritdoc />
    public int FromVersion => 3;
    /// <inheritdoc />
    public int ToVersion => 4;
    /// <inheritdoc />
    public string Migrate(string projectJson)
    {
        using var document = JsonDocument.Parse(projectJson);
        return document.RootElement.GetRawText();
    }
}

public static partial class ProjectStorage
{
    private sealed class ProjectScaleConverter : JsonConverter<IScale>
    {
        private sealed record BrokenScaleDto(IScale BaseScale, AxisBreak Break, double Min, double Max, bool IsInverted);

        public override IScale Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            string? kind = root.GetProperty("$type").GetString();
            if (kind == nameof(BrokenScale))
            {
                var stored = root.Deserialize<BrokenScaleDto>(options) ?? throw new JsonException("Missing broken scale.");
                return new BrokenScale(stored.BaseScale, stored.Break)
                { Min = stored.Min, Max = stored.Max, IsInverted = stored.IsInverted };
            }
            Type type = kind switch
            {
                nameof(LinearScale) => typeof(LinearScale), nameof(Log10Scale) => typeof(Log10Scale),
                nameof(Log2Scale) => typeof(Log2Scale), nameof(LnScale) => typeof(LnScale),
                nameof(ReciprocalScale) => typeof(ReciprocalScale), nameof(DateTimeScale) => typeof(DateTimeScale),
                _ => throw new JsonException("Unsupported saved axis scale.")
            };
            return (IScale)(root.Deserialize(type, options) ?? throw new JsonException("Missing scale."));
        }

        public override void Write(Utf8JsonWriter writer, IScale value, JsonSerializerOptions options)
        {
            JsonElement settings = value is BrokenScale broken
                ? JsonSerializer.SerializeToElement(new BrokenScaleDto(broken.BaseScale, broken.Break, broken.Min, broken.Max, broken.IsInverted), options)
                : JsonSerializer.SerializeToElement(value, options);
            writer.WriteStartObject();
            if (value is BrokenScale) writer.WriteString("$type", nameof(BrokenScale));
            foreach (var property in settings.EnumerateObject()) property.WriteTo(writer);
            writer.WriteEndObject();
        }
    }
}
