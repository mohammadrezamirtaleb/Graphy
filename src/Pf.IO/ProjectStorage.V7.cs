using System.Text.Json;

namespace Pf.IO;

/// <summary>Upgrades schema 6 projects for the Graphy manifest identity without changing graph or worksheet data.</summary>
public sealed class ProjectV6ToV7Migration : IMigration
{
    /// <inheritdoc />
    public int FromVersion => 6;
    /// <inheritdoc />
    public int ToVersion => 7;
    /// <inheritdoc />
    public string Migrate(string projectJson)
    {
        using var document = JsonDocument.Parse(projectJson);
        return document.RootElement.GetRawText();
    }
}
