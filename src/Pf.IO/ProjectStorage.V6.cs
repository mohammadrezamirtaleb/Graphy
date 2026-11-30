using System.Text.Json;

namespace Pf.IO;

/// <summary>Upgrades schema 5 projects; existing axis links need no expression metadata.</summary>
public sealed class ProjectV5ToV6Migration : IMigration
{
    /// <inheritdoc />
    public int FromVersion => 5;
    /// <inheritdoc />
    public int ToVersion => 6;
    /// <inheritdoc />
    public string Migrate(string projectJson)
    {
        using var document = JsonDocument.Parse(projectJson);
        return document.RootElement.GetRawText();
    }
}
