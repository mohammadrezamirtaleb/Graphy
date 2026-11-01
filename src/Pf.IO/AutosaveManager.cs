using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Pf.Core;

namespace Pf.IO;

public sealed record RecoveryCandidate(
    string SnapshotFilePath,
    DateTime SnapshotTimeUtc,
    string ProjectName);

public class AutosaveManager
{
    private readonly string _autosaveDirectory;

    public string AutosaveDirectory => _autosaveDirectory;

    public AutosaveManager(string? autosaveDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(autosaveDirectory))
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _autosaveDirectory = Path.Combine(appData, "Plotforge", "autosave");
        }
        else
        {
            _autosaveDirectory = autosaveDirectory;
        }

        Directory.CreateDirectory(_autosaveDirectory);
    }

    public string GetSnapshotPath(Guid projectId)
    {
        return Path.Combine(_autosaveDirectory, $"~{projectId:N}.pfp.autosave");
    }

    public string SaveSnapshot(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);

        string snapshotPath = GetSnapshotPath(project.Id);
        string tempPath = $"{snapshotPath}.tmp";

        ProjectStorage.Save(project, tempPath);
        File.Move(tempPath, snapshotPath, overwrite: true);

        return snapshotPath;
    }

    public void ClearSnapshot(Guid projectId)
    {
        string path = GetSnapshotPath(projectId);
        if (File.Exists(path))
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // Non-fatal if locked temporarily
            }
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Scanning autosave files must not fail if an individual file is corrupt or unreadable.")]
    public IReadOnlyList<RecoveryCandidate> FindPendingRecoveries()
    {
        if (!Directory.Exists(_autosaveDirectory)) return [];

        var list = new List<RecoveryCandidate>();
        var files = Directory.GetFiles(_autosaveDirectory, "~*.pfp.autosave");

        foreach (var file in files)
        {
            try
            {
                var info = new FileInfo(file);
                string name = Path.GetFileNameWithoutExtension(file);
                list.Add(new RecoveryCandidate(file, info.LastWriteTimeUtc, name));
            }
            catch (Exception)
            {
                // Ignore corrupt or unreadable files
            }
        }

        return list;
    }

    public static Project RecoverProject(string snapshotPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshotPath);
        return ProjectStorage.Load(snapshotPath);
    }
}
