using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Pf.Api;
using Pf.Data;
using Pf.IO;
using Xunit;

namespace Pf.UnitTests;

public sealed class ExcelImportTests
{
    private static byte[] CreateSampleExcelArchive(
        string sheetName = "Sheet1",
        string[]? headers = null,
        double[][]? data = null,
        string? formula = null)
    {
        headers ??= ["Time (s)", "Signal (V)", "Doubled"];
        data ??=
        [
            [1.0, 10.0, 20.0],
            [2.0, 20.0, 40.0],
            [3.0, 30.0, 60.0]
        ];

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            // 1. [Content_Types].xml
            var ct = zip.CreateEntry("[Content_Types].xml");
            using (var sw = new StreamWriter(ct.Open(), Encoding.UTF8))
            {
                sw.Write("""
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                        <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                        <Default Extension="xml" ContentType="application/xml"/>
                        <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                        <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                        <Override PartName="/xl/sharedStrings.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sharedStrings+xml"/>
                    </Types>
                    """);
            }

            // 2. xl/_rels/workbook.xml.rels
            var rels = zip.CreateEntry("xl/_rels/workbook.xml.rels");
            using (var sw = new StreamWriter(rels.Open(), Encoding.UTF8))
            {
                sw.Write("""
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                        <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                        <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/sharedStrings" Target="sharedStrings.xml"/>
                    </Relationships>
                    """);
            }

            // 3. xl/workbook.xml
            var wb = zip.CreateEntry("xl/workbook.xml");
            using (var sw = new StreamWriter(wb.Open(), Encoding.UTF8))
            {
                sw.Write($"""
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                        <sheets>
                            <sheet name="{sheetName}" sheetId="1" r:id="rId1"/>
                        </sheets>
                    </workbook>
                    """);
            }

            // 4. xl/sharedStrings.xml
            var ss = zip.CreateEntry("xl/sharedStrings.xml");
            using (var sw = new StreamWriter(ss.Open(), Encoding.UTF8))
            {
                var sb = new StringBuilder();
                sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<sst xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" count=\"").Append(headers.Length).Append("\" uniqueCount=\"").Append(headers.Length).Append("\">\n");
                foreach (var h in headers)
                {
                    sb.Append("<si><t>").Append(h).Append("</t></si>\n");
                }
                sb.Append("</sst>");
                sw.Write(sb.ToString());
            }

            // 5. xl/worksheets/sheet1.xml
            var ws = zip.CreateEntry("xl/worksheets/sheet1.xml");
            using (var sw = new StreamWriter(ws.Open(), Encoding.UTF8))
            {
                var sb = new StringBuilder();
                sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">\n<sheetData>\n");

                // Header row 1
                sb.Append("<row r=\"1\">\n");
                for (int c = 0; c < headers.Length; c++)
                {
                    char colLetter = (char)('A' + c);
                    sb.Append("<c r=\"").Append(colLetter).Append("1\" t=\"s\"><v>").Append(c).Append("</v></c>\n");
                }
                sb.Append("</row>\n");

                // Data rows
                for (int r = 0; r < data.Length; r++)
                {
                    int rowNum = r + 2;
                    sb.Append("<row r=\"").Append(rowNum).Append("\">\n");
                    for (int c = 0; c < data[r].Length; c++)
                    {
                        char colLetter = (char)('A' + c);
                        double val = data[r][c];

                        if (c == 2 && !string.IsNullOrEmpty(formula))
                        {
                            // Formula cell e.g. <f>B2*2</f><v>20</v>
                            sb.Append("<c r=\"").Append(colLetter).Append(rowNum).Append("\"><f>").Append(formula.Replace("{r}", rowNum.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)).Append("</f><v>").Append(val.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append("</v></c>\n");
                        }
                        else
                        {
                            sb.Append("<c r=\"").Append(colLetter).Append(rowNum).Append("\"><v>").Append(val.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append("</v></c>\n");
                        }
                    }
                    sb.Append("</row>\n");
                }

                sb.Append("</sheetData>\n</worksheet>");
                sw.Write(sb.ToString());
            }
        }

        return ms.ToArray();
    }

    [Fact]
    public void TranslateExcelFormula_ConvertsCellReferencesAndFunctions()
    {
        string f1 = "=A2*2";
        Assert.Equal("col(\"A\")*2", ExcelImporter.TranslateExcelFormula(f1));

        string f2 = "=SIN(A2) + COS(B2)";
        Assert.Equal("Sin(col(\"A\")) + Cos(col(\"B\"))", ExcelImporter.TranslateExcelFormula(f2));

        string f3 = "=SQRT(C10) * 1.5";
        Assert.Equal("Sqrt(col(\"C\")) * 1.5", ExcelImporter.TranslateExcelFormula(f3));
    }

    [Fact]
    public void GetSheetNames_ExtractsAllSheetsFromWorkbookXml()
    {
        byte[] bytes = CreateSampleExcelArchive("ExperimentSheet");
        using var ms = new MemoryStream(bytes);

        var sheetNames = ExcelImporter.GetSheetNames(ms);
        Assert.Single(sheetNames);
        Assert.Equal("ExperimentSheet", sheetNames[0]);
    }

    [Fact]
    public void ImportSheet_ReadsHeadersUnitsAndNumericValuesAccurately()
    {
        byte[] bytes = CreateSampleExcelArchive("TestRun");
        using var ms = new MemoryStream(bytes);

        var sheet = ExcelImporter.ImportSheet(ms, "TestRun");
        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(3, sheet.RowCount);

        Assert.Equal("Time", sheet.Columns[0].Name);
        Assert.Equal("s", sheet.Columns[0].Units);
        Assert.Equal("Signal", sheet.Columns[1].Name);
        Assert.Equal("V", sheet.Columns[1].Units);

        Assert.Equal(1.0, ((NativeColumn<double>)sheet.Columns[0])[0]);
        Assert.Equal(10.0, ((NativeColumn<double>)sheet.Columns[1])[0]);
        Assert.Equal(20.0, ((NativeColumn<double>)sheet.Columns[2])[0]);
    }

    [Fact]
    public void ImportSheet_WithFormula_CreatesFormulaColumn()
    {
        byte[] bytes = CreateSampleExcelArchive("FormulaSheet", formula: "B{r}*2");
        using var ms = new MemoryStream(bytes);

        var sheet = ExcelImporter.ImportSheet(ms, "FormulaSheet");
        Assert.Equal(3, sheet.ColumnCount);

        var fCol = Assert.IsType<FormulaColumn<double>>(sheet.Columns[2]);
        Assert.Equal("col(\"B\")*2", fCol.Formula);
        Assert.Equal(20.0, fCol[0]);
        Assert.Equal(40.0, fCol[1]);
        Assert.Equal(60.0, fCol[2]);
    }

    [Fact]
    public void ImportSheet_WithRangePicker_FiltersCellsCorrectly()
    {
        byte[] bytes = CreateSampleExcelArchive("RangeSheet");
        using var ms = new MemoryStream(bytes);

        // Pick range A1:B2 (header row 1 + first data row 2)
        var sheet = ExcelImporter.ImportSheet(ms, "RangeSheet", rangePicker: "A1:B2");
        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(1, sheet.RowCount);
        Assert.Equal(1.0, ((NativeColumn<double>)sheet.Columns[0])[0]);
        Assert.Equal(10.0, ((NativeColumn<double>)sheet.Columns[1])[0]);
    }

    [Theory]
    [InlineData(".xlsx")]
    [InlineData(".dat")]
    public void ImportDataFile_RecognizesExcelContentAndSupportsUndo(string extension)
    {
        string path = Path.Combine(Path.GetTempPath(), "graphy-excel-" + Guid.NewGuid().ToString("N") + extension);
        try
        {
            File.WriteAllBytes(path, CreateSampleExcelArchive("Measurements"));
            var session = PlotforgeSession.Create();
            var workbook = session.ImportDataFile(path);
            var sheet = Assert.Single(workbook.Sheets);
            Assert.Equal("Measurements", sheet.Name);
            Assert.Equal(30, Assert.IsType<NativeColumn<double>>(sheet.Columns[1])[2]);
            Assert.Throws<InvalidDataException>(() => CsvImporter.Import(path));
            session.Commands.Undo();
            Assert.DoesNotContain(workbook, session.Project.RootFolder.Items);
            session.Commands.Redo();
            Assert.Contains(workbook, session.Project.RootFolder.Items);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ImportDataFile_InvalidExcelLeavesProjectUnchanged()
    {
        string path = Path.Combine(Path.GetTempPath(), $"graphy-invalid-{Guid.NewGuid():N}.xlsx");
        try
        {
            File.WriteAllText(path, "not a workbook");
            var session = PlotforgeSession.Create();
            int before = session.Project.RootFolder.Items.Count;
            Assert.Throws<InvalidDataException>(() => session.ImportDataFile(path));
            Assert.Equal(before, session.Project.RootFolder.Items.Count);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ImportSheet_PreservesNumericFirstRowAndInlineText()
    {
        using var stream = new MemoryStream();
        stream.Write(CreateSampleExcelArchive());
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            archive.GetEntry("xl/worksheets/sheet1.xml")!.Delete();
            using var writer = new StreamWriter(archive.CreateEntry("xl/worksheets/sheet1.xml").Open());
            writer.Write("""
                <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                    <sheetData>
                        <row r="1"><c r="A1"><v>12.5</v></c><c r="B1" t="inlineStr"><is><t>Sample A</t></is></c></row>
                        <row r="2"><c r="B2" t="inlineStr"><is><t>Sample B</t></is></c></row>
                    </sheetData>
                </worksheet>
                """);
        }
        stream.Position = 0;
        var sheet = ExcelImporter.ImportSheet(stream);
        var values = Assert.IsType<NativeColumn<double>>(sheet.Columns[0]);
        Assert.Equal(12.5, values[0]);
        Assert.True(double.IsNaN(values[1]));
        Assert.Equal("Sample A", Assert.IsType<TextColumn>(sheet.Columns[1])[0]);
    }

    [Fact]
    public void PlotforgeSession_ApiExcelImportParity_WorksCorrectly()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"excel_api_{Guid.NewGuid():N}.xlsx");
        try
        {
            byte[] bytes = CreateSampleExcelArchive("LabResults");
            File.WriteAllBytes(tempFile, bytes);

            var session = PlotforgeSession.Create("ExcelSessionTest");
            var sheet = session.ImportExcel(tempFile);

            Assert.Equal("LabResults", sheet.Name);
            Assert.Equal(3, sheet.ColumnCount);
            Assert.Equal(3, sheet.RowCount);

            var names = PlotforgeSession.GetExcelSheetNames(tempFile);
            Assert.Single(names);
            Assert.Equal("LabResults", names[0]);

            var auditVerif = session.VerifyAuditLog();
            Assert.True(auditVerif.IsValid);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
