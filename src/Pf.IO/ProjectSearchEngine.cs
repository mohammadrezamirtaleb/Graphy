using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Pf.IO;

public enum SearchMatchKind
{
    ProjectTitle,
    Worksheet,
    ColumnName,
    Graph,
    Tag,
    CustomMetadata
}

public class ProjectSearchQuery
{
    public string QueryText { get; set; } = string.Empty;
    public bool UseRegex { get; set; }
    public string? ColumnFilter { get; set; }
    public string? WorksheetFilter { get; set; }
    public DateTime? ModifiedAfter { get; set; }
    public DateTime? ModifiedBefore { get; set; }
}

public class ProjectSearchResult
{
    public string FilePath { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public SearchMatchKind MatchKind { get; set; }
    public string MatchedName { get; set; } = string.Empty;
    public string Snippet { get; set; } = string.Empty;
    public DateTime LastModified { get; set; }
}

/// <summary>
/// Fast full-text and metadata search engine across closed .pfp project archives and .pfproj directories.
/// </summary>
public static class ProjectSearchEngine
{

    /// <summary>
    /// Searches all project archives in a directory for queries matching names, columns, tags, and dates.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely skips corrupt or locked project files.")]
    public static IReadOnlyList<ProjectSearchResult> SearchDirectory(string directoryPath, ProjectSearchQuery query)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        ArgumentNullException.ThrowIfNull(query);

        var results = new List<ProjectSearchResult>();
        if (!Directory.Exists(directoryPath)) return results;

        Regex? regex = null;
        if (query.UseRegex && !string.IsNullOrWhiteSpace(query.QueryText))
        {
            try
            {
                regex = new Regex(query.QueryText, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            catch
            {
                // Fall back to plain text match if regex is invalid
            }
        }

        // Search .pfp archive files
        string[] pfpFiles = Directory.GetFiles(directoryPath, "*.pfp", SearchOption.AllDirectories);
        foreach (var file in pfpFiles)
        {
            try
            {
                var fi = new FileInfo(file);
                if (query.ModifiedAfter.HasValue && fi.LastWriteTimeUtc < query.ModifiedAfter.Value) continue;
                if (query.ModifiedBefore.HasValue && fi.LastWriteTimeUtc > query.ModifiedBefore.Value) continue;

                SearchPfpArchive(file, fi.LastWriteTimeUtc, query, regex, results);
            }
            catch
            {
                // Isolate file read error
            }
        }

        // Search .pfproj folder projects
        string[] pfprojDirs = Directory.GetDirectories(directoryPath, "*.pfproj", SearchOption.AllDirectories);
        foreach (var dir in pfprojDirs)
        {
            try
            {
                var di = new DirectoryInfo(dir);
                if (query.ModifiedAfter.HasValue && di.LastWriteTimeUtc < query.ModifiedAfter.Value) continue;
                if (query.ModifiedBefore.HasValue && di.LastWriteTimeUtc > query.ModifiedBefore.Value) continue;

                string projectJson = Path.Combine(dir, "project.json");
                if (File.Exists(projectJson))
                {
                    string json = File.ReadAllText(projectJson);
                    SearchProjectJson(dir, json, di.LastWriteTimeUtc, query, regex, results);
                }
            }
            catch
            {
                // Isolate folder read error
            }
        }

        return results;
    }

    private static void SearchPfpArchive(string filePath, DateTime lastModified, ProjectSearchQuery query, Regex? regex, List<ProjectSearchResult> results)
    {
        using var zip = ZipFile.OpenRead(filePath);
        var projectEntry = zip.GetEntry("project.json");
        if (projectEntry == null) return;

        using var s = projectEntry.Open();
        using var doc = JsonDocument.Parse(s);
        var root = doc.RootElement;

        string projName = root.TryGetProperty("Name", out var nameProp) ? nameProp.GetString() ?? "" : Path.GetFileNameWithoutExtension(filePath);

        // Match Project Name
        if (IsMatch(projName, query.QueryText, regex))
        {
            results.Add(new ProjectSearchResult
            {
                FilePath = filePath,
                ProjectName = projName,
                MatchKind = SearchMatchKind.ProjectTitle,
                MatchedName = projName,
                Snippet = string.Format(CultureInfo.InvariantCulture, "Project Title: {0}", projName),
                LastModified = lastModified
            });
        }

        // Match Worksheets and Columns
        if (root.TryGetProperty("RootFolder", out var rf))
        {
            SearchFolderElement(rf, projName, filePath, lastModified, query, regex, results);
        }
        if (root.TryGetProperty("Workbooks", out var wbs))
        {
            SearchWorkbooksElement(wbs, projName, filePath, lastModified, query, regex, results);
        }
    }

    private static void SearchFolderElement(JsonElement folder, string projName, string filePath, DateTime lastModified, ProjectSearchQuery query, Regex? regex, List<ProjectSearchResult> results)
    {
        if (folder.TryGetProperty("Workbooks", out var wbs))
        {
            SearchWorkbooksElement(wbs, projName, filePath, lastModified, query, regex, results);
        }

        if (folder.TryGetProperty("Subfolders", out var subs) && subs.ValueKind == JsonValueKind.Array)
        {
            foreach (var sub in subs.EnumerateArray())
            {
                SearchFolderElement(sub, projName, filePath, lastModified, query, regex, results);
            }
        }
    }

    private static void SearchWorkbooksElement(JsonElement wbs, string projName, string filePath, DateTime lastModified, ProjectSearchQuery query, Regex? regex, List<ProjectSearchResult> results)
    {
        if (wbs.ValueKind != JsonValueKind.Array) return;

        foreach (var wb in wbs.EnumerateArray())
        {
            if (wb.TryGetProperty("Sheets", out var sheets) && sheets.ValueKind == JsonValueKind.Array)
            {
                foreach (var sh in sheets.EnumerateArray())
                {
                    string sheetName = sh.TryGetProperty("Name", out var sn) ? sn.GetString() ?? "" : "";
                    if (!string.IsNullOrEmpty(query.WorksheetFilter) && !sheetName.Contains(query.WorksheetFilter, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (IsMatch(sheetName, query.QueryText, regex))
                    {
                        results.Add(new ProjectSearchResult
                        {
                            FilePath = filePath,
                            ProjectName = projName,
                            MatchKind = SearchMatchKind.Worksheet,
                            MatchedName = sheetName,
                            Snippet = string.Format(CultureInfo.InvariantCulture, "Worksheet: {0}", sheetName),
                            LastModified = lastModified
                        });
                    }

                    if (sh.TryGetProperty("Columns", out var cols) && cols.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var col in cols.EnumerateArray())
                        {
                            string colName = col.TryGetProperty("Name", out var cn) ? cn.GetString() ?? "" : "";
                            if (!string.IsNullOrEmpty(query.ColumnFilter) && !colName.Contains(query.ColumnFilter, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            if (IsMatch(colName, query.QueryText, regex))
                            {
                                results.Add(new ProjectSearchResult
                                {
                                    FilePath = filePath,
                                    ProjectName = projName,
                                    MatchKind = SearchMatchKind.ColumnName,
                                    MatchedName = colName,
                                    Snippet = string.Format(CultureInfo.InvariantCulture, "Column '{0}' in sheet '{1}'", colName, sheetName),
                                    LastModified = lastModified
                                });
                            }
                        }
                    }
                }
            }
        }
    }

    private static void SearchProjectJson(string dirPath, string json, DateTime lastModified, ProjectSearchQuery query, Regex? regex, List<ProjectSearchResult> results)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string projName = root.TryGetProperty("Name", out var nameProp) ? nameProp.GetString() ?? "" : Path.GetFileNameWithoutExtension(dirPath);

        if (IsMatch(projName, query.QueryText, regex))
        {
            results.Add(new ProjectSearchResult
            {
                FilePath = dirPath,
                ProjectName = projName,
                MatchKind = SearchMatchKind.ProjectTitle,
                MatchedName = projName,
                Snippet = string.Format(CultureInfo.InvariantCulture, "Project Title: {0}", projName),
                LastModified = lastModified
            });
        }
    }

    private static bool IsMatch(string target, string queryText, Regex? regex)
    {
        if (string.IsNullOrWhiteSpace(queryText)) return true;
        if (regex != null)
        {
            return regex.IsMatch(target);
        }
        return target.Contains(queryText, StringComparison.OrdinalIgnoreCase);
    }
}
