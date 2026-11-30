using System.Runtime.InteropServices;
using System.Text.Json;
using Pf.Core;
using Pf.Data;

namespace Pf.IO;

/// <summary>Migrates schema 1 hierarchy JSON to schema 2; absent new fields retain legacy double-column behavior.</summary>
public sealed class ProjectV1ToV2Migration : IMigration
{
    /// <inheritdoc />
    public int FromVersion => 1;
    /// <inheritdoc />
    public int ToVersion => 2;
    /// <inheritdoc />
    public string Migrate(string projectJson)
    {
        using var document = JsonDocument.Parse(projectJson);
        return document.RootElement.GetRawText();
    }
}

public static partial class ProjectStorage
{
    private static MigrationRegistry DefaultMigrations()
    {
        var registry = new MigrationRegistry(); registry.Register(new ProjectV1ToV2Migration());
        registry.Register(new ProjectV2ToV3Migration());
        registry.Register(new ProjectV3ToV4Migration());
        registry.Register(new ProjectV4ToV5Migration());
        registry.Register(new ProjectV5ToV6Migration());
        registry.Register(new ProjectV6ToV7Migration());
        return registry;
    }

    private static string StorageKind(ColumnBase column) => column switch
    {
        NativeColumn<double> => "Double", NativeColumn<long> => "Int64", NativeColumn<bool> => "Boolean",
        NativeColumn<DateTime> => "DateTime", TextColumn => "Text", FormulaColumn<double> => "FormulaDouble",
        MirrorColumn<double> => "MirrorDouble", _ => throw new NotSupportedException("Unsupported column storage type: " + column.GetType().Name)
    };

    private static byte[] EncodeColumn(ColumnBase column) => column switch
    {
        NativeColumn<double> data => MemoryMarshal.AsBytes(data.AsReadOnlySpan()).ToArray(),
        NativeColumn<long> data => MemoryMarshal.AsBytes(data.AsReadOnlySpan()).ToArray(),
        NativeColumn<bool> data => data.AsReadOnlySpan().ToArray().Select(value => value ? (byte)1 : (byte)0).ToArray(),
        NativeColumn<DateTime> data => EncodeDates(data.AsReadOnlySpan()),
        FormulaColumn<double> data => MemoryMarshal.AsBytes(data.AsReadOnlySpan()).ToArray(),
        TextColumn text => JsonSerializer.SerializeToUtf8Bytes(Enumerable.Range(0, text.RowCount).Select(index => text[index]).ToArray()),
        MirrorColumn<double> => [], _ => throw new NotSupportedException("Unsupported column storage type: " + column.GetType().Name)
    };

    private static byte[] EncodeDates(ReadOnlySpan<DateTime> values)
    {
        var encoded = new long[values.Length];
        for (int i = 0; i < values.Length; i++) encoded[i] = values[i].ToBinary();
        return MemoryMarshal.AsBytes(encoded.AsSpan()).ToArray();
    }

    private static ColumnBase DecodeColumn(ColumnDto dto, byte[] bytes)
    {
        if (dto.RowCount < 0) throw new InvalidDataException("Column row count cannot be negative.");
        string kind = dto.StorageKind.Length == 0 ? "Double" : dto.StorageKind;
        Guid id = dto.Id == Guid.Empty ? Guid.NewGuid() : dto.Id;
        ColumnBase column;
        if (kind == "Text")
        {
            var values = JsonSerializer.Deserialize<string[]>(bytes) ?? throw new InvalidDataException("Missing text column values.");
            if (values.Length != dto.RowCount) throw new InvalidDataException("Text column length mismatch.");
            column = new TextColumn(dto.Name, values) { Id = id };
        }
        else if (kind == "MirrorDouble") column = new NativeColumn<double>(dto.Name, 0) { Id = id };
        else
        {
            int elementSize = kind == "Boolean" ? 1 : 8;
            if (bytes.LongLength != (long)dto.RowCount * elementSize) throw new InvalidDataException("Column buffer length mismatch.");
            column = kind switch
            {
                "Double" => new NativeColumn<double>(dto.Name, MemoryMarshal.Cast<byte, double>(bytes).ToArray()) { Id = id },
                "Int64" => new NativeColumn<long>(dto.Name, MemoryMarshal.Cast<byte, long>(bytes).ToArray()) { Id = id },
                "Boolean" => new NativeColumn<bool>(dto.Name, bytes.Select(value => value != 0).ToArray()) { Id = id },
                "DateTime" => new NativeColumn<DateTime>(dto.Name, MemoryMarshal.Cast<byte, long>(bytes).ToArray().Select(DateTime.FromBinary).ToArray()) { Id = id },
                "FormulaDouble" => new FormulaColumn<double>(dto.Name, dto.Formula ?? string.Empty) { Id = id },
                _ => throw new InvalidDataException("Unknown column storage kind: " + kind)
            };
            if (column is FormulaColumn<double> formula)
            {
                formula.SetEvaluatedData(MemoryMarshal.Cast<byte, double>(bytes).ToArray());
                if (Enum.TryParse<RecalculateMode>(dto.RecalcMode, out var mode)) formula.RecalcMode = mode;
            }
        }
        column.Units = dto.Units; column.LongName = dto.LongName;
        if (Enum.TryParse<ColumnDesignation>(dto.Designation, out var designation)) column.Designation = designation;
        foreach (var pair in dto.UserParameters) column.UserParameters[pair.Key] = pair.Value;
        foreach (int row in dto.MaskedRows)
        {
            if (row < 0 || row >= dto.RowCount) throw new InvalidDataException("Mask row is out of range.");
            column.Mask.SetMasked(row, true);
        }
        return column;
    }

    private static void RestoreMirrors(Project project, List<(Worksheet Sheet, ColumnBase Placeholder, Guid Source)> mirrors)
    {
        var columns = new List<ColumnBase>(); CollectColumns(project.RootFolder, columns);
        var byId = columns.ToDictionary(column => column.Id);
        foreach (var (sheet, placeholder, sourceId) in mirrors)
        {
            if (!byId.TryGetValue(sourceId, out var source) || source is not NativeColumn<double> native)
                throw new InvalidDataException("Mirror source is missing or is not a native double column.");
            var mirror = new MirrorColumn<double>(placeholder.Name, native) { Id = placeholder.Id, Units = placeholder.Units,
                LongName = placeholder.LongName, Designation = placeholder.Designation };
            foreach (var pair in placeholder.UserParameters) mirror.UserParameters[pair.Key] = pair.Value;
            for (int row = 0; row < native.RowCount; row++) if (placeholder.Mask.IsMasked(row)) mirror.Mask.SetMasked(row, true);
            DateTime version = placeholder.ModifiedUtc;
            sheet.ReplaceColumn(placeholder, mirror); mirror.ModifiedUtc = version;
        }
    }
}
