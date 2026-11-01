using System;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;

namespace Pf.App.Models;

public class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string Theme { get; set; } = "Dark";
    public bool ShowFirstRunTour { get; set; } = true;
    public Collection<string> RecentFiles { get; } = [];
    public string? WindowLayoutXml { get; set; }

    public static string GetSettingsFilePath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string folder = Path.Combine(appData, "Plotforge");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "settings.json");
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Settings loading falls back to defaults on corrupt or incompatible file.")]
    public static AppSettings Load()
    {
        string path = GetSettingsFilePath();
        if (File.Exists(path))
        {
            try
            {
                string json = File.ReadAllText(path);
                var settings = JsonSerializer.Deserialize<AppSettings>(json);
                if (settings != null) return settings;
            }
            catch (Exception)
            {
                // Fallback to fresh defaults
            }
        }
        return new AppSettings();
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Settings saving is non-fatal.")]
    public void Save()
    {
        try
        {
            string path = GetSettingsFilePath();
            string json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(path, json);
        }
        catch (Exception)
        {
            // Ignore non-fatal settings write failures
        }
    }

    public void AddRecentFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        for (int i = RecentFiles.Count - 1; i >= 0; i--)
        {
            if (string.Equals(RecentFiles[i], filePath, StringComparison.OrdinalIgnoreCase))
            {
                RecentFiles.RemoveAt(i);
            }
        }
        RecentFiles.Insert(0, filePath);
        while (RecentFiles.Count > 10)
        {
            RecentFiles.RemoveAt(RecentFiles.Count - 1);
        }
        Save();
    }
}
