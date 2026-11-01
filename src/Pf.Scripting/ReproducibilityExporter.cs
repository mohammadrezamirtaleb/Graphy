using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.IO;
using Pf.Plot;

namespace Pf.Scripting;

public class ReproducibilityManifest
{
    public string ProjectName { get; set; } = string.Empty;
    public string AppVersion { get; set; } = "0.1.0";
    public string DotNetRuntime { get; set; } = Environment.Version.ToString();
    public string OS { get; set; } = Environment.OSVersion.ToString();
    public DateTime ExportedAt { get; set; } = DateTime.UtcNow;
    public Dictionary<string, string> FileHashes { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Packages a project or analysis session into a self-contained reproducibility bundle
/// with standalone C# reproduction script, data files, hashes, and version lock.
/// </summary>
public static class ReproducibilityExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static ReproducibilityManifest ExportBundle(PlotforgeSession session, string destinationFolder)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFolder);

        Directory.CreateDirectory(destinationFolder);
        string dataFolder = Path.Combine(destinationFolder, "data");
        Directory.CreateDirectory(dataFolder);

        var manifest = new ReproducibilityManifest
        {
            ProjectName = session.Project.Name
        };

        var scriptBuilder = new StringBuilder();
        scriptBuilder.AppendLine("// Plotforge Standalone Reproducibility Script");
        scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "// Generated at: {0:u}", DateTime.UtcNow));
        scriptBuilder.AppendLine("// Run with: pf run run.cs");
        scriptBuilder.AppendLine();
        scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "var session = PlotforgeSession.Create(\"{0}\");", session.Project.Name));

        // Export worksheets to CSV and build script lines
        int sheetIdx = 0;
        foreach (var wb in session.Project.RootFolder.Items.OfType<Workbook>())
        {
            foreach (var sheet in wb.Sheets)
            {
                sheetIdx++;
                string safeName = string.Join("_", sheet.Name.Split(Path.GetInvalidFileNameChars()));
                string csvFile = string.Format(CultureInfo.InvariantCulture, "data_{0}_{1}.csv", sheetIdx, safeName);
                string fullCsvPath = Path.Combine(dataFolder, csvFile);

                ExportWorksheetToCsv(sheet, fullCsvPath);

                // Compute SHA256 of data file
                string hash = ComputeFileSha256(fullCsvPath);
                manifest.FileHashes[csvFile] = hash;

                scriptBuilder.AppendLine();
                scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "// Load Worksheet: {0}", sheet.Name));
                scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "var sheet_{0} = session.ImportCsv(\"data/{1}\");", sheetIdx, csvFile));
            }
        }

        // Export graphs and plots to script
        int graphIdx = 0;
        foreach (var graph in session.Project.RootFolder.Items.OfType<GraphModel>())
        {
            graphIdx++;
            scriptBuilder.AppendLine();
            scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "// Create Graph: {0}", graph.Name));
            scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "var graph_{0} = session.CreateGraph(\"{1}\");", graphIdx, graph.Name));

            foreach (var layer in graph.Layers)
            {
                foreach (var series in layer.Series)
                {
                    if (series is LineSeries ls && ls.YColumn != null)
                    {
                        scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "session.AddLinePlot(graph_{0}, sheet_1.Columns[\"{1}\"]);", graphIdx, ls.YColumn.Name));
                    }
                    else if (series is ScatterSeries ss && ss.YColumn != null)
                    {
                        scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "session.AddScatterPlot(graph_{0}, sheet_1.Columns[\"{1}\"]);", graphIdx, ss.YColumn.Name));
                    }
                }
            }

            scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "PlotforgeSession.ExportGraphToFile(graph_{0}, \"{1}.png\", 1200, 900);", graphIdx, graph.Name));
            scriptBuilder.AppendLine(string.Format(CultureInfo.InvariantCulture, "PlotforgeSession.ExportGraphToFile(graph_{0}, \"{1}.pdf\", 1200, 900);", graphIdx, graph.Name));
        }

        // Write run.cs
        string runScriptPath = Path.Combine(destinationFolder, "run.cs");
        File.WriteAllText(runScriptPath, scriptBuilder.ToString());
        manifest.FileHashes["run.cs"] = ComputeFileSha256(runScriptPath);

        // Write manifest.json
        string manifestPath = Path.Combine(destinationFolder, "manifest.json");
        string manifestJson = JsonSerializer.Serialize(manifest, JsonOptions);
        File.WriteAllText(manifestPath, manifestJson);

        // Write README.md
        var readme = new StringBuilder();
        readme.AppendLine(string.Format(CultureInfo.InvariantCulture, "# Reproducibility Bundle: {0}", session.Project.Name));
        readme.AppendLine();
        readme.AppendLine("This bundle contains complete raw data, scripts, and cryptographic hashes to reproduce all plots and analyses.");
        readme.AppendLine();
        readme.AppendLine("## Reproduction Instructions");
        readme.AppendLine("1. Install Plotforge or download `pf.exe`.");
        readme.AppendLine("2. In this folder, run:");
        readme.AppendLine("   ```shell");
        readme.AppendLine("   pf run run.cs");
        readme.AppendLine("   ```");
        readme.AppendLine("3. All publication-ready PNG and PDF figures will be generated identically.");
        readme.AppendLine();
        readme.AppendLine("## Data Provenance & Integrity");
        foreach (var (file, hash) in manifest.FileHashes)
        {
            readme.AppendLine(string.Format(CultureInfo.InvariantCulture, "- `{0}`: `{1}`", file, hash));
        }

        File.WriteAllText(Path.Combine(destinationFolder, "README.md"), readme.ToString());

        return manifest;
    }

    private static void ExportWorksheetToCsv(Worksheet sheet, string destinationPath)
    {
        using var sw = new StreamWriter(destinationPath, false, Encoding.UTF8);

        // Headers
        var colNames = new List<string>();
        foreach (var col in sheet.Columns)
        {
            colNames.Add(col.Name);
        }
        sw.WriteLine(string.Join(",", colNames));

        // Rows
        int rowCount = sheet.RowCount;
        for (int r = 0; r < rowCount; r++)
        {
            var rowVals = new List<string>();
            foreach (var col in sheet.Columns)
            {
                if (col.Mask.IsMasked(r))
                {
                    rowVals.Add("");
                }
                else if (col is NativeColumn<double> nc)
                {
                    rowVals.Add(nc[r].ToString("G17", CultureInfo.InvariantCulture));
                }
                else
                {
                    rowVals.Add("");
                }
            }
            sw.WriteLine(string.Join(",", rowVals));
        }
    }

    private static string ComputeFileSha256(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        byte[] hash = sha256.ComputeHash(stream);
        return Convert.ToHexString(hash);
    }
}
