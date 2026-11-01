using System;
using System.IO;
using System.Text.Json;

namespace Pf.IO;

/// <summary>
/// Serializable configuration profile for importing tabular CSV/TXT files.
/// </summary>
public sealed class ImportProfile
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string Name { get; set; } = "Default";
    public char? Delimiter { get; set; }
    public string EncodingWebName { get; set; } = "utf-8";
    public int HeaderRowIndex { get; set; }
    public int? UnitsRowIndex { get; set; }
    public int? CommentsRowIndex { get; set; }
    public int DataStartRowIndex { get; set; } = 1;
    public char? DecimalSeparator { get; set; }
    public char? ThousandsSeparator { get; set; }
    public string CommentPrefix { get; set; } = "#";
    public bool ParseUnitsFromHeaders { get; set; } = true;
    public bool EnableFileWatcher { get; set; }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static ImportProfile FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<ImportProfile>(json) ?? new ImportProfile();
    }

    public void SaveToFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        File.WriteAllText(filePath, ToJson());
    }

    public static ImportProfile LoadFromFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return FromJson(File.ReadAllText(filePath));
    }
}
