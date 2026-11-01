using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Metadata descriptor for exported Origin workbook columns.
/// </summary>
public class OriginColumnMetadata
{
    public string Name { get; set; } = string.Empty;
    public string LongName { get; set; } = string.Empty;
    public string Units { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public string Type { get; set; } = "Y"; // X, Y, Z, Error
}

/// <summary>
/// Manifest descriptor for exported Origin projects.
/// </summary>
public class OriginProjectManifest
{
    public string ProjectName { get; set; } = "OriginExport";
    public string OriginVersion { get; set; } = "2026b";
    public DateTime ExportDate { get; set; } = DateTime.UtcNow;
    public Dictionary<string, List<OriginColumnMetadata>> WorkbookMetadata { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Importer for open folders exported by the Plotforge Origin migration script (export_to_plotforge.ogs).
/// Defensive and fuzz-tested against corrupt or incomplete directory structures.
/// </summary>
public static class OriginFolderImporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PreferredObjectCreationHandling = System.Text.Json.Serialization.JsonObjectCreationHandling.Populate
    };

    /// <summary>
    /// Imports an Origin export folder into a collection of worksheets with restored metadata.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely handles corrupt or partial Origin export folders.")]
    public static IReadOnlyList<Worksheet> ImportFolder(string folderPath, out string projectName)
    {
        projectName = "OriginProject";
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return [];
        }

        var results = new List<Worksheet>();
        OriginProjectManifest? manifest = null;

        // 1. Try reading project_manifest.json if present
        string manifestPath = Path.Combine(folderPath, "project_manifest.json");
        if (File.Exists(manifestPath))
        {
            try
            {
                string json = File.ReadAllText(manifestPath);
                manifest = JsonSerializer.Deserialize<OriginProjectManifest>(json, JsonOptions);
                if (!string.IsNullOrWhiteSpace(manifest?.ProjectName))
                {
                    projectName = manifest.ProjectName;
                }
            }
            catch
            {
                // Manifest parse failed; proceed with raw CSV scan
            }
        }

        // 2. Discover all CSV files representing workbooks
        string[] csvFiles = Directory.GetFiles(folderPath, "*.csv", SearchOption.TopDirectoryOnly);

        foreach (var csvFile in csvFiles)
        {
            try
            {
                string sheetName = Path.GetFileNameWithoutExtension(csvFile);
                var sheet = CsvImporter.Import(csvFile, new ImportProfile
                {
                    Delimiter = ',',
                    HeaderRowIndex = 0,
                    DataStartRowIndex = 1
                });
                sheet.Name = sheetName;

                // Apply column metadata if available from manifest
                if (manifest != null && manifest.WorkbookMetadata.TryGetValue(sheetName, out var colMetaList))
                {
                    for (int i = 0; i < Math.Min(sheet.ColumnCount, colMetaList.Count); i++)
                    {
                        var meta = colMetaList[i];
                        if (!string.IsNullOrWhiteSpace(meta.Units) || !string.IsNullOrWhiteSpace(meta.LongName))
                        {
                            // If long name exists, update column name to include units
                            string display = !string.IsNullOrWhiteSpace(meta.Units)
                                ? string.Format(CultureInfo.InvariantCulture, "{0} ({1})", meta.LongName, meta.Units)
                                : meta.LongName;
                            sheet.Columns[i].Name = display;
                        }
                    }
                }

                results.Add(sheet);
            }
            catch
            {
                // Isolate file corruption
            }
        }

        return results;
    }
}
