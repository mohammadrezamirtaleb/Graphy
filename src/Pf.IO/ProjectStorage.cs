using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Pf.Core;
using Pf.Data;
using Pf.Plot;

namespace Pf.IO;

public class ProjectManifest
{
    public string Format { get; set; } = "GraphyProject";
    public int SchemaVersion { get; set; } = ProjectStorage.CurrentSchemaVersion;
    public string AppVersion { get; set; } = "0.1.0";
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
}

public interface IMigration
{
    int FromVersion { get; }
    int ToVersion { get; }
    string Migrate(string projectJson);
}

public class MigrationRegistry
{
    private readonly Dictionary<int, IMigration> _migrations = [];

    public void Register(IMigration migration)
    {
        ArgumentNullException.ThrowIfNull(migration);
        if (migration.FromVersion < 0 || migration.ToVersion <= migration.FromVersion)
            throw new ArgumentException("Migrations must advance to a greater nonnegative schema version.", nameof(migration));
        _migrations[migration.FromVersion] = migration;
    }

    public string MigrateToLatest(string projectJson, int fromVersion, int targetVersion)
    {
        ArgumentNullException.ThrowIfNull(projectJson);
        ArgumentOutOfRangeException.ThrowIfNegative(fromVersion);
        ArgumentOutOfRangeException.ThrowIfLessThan(targetVersion, fromVersion);
        string currentJson = projectJson;
        int currentVer = fromVersion;

        while (currentVer < targetVersion)
        {
            if (!_migrations.TryGetValue(currentVer, out var migration))
            {
                throw new InvalidOperationException($"No migration registered to upgrade from schema version {currentVer}.");
            }
            if (migration.ToVersion <= currentVer || migration.ToVersion > targetVersion)
                throw new InvalidOperationException("Migration must advance without exceeding the requested schema version.");
            currentJson = migration.Migrate(currentJson);
            currentVer = migration.ToVersion;
        }

        return currentJson;
    }
}

public static partial class ProjectStorage
{
    public const int CurrentSchemaVersion = 7;
    public const long MaxDecompressedBytes = 2L * 1024 * 1024 * 1024; // 2 GB
    public const int MaxCompressionRatio = 100;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static void Save(Project project, string filePath, bool folderMode = false)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        // Validate the entire hierarchy before touching either archive or folder output.
        var dto = BuildProjectDto(project);
        if (folderMode)
        {
            SaveFolderMode(project, filePath, dto);
            return;
        }

        string tempFile = filePath + ".tmp." + Guid.NewGuid().ToString("N");
        try
        {
            using (var fileStream = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create, leaveOpen: false))
            {
                // 1. Manifest
                var manifest = new ProjectManifest
                {
                    Title = project.Name,
                    SchemaVersion = CurrentSchemaVersion,
                    CreatedUtc = project.CreatedUtc,
                    ModifiedUtc = project.ModifiedUtc
                };
                var manifestEntry = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
                using (var ms = manifestEntry.Open())
                {
                    JsonSerializer.Serialize(ms, manifest, JsonOptions);
                }

                // 2. Project hierarchy & column data
                var projEntry = archive.CreateEntry("project.json", CompressionLevel.Optimal);
                using (var ps = projEntry.Open())
                {
                    JsonSerializer.Serialize(ps, dto, JsonOptions);
                }

                // 3. Write data buffers
                WriteDataBuffers(project, archive);
            }

            // Atomic rename to target file
            File.Move(tempFile, filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                try { File.Delete(tempFile); } catch (IOException) { }
            }
        }
    }

    public static Project Load(string filePath, MigrationRegistry? migrations = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (Directory.Exists(filePath))
        {
            return LoadFolderMode(filePath, migrations);
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Graphy project file not found: '{filePath}'");
        }

        try
        {
            using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var archive = new ZipArchive(fileStream, ZipArchiveMode.Read, leaveOpen: false);

            long totalDecompressed = 0;
            ProjectManifest? manifest = null;
            string? projectJson = null;
            var dataBuffers = new Dictionary<string, byte[]>(StringComparer.Ordinal);

            foreach (var entry in archive.Entries)
            {
                // Security check 1: ZipSlip prevention
                ValidateZipSlip(entry.FullName);

                // Security check 2: ZipBomb ratio check
                if (entry.CompressedLength > 0 && entry.Length / entry.CompressedLength > MaxCompressionRatio)
                {
                    throw new InvalidDataException($"Suspicious archive entry '{entry.FullName}' exceeds max decompression ratio of {MaxCompressionRatio}:1.");
                }

                totalDecompressed += entry.Length;
                if (totalDecompressed > MaxDecompressedBytes)
                {
                    throw new InvalidDataException($"Archive exceeds maximum allowed uncompressed size of {MaxDecompressedBytes / (1024 * 1024)} MB.");
                }

                using var stream = entry.Open();
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                byte[] bytes = ms.ToArray();

                if (string.Equals(entry.FullName, "manifest.json", StringComparison.OrdinalIgnoreCase))
                {
                    manifest = JsonSerializer.Deserialize<ProjectManifest>(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
                }
                else if (string.Equals(entry.FullName, "project.json", StringComparison.OrdinalIgnoreCase))
                {
                    projectJson = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
                }
                else if (entry.FullName.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
                {
                    string colKey = Path.GetFileNameWithoutExtension(entry.FullName);
                    dataBuffers[colKey] = bytes;
                }
            }

            if (manifest == null || string.IsNullOrWhiteSpace(projectJson))
            {
                throw new InvalidDataException("Project archive is missing required 'manifest.json' or 'project.json'.");
            }

            if (manifest.SchemaVersion > CurrentSchemaVersion) throw new InvalidDataException("Unsupported future project schema.");
            if (manifest.SchemaVersion < CurrentSchemaVersion)
            {
                migrations ??= DefaultMigrations();
                projectJson = migrations.MigrateToLatest(projectJson, manifest.SchemaVersion, CurrentSchemaVersion);
            }

            var dto = JsonSerializer.Deserialize<ProjectDto>(projectJson);
            if (dto == null)
            {
                throw new InvalidDataException("Failed to parse project.json content.");
            }

            return RestoreProject(dto, dataBuffers);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"Corrupt or unreadable Graphy project archive: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not IOException and not UnauthorizedAccessException)
        {
            throw new InvalidDataException($"Corrupt or unreadable Graphy project archive: {ex.Message}", ex);
        }
    }

    private static void SaveFolderMode(Project project, string folderPath, ProjectDto dto)
    {
        Directory.CreateDirectory(folderPath);
        string manifestPath = Path.Combine(folderPath, "manifest.json");
        string projectPath = Path.Combine(folderPath, "project.json");
        string dataDir = Path.Combine(folderPath, "data");
        Directory.CreateDirectory(dataDir);

        var manifest = new ProjectManifest
        {
            Title = project.Name,
            SchemaVersion = CurrentSchemaVersion,
            CreatedUtc = project.CreatedUtc,
            ModifiedUtc = project.ModifiedUtc
        };

        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, JsonOptions));
        File.WriteAllText(projectPath, JsonSerializer.Serialize(dto, JsonOptions));

        // Write data buffers
        WriteFolderDataBuffers(project, dataDir);
    }

    private static Project LoadFolderMode(string folderPath, MigrationRegistry? migrations)
    {
        string manifestPath = Path.Combine(folderPath, "manifest.json");
        string projectPath = Path.Combine(folderPath, "project.json");
        string dataDir = Path.Combine(folderPath, "data");

        if (!File.Exists(manifestPath) || !File.Exists(projectPath))
        {
            throw new InvalidDataException($"Folder mode project missing manifest.json or project.json at '{folderPath}'.");
        }

        var manifest = JsonSerializer.Deserialize<ProjectManifest>(File.ReadAllText(manifestPath));
        string projectJson = File.ReadAllText(projectPath);

        if (manifest != null && manifest.SchemaVersion > CurrentSchemaVersion) throw new InvalidDataException("Unsupported future project schema.");
        if (manifest != null && manifest.SchemaVersion < CurrentSchemaVersion)
        {
            migrations ??= DefaultMigrations();
            projectJson = migrations.MigrateToLatest(projectJson, manifest.SchemaVersion, CurrentSchemaVersion);
        }

        var dto = JsonSerializer.Deserialize<ProjectDto>(projectJson)
            ?? throw new InvalidDataException("Failed to deserialize project.json in folder mode.");

        var dataBuffers = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        if (Directory.Exists(dataDir))
        {
            foreach (var file in Directory.GetFiles(dataDir, "*.bin"))
            {
                dataBuffers[Path.GetFileNameWithoutExtension(file)] = File.ReadAllBytes(file);
            }
        }

        return RestoreProject(dto, dataBuffers);
    }

    private static void ValidateZipSlip(string entryPath)
    {
        if (string.IsNullOrWhiteSpace(entryPath)) return;
        if (entryPath.Contains("..", StringComparison.Ordinal) ||
            entryPath.StartsWith('/') ||
            entryPath.StartsWith('\\') ||
            Path.IsPathRooted(entryPath))
        {
            throw new InvalidDataException($"ZipSlip path traversal attempt detected in entry: '{entryPath}'.");
        }
    }

    private static ProjectDto BuildProjectDto(Project project)
    {
        return new ProjectDto
        {
            Name = project.Name,
            Variables = new Dictionary<string, string>(project.Variables, StringComparer.Ordinal),
            Settings = new Dictionary<string, string>(project.Settings, StringComparer.Ordinal),
            Id = project.Id,
            RootFolder = BuildFolderDto(project.RootFolder, CreateGraphOptions(project.RootFolder))
        };
    }

    private static FolderDto BuildFolderDto(Folder folder, JsonSerializerOptions graphOptions)
    {
        var dto = new FolderDto
        {
            Name = folder.Name,
            Id = folder.Id
        };

        foreach (var sub in folder.Subfolders)
        {
            dto.Subfolders.Add(BuildFolderDto(sub, graphOptions));
        }

        foreach (var item in folder.Items)
        {
            if (item is Workbook wb)
            {
                var wbDto = new WorkbookDto { Name = wb.Name, Id = wb.Id };
                foreach (var sheet in wb.Sheets)
                {
                    var sheetDto = new WorksheetDto { Name = sheet.Name, Id = sheet.Id };
                    foreach (var col in sheet.Columns)
                    {
                        var colDto = new ColumnDto
                        {
                            Name = col.Name,
                            Id = col.Id,
                            Units = col.Units,
                            LongName = col.LongName,
                            Designation = col.Designation.ToString(),
                            DataType = col.DataType.ToString(),
                            RowCount = col.RowCount,
                            ModifiedUtc = col.ModifiedUtc,
                            StorageKind = StorageKind(col),
                            Formula = (col as FormulaColumn<double>)?.Formula,
                            RecalcMode = (col as FormulaColumn<double>)?.RecalcMode.ToString(),
                            SourceId = (col as MirrorColumn<double>)?.SourceColumn.Id,
                            UserParameters = new Dictionary<string, string>(col.UserParameters, StringComparer.Ordinal)
                        };
                        for (int r = 0; r < col.RowCount; r++)
                        {
                            if (col.Mask.IsMasked(r))
                            {
                                colDto.MaskedRows.Add(r);
                            }
                        }
                        sheetDto.Columns.Add(colDto);
                    }
                    wbDto.Sheets.Add(sheetDto);
                }
                dto.Workbooks.Add(wbDto);
            }
            else if (item is GraphModel graph)
            {
                dto.Graphs.Add(CaptureGraph(graph, graphOptions));
            }
            else
            {
                throw new NotSupportedException($"Project saving cannot yet preserve '{item.Name}' ({item.GetType().Name}). Export this item separately; the project was not saved.");
            }
        }

        return dto;
    }

    private static void CollectColumns(Folder folder, List<ColumnBase> columns)
    {
        foreach (var item in folder.Items)
        {
            if (item is Workbook wb)
            {
                foreach (var sheet in wb.Sheets)
                {
                    columns.AddRange(sheet.Columns);
                }
            }
        }
        foreach (var sub in folder.Subfolders)
        {
            CollectColumns(sub, columns);
        }
    }

    private static byte[] GetColumnBytes(ColumnBase col)
    {
        return EncodeColumn(col);
    }

    private static void WriteDataBuffers(Project project, ZipArchive archive)
    {
        var cols = new List<ColumnBase>();
        CollectColumns(project.RootFolder, cols);
        foreach (var col in cols)
        {
            byte[] bytes = GetColumnBytes(col);
            if (bytes.Length > 0)
            {
                var entry = archive.CreateEntry($"data/{col.Id:N}.bin", CompressionLevel.Fastest);
                using var s = entry.Open();
                s.Write(bytes);
            }
        }
    }

    private static void WriteFolderDataBuffers(Project project, string dataDir)
    {
        var cols = new List<ColumnBase>();
        CollectColumns(project.RootFolder, cols);
        foreach (var col in cols)
        {
            byte[] bytes = GetColumnBytes(col);
            if (bytes.Length > 0)
            {
                string filePath = Path.Combine(dataDir, $"{col.Id:N}.bin");
                File.WriteAllBytes(filePath, bytes);
            }
        }
    }

    private static void RestoreFolder(Folder targetFolder, FolderDto folderDto, Dictionary<string, byte[]> dataBuffers, List<(Worksheet Sheet, ColumnBase Placeholder, Guid Source)> mirrors)
    {
        foreach (var subDto in folderDto.Subfolders)
        {
            var subFolder = targetFolder.AddFolder(subDto.Name);
            RestoreFolder(subFolder, subDto, dataBuffers, mirrors);
        }

        foreach (var wbDto in folderDto.Workbooks)
        {
            var wb = new Workbook(wbDto.Name) { Id = wbDto.Id == Guid.Empty ? Guid.NewGuid() : wbDto.Id };
            foreach (var initial in wb.Sheets.ToArray()) wb.RemoveSheet(initial);
            foreach (var sheetDto in wbDto.Sheets)
            {
                var sheet = new Worksheet(sheetDto.Name) { Id = sheetDto.Id == Guid.Empty ? Guid.NewGuid() : sheetDto.Id };
                wb.AddSheet(sheet);

                foreach (var colDto in sheetDto.Columns)
                {
                    dataBuffers.TryGetValue(colDto.Id.ToString("N"), out var bytes);
                    var col = DecodeColumn(colDto, bytes ?? []);
                    if (colDto.StorageKind == "MirrorDouble") mirrors.Add((sheet, col, colDto.SourceId ?? throw new InvalidDataException("Mirror source is missing.")));
                    sheet.AddColumn(col);
                    if (colDto.ModifiedUtc.HasValue) col.ModifiedUtc = colDto.ModifiedUtc.Value;
                }
            }
            targetFolder.AddItem(wb);
        }
    }

    private static Project RestoreProject(ProjectDto dto, Dictionary<string, byte[]> dataBuffers)
    {
        var project = new Project(dto.Name)
        {
            Id = dto.Id == Guid.Empty ? Guid.NewGuid() : dto.Id
        };
        foreach (var pair in dto.Variables) project.Variables[pair.Key] = pair.Value;
        foreach (var pair in dto.Settings) project.Settings[pair.Key] = pair.Value;
        var mirrors = new List<(Worksheet Sheet, ColumnBase Placeholder, Guid Source)>();
        if (dto.RootFolder != null && (dto.RootFolder.Subfolders.Count > 0 || dto.RootFolder.Workbooks.Count > 0 || dto.RootFolder.Graphs.Count > 0))
        {
            RestoreFolder(project.RootFolder, dto.RootFolder, dataBuffers, mirrors);
        }
        else if (dto.Workbooks.Count > 0)
        {
            var dummyDto = new FolderDto { Workbooks = dto.Workbooks };
            RestoreFolder(project.RootFolder, dummyDto, dataBuffers, mirrors);
        }
        RestoreMirrors(project, mirrors);
        if (dto.RootFolder != null)
            RestoreGraphs(project.RootFolder, dto.RootFolder, CreateGraphOptions(project.RootFolder));
        return project;
    }

    private sealed class ProjectDto
    {
        public Dictionary<string, string> Variables { get; set; } = [];
        public Dictionary<string, string> Settings { get; set; } = [];
        public string Name { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public FolderDto RootFolder { get; set; } = new();
        public List<WorkbookDto> Workbooks { get; set; } = [];
    }

    private sealed class FolderDto
    {
        public string Name { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public List<FolderDto> Subfolders { get; set; } = [];
        public List<GraphDto> Graphs { get; set; } = [];
        public List<WorkbookDto> Workbooks { get; set; } = [];
    }

    private sealed class WorkbookDto
    {
        public string Name { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public List<WorksheetDto> Sheets { get; set; } = [];
    }

    private sealed class WorksheetDto
    {
        public string Name { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public List<ColumnDto> Columns { get; set; } = [];
    }

    private sealed class ColumnDto
    {
        public string StorageKind { get; set; } = string.Empty;
        public DateTime? ModifiedUtc { get; set; }
        public string? Formula { get; set; }
        public string? RecalcMode { get; set; }
        public Guid? SourceId { get; set; }
        public Dictionary<string, string> UserParameters { get; set; } = [];
        public string Name { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public string Units { get; set; } = string.Empty;
        public string LongName { get; set; } = string.Empty;
        public string Designation { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        public int RowCount { get; set; }
        public List<int> MaskedRows { get; set; } = [];
    }
}
