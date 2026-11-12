using Pf.Data;

namespace Pf.IO;

/// <summary>Recognizes worksheet files and loads them using the appropriate parser.</summary>
public static class TabularFileImporter
{
    /// <summary>Reads a text data file or an Open XML Excel workbook.</summary>
    public static Workbook Import(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        string name = Path.GetFileNameWithoutExtension(filePath);
        using var stream = File.OpenRead(filePath);
        var container = DetectContainer(stream);
        if (container == FileContainer.Zip) return ExcelImporter.ImportWorkbook(stream, name);
        if (container == FileContainer.Ole || string.Equals(Path.GetExtension(filePath), ".xls", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Legacy or encrypted Excel files must be saved as an unencrypted XLSX workbook before import.");
        if (Path.GetExtension(filePath).ToUpperInvariant() is ".XLSX" or ".XLSM" or ".XLSB")
            throw new InvalidDataException("This file does not contain a valid Excel workbook.");

        var sheet = CsvImporter.ImportFromStream(stream, name);
        if (sheet.ColumnCount == 0) throw new InvalidDataException("No table was found in the selected file.");
        var workbook = new Workbook(name);
        workbook.RemoveSheet(workbook.Sheets[0]);
        workbook.AddSheet(sheet);
        return workbook;
    }

    internal static FileContainer DetectContainer(Stream stream)
    {
        long position = stream.Position;
        Span<byte> header = stackalloc byte[8];
        int length = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        stream.Position = position;
        if (length >= 4 && header[0] == 0x50 && header[1] == 0x4B &&
            (header[2], header[3]) is (3, 4) or (5, 6) or (7, 8))
            return FileContainer.Zip;
        if (length == 8 && header.SequenceEqual(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }))
            return FileContainer.Ole;
        return FileContainer.Text;
    }

    internal enum FileContainer { Text, Zip, Ole }
}
