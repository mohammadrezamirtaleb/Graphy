using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Pf.Core;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Git-friendly folder-based project storage (.pfproj).
/// Persists project structure as diff-friendly, merge-friendly text files (project.json, data/*.csv, graphs/*.json).
/// </summary>
public static class FolderProjectStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Saves a Project into a git-friendly .pfproj directory structure.
    /// </summary>
    public static void SaveFolderProject(Project project, string folderPath)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);

        Directory.CreateDirectory(folderPath);
        string dataDir = Path.Combine(folderPath, "data");
        string graphsDir = Path.Combine(folderPath, "graphs");

        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(graphsDir);

        var workbooks = new List<Workbook>();
        CollectWorkbooks(project.RootFolder, workbooks);

        // 1. Write data/<sheet>.csv for each worksheet
        foreach (var wb in workbooks)
        {
            foreach (var sheet in wb.Sheets)
            {
                string csvPath = Path.Combine(dataDir, sheet.Name + ".csv");
                using var writer = new StreamWriter(csvPath, false, System.Text.Encoding.UTF8);

                // Header
                for (int c = 0; c < sheet.ColumnCount; c++)
                {
                    if (c > 0) writer.Write(",");
                    writer.Write(EscapeCsv(sheet.Columns[c].Name));
                }
                writer.WriteLine();

                // Rows
                for (int r = 0; r < sheet.RowCount; r++)
                {
                    for (int c = 0; c < sheet.ColumnCount; c++)
                    {
                        if (c > 0) writer.Write(",");
                        if (sheet.Columns[c] is NativeColumn<double> nc)
                        {
                            double val = nc[r];
                            writer.Write(double.IsNaN(val) ? "" : val.ToString("G17", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            string val = sheet.Columns[c].GetFormattedValue(r);
                            writer.Write(EscapeCsv(val));
                        }
                    }
                    writer.WriteLine();
                }
            }
        }

        // 2. Write project.json metadata
        string projectJsonPath = Path.Combine(folderPath, "project.json");
        var projectDto = new
        {
            SchemaVersion = 2,
            Name = project.Name,
            CreatedAt = DateTime.UtcNow,
            Workbooks = workbooks.ConvertAll(wb => new
            {
                wb.Name,
                Sheets = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(wb.Sheets, s => new
                {
                    s.Name,
                    DataFile = "data/" + s.Name + ".csv",
                    ColumnCount = s.ColumnCount,
                    RowCount = s.RowCount
                }))
            })
        };

        string json = JsonSerializer.Serialize(projectDto, JsonOptions);
        File.WriteAllText(projectJsonPath, json);
    }

    /// <summary>
    /// Loads a Project from a git-friendly .pfproj directory.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely handles folder project parsing.")]
    public static Project LoadFolderProject(string folderPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        if (!Directory.Exists(folderPath))
        {
            throw new DirectoryNotFoundException("Folder project not found: " + folderPath);
        }

        string projectJsonPath = Path.Combine(folderPath, "project.json");
        if (!File.Exists(projectJsonPath))
        {
            throw new FileNotFoundException("project.json missing in folder project: " + folderPath);
        }

        string json = File.ReadAllText(projectJsonPath);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string name = root.TryGetProperty("Name", out var n) ? n.GetString() ?? "ImportedProject" : "ImportedProject";
        var project = new Project(name);

        string dataDir = Path.Combine(folderPath, "data");
        if (root.TryGetProperty("Workbooks", out var wbs) && wbs.ValueKind == JsonValueKind.Array)
        {
            foreach (var wbElem in wbs.EnumerateArray())
            {
                string wbName = wbElem.TryGetProperty("Name", out var wbn) ? wbn.GetString() ?? "Book1" : "Book1";
                var wb = new Workbook(wbName);
                if (wb.Sheets.Count > 0) wb.RemoveSheet(wb.Sheets[0]);

                if (wbElem.TryGetProperty("Sheets", out var sheetsElem) && sheetsElem.ValueKind == JsonValueKind.Array)
                {
                    foreach (var shElem in sheetsElem.EnumerateArray())
                    {
                        string sheetName = shElem.TryGetProperty("Name", out var sn) ? sn.GetString() ?? "Sheet1" : "Sheet1";
                        string relFile = shElem.TryGetProperty("DataFile", out var df) ? df.GetString() ?? "" : "";
                        string csvFile = Path.Combine(folderPath, relFile);

                        if (File.Exists(csvFile))
                        {
                            var sheet = CsvImporter.Import(csvFile, new ImportProfile
                            {
                                Delimiter = ',',
                                HeaderRowIndex = 0,
                                DataStartRowIndex = 1
                            });
                            sheet.Name = sheetName;
                            wb.AddSheet(sheet);
                        }
                        else
                        {
                            wb.AddSheet(new Worksheet(sheetName));
                        }
                    }
                }

                project.RootFolder.AddItem(wb);
            }
        }

        return project;
    }

    private static void CollectWorkbooks(Folder folder, List<Workbook> list)
    {
        foreach (var item in folder.Items)
        {
            if (item is Workbook wb) list.Add(wb);
        }
        foreach (var sub in folder.Subfolders)
        {
            CollectWorkbooks(sub, list);
        }
    }

    private static string EscapeCsv(string text)
    {
        if (text.Contains(',', StringComparison.Ordinal) || text.Contains('"', StringComparison.Ordinal) || text.Contains('\n', StringComparison.Ordinal))
        {
            return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }
        return text;
    }
}
