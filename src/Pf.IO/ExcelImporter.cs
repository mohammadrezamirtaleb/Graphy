using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Pf.Data;

namespace Pf.IO;

public readonly record struct ExcelCell(string CellRef, string? Value, string? Formula, string? Type);

public static partial class ExcelImporter
{
    private static readonly XNamespace NsMain = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace NsRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly Regex CellRefRegex = CreateCellRefRegex();
    private static readonly Regex FormulaCellRefRegex = CreateFormulaCellRefRegex();

    public static IReadOnlyList<string> GetSheetNames(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        using var stream = File.OpenRead(filePath);
        return GetSheetNames(stream);
    }

    public static IReadOnlyList<string> GetSheetNames(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var workbookEntry = archive.GetEntry("xl/workbook.xml")
            ?? throw new InvalidDataException("Invalid Excel file: 'xl/workbook.xml' missing.");

        using var entryStream = workbookEntry.Open();
        var doc = XDocument.Load(entryStream);

        var sheetNames = new List<string>();
        var sheetsElem = doc.Root?.Element(NsMain + "sheets");
        if (sheetsElem != null)
        {
            foreach (var sheet in sheetsElem.Elements(NsMain + "sheet"))
            {
                string? name = (string?)sheet.Attribute("name");
                if (!string.IsNullOrEmpty(name))
                {
                    sheetNames.Add(name);
                }
            }
        }

        return sheetNames;
    }

    public static Worksheet ImportSheet(
        string filePath,
        string? targetSheetName = null,
        string? rangePicker = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        using var stream = File.OpenRead(filePath);
        return ImportSheet(stream, targetSheetName, rangePicker);
    }

    public static Worksheet ImportSheet(
        Stream stream,
        string? targetSheetName = null,
        string? rangePicker = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

        // 1. Read Workbook relationships to find sheet path
        var (sheetPath, actualSheetName) = ResolveSheetPath(archive, targetSheetName);

        // 2. Read Shared Strings table if present
        var sharedStrings = ReadSharedStrings(archive);

        // 3. Read Worksheet XML
        var sheetEntry = archive.GetEntry(sheetPath)
            ?? throw new InvalidDataException($"Worksheet entry '{sheetPath}' was not found in Excel archive.");

        using var sheetStream = sheetEntry.Open();
        var sheetDoc = XDocument.Load(sheetStream);

        // 4. Parse Rows and Cells
        var cells = ParseCells(sheetDoc, sharedStrings);

        // 5. Apply Range Filter if specified (e.g. "B2:D10")
        if (!string.IsNullOrWhiteSpace(rangePicker))
        {
            cells = FilterByRange(cells, rangePicker);
        }

        // 6. Assemble into Worksheet
        return BuildWorksheet(actualSheetName, cells);
    }

    public static Workbook ImportWorkbook(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        using var stream = File.OpenRead(filePath);
        return ImportWorkbook(stream, Path.GetFileNameWithoutExtension(filePath));
    }

    internal static Workbook ImportWorkbook(Stream stream, string name)
    {
        var sheetNames = GetSheetNames(stream);
        if (sheetNames.Count == 0) throw new InvalidDataException("No worksheets were found in the Excel workbook.");
        var wb = new Workbook(name);
        if (wb.Sheets.Count > 0)
        {
            wb.RemoveSheet(wb.Sheets[0]);
        }

        foreach (var sheetName in sheetNames)
        {
            stream.Position = 0;
            var sheet = ImportSheet(stream, sheetName);
            wb.AddSheet(sheet);
        }

        return wb;
    }

    private static (string Path, string Name) ResolveSheetPath(ZipArchive archive, string? targetSheetName)
    {
        var wbEntry = archive.GetEntry("xl/workbook.xml")
            ?? throw new InvalidDataException("xl/workbook.xml missing.");
        var relEntry = archive.GetEntry("xl/_rels/workbook.xml.rels")
            ?? throw new InvalidDataException("xl/_rels/workbook.xml.rels missing.");

        using var wbStream = wbEntry.Open();
        var wbDoc = XDocument.Load(wbStream);

        using var relStream = relEntry.Open();
        var relDoc = XDocument.Load(relStream);

        var relMap = relDoc.Root?.Elements().ToDictionary(
            e => (string?)e.Attribute("Id") ?? string.Empty,
            e => (string?)e.Attribute("Target") ?? string.Empty,
            StringComparer.Ordinal) ?? [];

        var sheets = wbDoc.Root?.Element(NsMain + "sheets")?.Elements(NsMain + "sheet").ToList() ?? [];
        if (sheets.Count == 0)
        {
            throw new InvalidDataException("No worksheets found in Excel workbook.");
        }

        XElement? chosen = null;
        if (!string.IsNullOrWhiteSpace(targetSheetName))
        {
            chosen = sheets.FirstOrDefault(s => string.Equals((string?)s.Attribute("name"), targetSheetName, StringComparison.OrdinalIgnoreCase));
        }
        chosen ??= sheets[0];

        string name = (string?)chosen.Attribute("name") ?? "Sheet1";
        string? rId = (string?)chosen.Attribute(NsRel + "id");

        if (string.IsNullOrEmpty(rId) || !relMap.TryGetValue(rId, out var target))
        {
            return ("xl/worksheets/sheet1.xml", name);
        }

        string fullPath = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
        return (fullPath, name);
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var strings = new List<string>();
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry == null) return strings;

        using var stream = entry.Open();
        var doc = XDocument.Load(stream);

        foreach (var si in doc.Root?.Elements(NsMain + "si") ?? [])
        {
            var t = si.Element(NsMain + "t");
            if (t != null)
            {
                strings.Add(t.Value);
            }
            else
            {
                // Rich text elements
                var sb = new StringBuilder();
                foreach (var r in si.Elements(NsMain + "r"))
                {
                    var rt = r.Element(NsMain + "t");
                    if (rt != null) sb.Append(rt.Value);
                }
                strings.Add(sb.ToString());
            }
        }

        return strings;
    }

    private static List<ExcelCell> ParseCells(XDocument sheetDoc, List<string> sharedStrings)
    {
        var cells = new List<ExcelCell>();
        var sheetData = sheetDoc.Root?.Element(NsMain + "sheetData");
        if (sheetData == null) return cells;

        foreach (var rowElem in sheetData.Elements(NsMain + "row"))
        {
            foreach (var cElem in rowElem.Elements(NsMain + "c"))
            {
                string? r = (string?)cElem.Attribute("r");
                if (string.IsNullOrEmpty(r)) continue;

                string? t = (string?)cElem.Attribute("t");
                string? formula = cElem.Element(NsMain + "f")?.Value;
                string? rawVal = cElem.Element(NsMain + "v")?.Value;

                string? val = t == "inlineStr"
                    ? string.Concat(cElem.Element(NsMain + "is")?.Descendants(NsMain + "t").Select(text => text.Value) ?? [])
                    : rawVal;
                if (t == "s" && int.TryParse(rawVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sIdx))
                {
                    if (sIdx >= 0 && sIdx < sharedStrings.Count)
                    {
                        val = sharedStrings[sIdx];
                    }
                }

                cells.Add(new ExcelCell(r, val, formula, t));
            }
        }

        return cells;
    }

    private static List<ExcelCell> FilterByRange(List<ExcelCell> cells, string rangeStr)
    {
        var parts = rangeStr.Split(':');
        if (parts.Length != 2) return cells;

        var (startCol, startRow) = ParseCellReference(parts[0]);
        var (endCol, endRow) = ParseCellReference(parts[1]);

        int minCol = Math.Min(startCol, endCol);
        int maxCol = Math.Max(startCol, endCol);
        int minRow = Math.Min(startRow, endRow);
        int maxRow = Math.Max(startRow, endRow);

        var filtered = new List<ExcelCell>();
        foreach (var c in cells)
        {
            var (col, row) = ParseCellReference(c.CellRef);
            if (col >= minCol && col <= maxCol && row >= minRow && row <= maxRow)
            {
                filtered.Add(c);
            }
        }
        return filtered;
    }

    private static (int Col, int Row) ParseCellReference(string cellRef)
    {
        var m = CellRefRegex.Match(cellRef);
        if (!m.Success) return (0, 0);

        string letters = m.Groups[1].Value.ToUpperInvariant();
        int row = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);

        int col = 0;
        foreach (char ch in letters)
        {
            col = (col * 26) + (ch - 'A' + 1);
        }

        return (col - 1, row - 1);
    }

    private static Worksheet BuildWorksheet(string sheetName, List<ExcelCell> cells)
    {
        var worksheet = new Worksheet(sheetName);
        if (cells.Count == 0) return worksheet;

        // Group cells by column
        var colMap = new Dictionary<int, List<(int Row, ExcelCell Cell)>>();
        int maxRow = 0;

        foreach (var c in cells)
        {
            var (colIdx, rowIdx) = ParseCellReference(c.CellRef);
            if (!colMap.TryGetValue(colIdx, out var list))
            {
                list = [];
                colMap[colIdx] = list;
            }
            list.Add((rowIdx, c));
            if (rowIdx > maxRow) maxRow = rowIdx;
        }

        var sortedColKeys = colMap.Keys.OrderBy(k => k).ToList();
        var firstRow = cells.Where(cell => ParseCellReference(cell.CellRef).Row == 0 && !string.IsNullOrWhiteSpace(cell.Value)).ToArray();
        bool hasHeader = firstRow.Length > 0 && firstRow.All(IsTextCell);
        int dataStart = hasHeader ? 1 : 0;
        int totalRows = Math.Max(0, maxRow + 1 - dataStart);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool hasNumericX = false;

        foreach (int colIdx in sortedColKeys)
        {
            var cellList = colMap[colIdx];
            var headerCell = cellList.FirstOrDefault(x => x.Row == 0).Cell;
            string fallbackName = "Col_" + (colIdx + 1).ToString(CultureInfo.InvariantCulture);
            string rawHeader = hasHeader ? headerCell.Value ?? fallbackName : fallbackName;

            var header = CsvDetector.ParseHeaderWithUnits(rawHeader);
            string baseName = string.IsNullOrWhiteSpace(header.Name) ? fallbackName :
                string.Concat(header.Name.Select(character => "\\/:*?\"<>|".Contains(character, StringComparison.Ordinal) ? '_' : character));
            string colName = baseName;
            for (int suffix = 2; !names.Add(colName); suffix++)
                colName = baseName + "_" + suffix.ToString(CultureInfo.InvariantCulture);

            if (cellList.Any(cell => cell.Row >= dataStart && IsTextCell(cell.Cell)))
            {
                var values = new string[totalRows];
                Array.Fill(values, string.Empty);
                foreach (var (row, cell) in cellList)
                    if (row >= dataStart) values[row - dataStart] = cell.Value ?? string.Empty;
                worksheet.AddColumn(new TextColumn(colName, values) { Units = header.Units });
                continue;
            }

            var designation = hasNumericX ? ColumnDesignation.Y : ColumnDesignation.X;
            hasNumericX = true;

            // Check if column is driven by formula
            var formulaCells = cellList.Where(x => x.Row >= dataStart && !string.IsNullOrEmpty(x.Cell.Formula)).ToList();
            bool isUniformFormula = formulaCells.Count > 0 && formulaCells.Count >= (totalRows * 0.8);

            if (isUniformFormula)
            {
                string sampleFormula = formulaCells[0].Cell.Formula!;
                string transFormula = TranslateExcelFormula(sampleFormula);
                var fCol = new FormulaColumn<double>(colName, transFormula, totalRows)
                {
                    Units = header.Units,
                    Designation = designation
                };

                // Populate evaluated values
                var fBuffer = new double[totalRows];
                Array.Fill(fBuffer, double.NaN);
                foreach (var (r, c) in cellList)
                {
                    if (r >= dataStart && r - dataStart < fBuffer.Length && double.TryParse(c.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                    {
                        fBuffer[r - dataStart] = val;
                    }
                }
                fCol.SetEvaluatedData(fBuffer);
                worksheet.AddColumn(fCol);
            }
            else
            {
                var buffer = new double[totalRows];
                Array.Fill(buffer, double.NaN);
                foreach (var (r, c) in cellList)
                {
                    if (r >= dataStart && r - dataStart < buffer.Length)
                    {
                        if (double.TryParse(c.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                        {
                            buffer[r - dataStart] = val;
                        }
                    }
                }

                var nCol = new NativeColumn<double>(colName, buffer)
                {
                    Units = header.Units,
                    Designation = designation
                };
                worksheet.AddColumn(nCol);
            }
        }

        return worksheet;
    }

    private static bool IsTextCell(ExcelCell cell) => cell.Type != "e" && !string.IsNullOrWhiteSpace(cell.Value) &&
        !double.TryParse(cell.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

    public static string TranslateExcelFormula(string excelFormula)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(excelFormula);
        string expr = excelFormula.Trim().TrimStart('=');

        // Convert cell references like A2, B2, C10 to col("A"), col("B")
        string translated = FormulaCellRefRegex.Replace(expr, m =>
        {
            string colLetter = m.Groups[1].Value.ToUpperInvariant();
            return $"col(\"{colLetter}\")";
        });

        // Common Excel functions: SIN -> Sin, COS -> Cos, SQRT -> Sqrt, LN -> Ln, LOG10 -> Log10
        translated = translated.Replace("SIN(", "Sin(", StringComparison.OrdinalIgnoreCase)
                               .Replace("COS(", "Cos(", StringComparison.OrdinalIgnoreCase)
                               .Replace("SQRT(", "Sqrt(", StringComparison.OrdinalIgnoreCase)
                               .Replace("EXP(", "Exp(", StringComparison.OrdinalIgnoreCase);

        return translated;
    }

    [GeneratedRegex(@"^([A-Za-z]+)(\d+)$")]
    private static partial Regex CreateCellRefRegex();

    [GeneratedRegex(@"\b([A-Za-z]+)\d+\b")]
    private static partial Regex CreateFormulaCellRefRegex();
}
