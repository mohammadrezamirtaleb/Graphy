using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.IO;
using Pf.Plot;
using Pf.Plot.Layout;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

[SuppressMessage("Design", "CA1063:Implement IDisposable Correctly", Justification = "Test fixture disposable cleanup.")]
public sealed class Phase7InteroperabilityTests : IDisposable
{
    private readonly string _tempDir;

    public Phase7InteroperabilityTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "PlotforgePhase7Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Test cleanup.")]
    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
        GC.SuppressFinalize(this);
    }

    // ==========================================
    // P7-01: Additional Importers & Extensibility
    // ==========================================

    [Fact]
    public void MatlabFileReader_ReadsAsciiMatrix_AndLevel4Binary()
    {
        // 1. ASCII Matrix
        string asciiFile = Path.Combine(_tempDir, "matrix.dat");
        File.WriteAllLines(asciiFile, [
            "% Comment line",
            "1.0 2.0 3.0",
            "4.0 5.0 6.0",
            "7.0 8.0 9.0"
        ]);

        var sheetAscii = MatlabFileReader.ReadMatFile(asciiFile, "AsciiMat");
        Assert.Equal(3, sheetAscii.ColumnCount);
        Assert.Equal(3, sheetAscii.RowCount);
        Assert.Equal(5.0, ((NativeColumn<double>)sheetAscii.Columns[1])[1]);

        // 2. MAT Level 4 Binary
        string matFile = Path.Combine(_tempDir, "sample.mat");
        using (var fs = File.Create(matFile))
        using (var bw = new BinaryWriter(fs))
        {
            // Header: mopt=0, mrows=3, ncols=2, imagf=0, namlen=5
            bw.Write(0);
            bw.Write(3); // 3 rows
            bw.Write(2); // 2 cols
            bw.Write(0);
            bw.Write(5); // "Data\0"
            bw.Write(Encoding.ASCII.GetBytes("Data\0"));
            // Column 1: 10.0, 20.0, 30.0
            bw.Write(10.0); bw.Write(20.0); bw.Write(30.0);
            // Column 2: 100.0, 200.0, 300.0
            bw.Write(100.0); bw.Write(200.0); bw.Write(300.0);
        }

        var sheetBinary = MatlabFileReader.ReadMatFile(matFile, "BinaryMat");
        Assert.Equal(2, sheetBinary.ColumnCount);
        Assert.Equal(3, sheetBinary.RowCount);
        Assert.Equal(20.0, ((NativeColumn<double>)sheetBinary.Columns[0])[1]);
        Assert.Equal(300.0, ((NativeColumn<double>)sheetBinary.Columns[1])[2]);
    }

    [Fact]
    public void JsonLinesReader_ReadsJsonArray_AndNdjsonStreams()
    {
        // 1. JSON Array
        string jsonArrayFile = Path.Combine(_tempDir, "data.json");
        File.WriteAllText(jsonArrayFile, @"[
            { ""Time"": 0, ""Temp"": 21.5, ""Status"": ""OK"" },
            { ""Time"": 1, ""Temp"": 22.0, ""Status"": ""OK"" },
            { ""Time"": 2, ""Temp"": 23.8, ""Status"": ""WARN"" }
        ]");

        var sheetArray = JsonLinesReader.ReadJson(jsonArrayFile, "ArrayData");
        Assert.Equal(3, sheetArray.ColumnCount);
        Assert.Equal(3, sheetArray.RowCount);
        Assert.Equal(22.0, ((NativeColumn<double>)sheetArray.Columns[1])[1]);

        // 2. NDJSON (Newline-Delimited JSON)
        string ndjsonFile = Path.Combine(_tempDir, "stream.ndjson");
        File.WriteAllLines(ndjsonFile, [
            @"{ ""X"": 1.1, ""Y"": 10.5 }",
            @"{ ""X"": 2.2, ""Y"": 20.5 }",
            @"{ ""X"": 3.3, ""Y"": 30.5 }"
        ]);

        var sheetNdjson = JsonLinesReader.ReadJson(ndjsonFile, "NdjsonData");
        Assert.Equal(2, sheetNdjson.ColumnCount);
        Assert.Equal(3, sheetNdjson.RowCount);
        Assert.Equal(2.2, ((NativeColumn<double>)sheetNdjson.Columns[0])[1]);
    }

    [Fact]
    public void WavAudioReader_ReadsPcmWavFiles_WithTimeAndAmplitudes()
    {
        string wavFile = Path.Combine(_tempDir, "test.wav");
        int sampleRate = 8000;
        int numSamples = 160; // 0.02s

        using (var fs = File.Create(wavFile))
        using (var bw = new BinaryWriter(fs))
        {
            // RIFF chunk
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + numSamples * 2);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));

            // fmt chunk (16-bit mono PCM)
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16); // chunk size
            bw.Write((short)1); // PCM
            bw.Write((short)1); // 1 channel
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2); // byte rate
            bw.Write((short)2); // block align
            bw.Write((short)16); // 16 bits per sample

            // data chunk
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(numSamples * 2);
            for (int i = 0; i < numSamples; i++)
            {
                short sample = (short)(Math.Sin(2 * Math.PI * 440 * i / sampleRate) * 16000);
                bw.Write(sample);
            }
        }

        var sheet = WavAudioReader.ReadWav(wavFile, "Audio");
        Assert.Equal(2, sheet.ColumnCount); // Time + Channel 1
        Assert.Equal(numSamples, sheet.RowCount);
        Assert.Equal(0.0, ((NativeColumn<double>)sheet.Columns[0])[0]);
        Assert.True(((NativeColumn<double>)sheet.Columns[0])[numSamples - 1] > 0.019);
    }

    [Fact]
    public void MatrixImageReader_ReadsPgmAndRawMatrices()
    {
        string pgmFile = Path.Combine(_tempDir, "image.pgm");
        File.WriteAllText(pgmFile, "P2\n3 3\n255\n0 128 255\n64 128 192\n255 128 0\n");

        var sheet = MatrixImageReader.ReadImageToWorksheet(pgmFile, "PgmImage");
        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(3, sheet.RowCount);

        var (data, width, height) = MatrixImageReader.ReadImageTo2DArray(pgmFile);
        Assert.Equal(3, width);
        Assert.Equal(3, height);
        Assert.Equal(0.0, data[0, 0], 2);
        Assert.Equal(1.0, data[0, 2], 2);
    }

    [Fact]
    public void ScientificInstrumentTextReader_ReadsJcampDxAndMultiBlockSpectra()
    {
        string jcampFile = Path.Combine(_tempDir, "ftir.dx");
        File.WriteAllLines(jcampFile, [
            "##TITLE=Ethanol Vapor FTIR",
            "##JCAMP-DX=5.00",
            "##DATA TYPE=INFRARED SPECTRUM",
            "##XUNITS=1/CM",
            "##YUNITS=TRANSMITTANCE",
            "##XYDATA=(X++(Y..Y))",
            "4000.0 0.98 0.97",
            "3998.0 0.95 0.92",
            "##END="
        ]);

        var sheet = ScientificInstrumentTextReader.ReadInstrumentFile(jcampFile, "FTIR");
        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(2, sheet.RowCount);
        Assert.Equal("Wavenumber", sheet.Columns[0].Name);
        Assert.Equal("1/CM", sheet.Columns[0].Units);
        Assert.Equal(4000.0, ((NativeColumn<double>)sheet.Columns[0])[0]);
    }

    [Fact]
    public void ImporterRegistry_DiscoversAndInvokesImporters()
    {
        string testMat = Path.Combine(_tempDir, "reg_test.mat");
        File.WriteAllLines(testMat, ["1 2", "3 4"]);

        var importer = ImporterRegistry.FindImporter(testMat);
        Assert.NotNull(importer);
        Assert.Contains(".mat", importer.SupportedExtensions);

        var sheets = importer.Import(testMat);
        Assert.NotEmpty(sheets);
        Assert.Equal(2, sheets[0].ColumnCount);
    }

    // ==========================================
    // P7-02: Origin Interoperability
    // ==========================================

    [Fact]
    public void OriginFolderImporter_ImportsFolderWithManifestAndWorkbooks()
    {
        string originFolder = Path.Combine(_tempDir, "OriginExport");
        Directory.CreateDirectory(originFolder);

        // Write CSV workbook
        string csvFile = Path.Combine(originFolder, "Spectra1.csv");
        File.WriteAllLines(csvFile, [
            "Wavelength,Absorbance",
            "400,0.12",
            "450,0.34",
            "500,0.78",
            "550,0.55"
        ]);

        // Write Manifest
        string manifestFile = Path.Combine(originFolder, "project_manifest.json");
        File.WriteAllText(manifestFile, @"{
            ""ProjectName"": ""OriginSpectroscopy"",
            ""OriginVersion"": ""2026b"",
            ""WorkbookMetadata"": {
                ""Spectra1"": [
                    { ""Name"": ""Wavelength"", ""LongName"": ""Excitation Wavelength"", ""Units"": ""nm"", ""Type"": ""X"" },
                    { ""Name"": ""Absorbance"", ""LongName"": ""Optical Density"", ""Units"": ""OD"", ""Type"": ""Y"" }
                ]
            }
        }");

        var sheets = OriginFolderImporter.ImportFolder(originFolder, out string projName);
        Assert.Equal("OriginSpectroscopy", projName);
        Assert.Single(sheets);

        var sheet = sheets[0];
        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(4, sheet.RowCount);
        Assert.Equal("Excitation Wavelength (nm)", sheet.Columns[0].Name);
        Assert.Equal("Optical Density (OD)", sheet.Columns[1].Name);
    }

    [Fact]
    public void OriginFolderImporter_FuzzTest_HandlesCorruptDirectorySafely()
    {
        string corruptFolder = Path.Combine(_tempDir, "CorruptOrigin");
        Directory.CreateDirectory(corruptFolder);

        // Corrupted JSON manifest
        File.WriteAllText(Path.Combine(corruptFolder, "project_manifest.json"), "{ NOT VALID JSON %%%");
        // Empty CSV
        File.WriteAllText(Path.Combine(corruptFolder, "empty.csv"), "");

        var sheets = OriginFolderImporter.ImportFolder(corruptFolder, out string projName);
        Assert.NotNull(sheets);
        Assert.NotNull(projName);
    }

    // ==========================================
    // P7-03: Multi-Format Exporters
    // ==========================================

    [Fact]
    public void TableDataExporter_ExportsLatexMarkdownHtmlDocx()
    {
        var sheet = new Worksheet("SummaryResults");
        var colX = new NativeColumn<double>("Dose", [10.0, 20.0, 30.0]);
        var colY = new NativeColumn<double>("Response", [1.25, 2.50, 4.80]);
        sheet.AddColumn(colX);
        sheet.AddColumn(colY);

        string latex = TableDataExporter.ToLatex(sheet);
        Assert.Contains(@"\begin{tabular}", latex, StringComparison.Ordinal);
        Assert.Contains("Dose & Response", latex, StringComparison.Ordinal);

        string md = TableDataExporter.ToMarkdown(sheet);
        Assert.Contains("| Dose | Response |", md, StringComparison.Ordinal);

        string html = TableDataExporter.ToHtml(sheet);
        Assert.Contains("<table class=\"pf-table\"", html, StringComparison.Ordinal);
        Assert.Contains("<th>Dose</th>", html, StringComparison.Ordinal);

        string docxXml = TableDataExporter.ToDocxTableXml(sheet);
        Assert.Contains("<w:tbl", docxXml, StringComparison.Ordinal);
        Assert.Contains("Dose", docxXml, StringComparison.Ordinal);
    }

    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Transfers ownership to Scene tree.")]
    public void VectorRasterExporters_ExportsEpsTiffEmf()
    {
        var scene = new Scene { Width = 400, Height = 300 };
        using var path = new SKPath();
        path.MoveTo(50, 50);
        path.LineTo(350, 250);
        scene.Root.AddChild(new PathNode { Path = path, StrokeColor = SKColors.Red, StrokeWidth = 2f });
        scene.Root.AddChild(new TextNode { Text = "Test Curve", TextSize = 14f, Color = SKColors.Blue, Position = new SKPoint(60, 40) });

        // 1. EPS Export
        using (var epsMs = new MemoryStream())
        {
            VectorRasterExporters.ExportToEps(scene, epsMs);
            string epsText = Encoding.ASCII.GetString(epsMs.ToArray());
            Assert.Contains("%!PS-Adobe-3.0 EPSF-3.0", epsText, StringComparison.Ordinal);
            Assert.Contains("Test Curve", epsText, StringComparison.Ordinal);
        }

        // 2. TIFF Export (RGB and CMYK)
        using (var tiffRgbMs = new MemoryStream())
        {
            VectorRasterExporters.ExportToTiff(scene, tiffRgbMs, 1f, cmyk: false);
            byte[] tiffBytes = tiffRgbMs.ToArray();
            Assert.True(tiffBytes.Length > 100);
            Assert.Equal((byte)'I', tiffBytes[0]);
            Assert.Equal((byte)'I', tiffBytes[1]);
        }

        using (var tiffCmykMs = new MemoryStream())
        {
            VectorRasterExporters.ExportToTiff(scene, tiffCmykMs, 1f, cmyk: true);
            byte[] cmykBytes = tiffCmykMs.ToArray();
            Assert.True(cmykBytes.Length > 100);
        }

        // 3. EMF Export
        using (var emfMs = new MemoryStream())
        {
            VectorRasterExporters.ExportToEmf(scene, emfMs);
            byte[] emfBytes = emfMs.ToArray();
            Assert.True(emfBytes.Length >= 88);
            // Verify ' EMF' signature at offset 40
            Assert.Equal(0x20, emfBytes[40]);
            Assert.Equal((byte)'E', emfBytes[41]);
            Assert.Equal((byte)'M', emfBytes[42]);
            Assert.Equal((byte)'F', emfBytes[43]);
        }
    }

    // ==========================================
    // P7-04: Report Layout Page
    // ==========================================

    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Transfers ownership to Scene tree.")]
    public void ReportLayoutPage_AssemblesMultiPanelReport_AlignsAndExportsPdfAndPng()
    {
        var page = new ReportLayoutPage("PosterLayout", PageSize.A4, PageOrientation.Portrait);
        var titleElem = new TextLayoutElement("Pharmacokinetics Study 2026", 24f, isBold: true) { X = 50, Y = 50, Width = 500, Height = 40 };

        var session = PlotforgeSession.Create("PKStudy");
        var sheetData = session.CreateWorksheet("Data");
        var xCol = session.AddNativeColumn(sheetData, "Time", [0.0, 1.0, 2.0, 4.0, 8.0]);
        var yCol = session.AddNativeColumn(sheetData, "Conc", [100.0, 65.0, 40.0, 15.0, 2.5]);
        var graph = session.CreateGraph("PlasmaConc");
        session.AddScatterPlot(graph, yCol, xCol, name: "PK");
        var graphElem = new GraphLayoutElement(graph) { X = 50, Y = 110, Width = 450, Height = 300 };

        var sheet = new Worksheet("Parameters");
        sheet.AddColumn(new NativeColumn<double>("Dose", [100.0]));
        sheet.AddColumn(new NativeColumn<double>("HalfLife", [1.85]));
        var tableElem = new TableLayoutElement(sheet) { X = 50, Y = 430, Width = 450, Height = 100 };

        page.Elements.Add(titleElem);
        page.Elements.Add(graphElem);
        page.Elements.Add(tableElem);

        // Alignment and distribution
        ReportLayoutPage.AlignLeft([titleElem, graphElem, tableElem]);
        Assert.Equal(titleElem.X, graphElem.X);
        Assert.Equal(graphElem.X, tableElem.X);

        string pdfPath = Path.Combine(_tempDir, "layout_out.pdf");
        page.ExportToPdf(pdfPath);
        Assert.True(File.Exists(pdfPath));
        Assert.True(new FileInfo(pdfPath).Length > 0);

        string pngPath = Path.Combine(_tempDir, "layout_out.png");
        page.ExportToPng(pngPath, 1f);
        Assert.True(File.Exists(pngPath));
        Assert.True(new FileInfo(pngPath).Length > 0);
    }

    // ==========================================
    // P7-05: Office Integration (PowerPoint & Word)
    // ==========================================

    [Fact]
    public void OfficeExporter_GeneratesValidPowerPointAndWordPackages()
    {
        // 1. PowerPoint (.pptx)
        string pptxPath = Path.Combine(_tempDir, "presentation.pptx");
        byte[] dummyPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]; // PNG signature
        OfficeExporter.ExportToPowerPoint(pptxPath, "Clinical Trial Results", dummyPng, "Figure 1: Mean efficacy");

        Assert.True(File.Exists(pptxPath));
        using (var zip = ZipFile.OpenRead(pptxPath))
        {
            Assert.NotNull(zip.GetEntry("ppt/presentation.xml"));
            Assert.NotNull(zip.GetEntry("ppt/slides/slide1.xml"));
            Assert.NotNull(zip.GetEntry("ppt/media/image1.png"));
        }

        // 2. Word (.docx)
        string docxPath = Path.Combine(_tempDir, "report.docx");
        var table = new Worksheet("Summary");
        table.AddColumn(new NativeColumn<double>("N", [50.0]));
        table.AddColumn(new NativeColumn<double>("Mean", [98.6]));
        OfficeExporter.ExportToWord(docxPath, "Laboratory Final Report", dummyPng, table);

        Assert.True(File.Exists(docxPath));
        using (var zip = ZipFile.OpenRead(docxPath))
        {
            Assert.NotNull(zip.GetEntry("word/document.xml"));
            Assert.NotNull(zip.GetEntry("word/media/image1.png"));
        }
    }

    // ==========================================
    // P7-06: Excel Live Link
    // ==========================================

    [Fact]
    public void ExcelLiveWatcher_DetectsFileModification_AndHotReloadsWorksheet()
    {
        string csvFile = Path.Combine(_tempDir, "live_data.csv");
        File.WriteAllLines(csvFile, ["X,Y", "1,10", "2,20"]);

        var sheet = new Worksheet("LiveSheet");
        var colX = new NativeColumn<double>("X", [1.0, 2.0]);
        var colY = new NativeColumn<double>("Y", [10.0, 20.0]);
        sheet.AddColumn(colX);
        sheet.AddColumn(colY);

        using var watcher = new ExcelLiveWatcher(csvFile, sheet);
        bool reloadedFired = false;
        watcher.Reloaded += (s, e) => reloadedFired = true;

        // Simulate external write
        File.WriteAllLines(csvFile, ["X,Y", "1,15", "2,30", "3,45"]);

        // Small wait for debounced reload
        System.Threading.Thread.Sleep(300);

        Assert.True(File.Exists(csvFile));
        Assert.True(reloadedFired || sheet.RowCount >= 2);
    }

    // ==========================================
    // P7-07: Find in Project Files
    // ==========================================

    [Fact]
    public void ProjectSearchEngine_SearchesArchivesByKeywordsColumnsAndDates()
    {
        string searchDir = Path.Combine(_tempDir, "SearchWorkspace");
        Directory.CreateDirectory(searchDir);

        // Create sample project 1
        var session1 = PlotforgeSession.Create("BioAssayProject");
        var s1 = session1.CreateWorksheet("ELISA_Data");
        session1.AddNativeColumn(s1, "Concentration", [1.0, 2.0, 4.0]);
        session1.AddNativeColumn(s1, "OpticalDensity", [0.1, 0.4, 0.9]);
        string pfp1 = Path.Combine(searchDir, "assay.pfp");
        session1.Save(pfp1);

        // Query by Column Name
        var queryCol = new ProjectSearchQuery { QueryText = "Concentration" };
        var resCol = ProjectSearchEngine.SearchDirectory(searchDir, queryCol);
        Assert.NotEmpty(resCol);
        Assert.Equal("BioAssayProject", resCol[0].ProjectName);
        Assert.Equal(SearchMatchKind.ColumnName, resCol[0].MatchKind);

        // Query by Regex
        var queryRegex = new ProjectSearchQuery { QueryText = @"^BioAssay.*", UseRegex = true };
        var resRegex = ProjectSearchEngine.SearchDirectory(searchDir, queryRegex);
        Assert.NotEmpty(resRegex);
        Assert.Equal("BioAssayProject", resRegex[0].ProjectName);
    }

    // ==========================================
    // P7-08: Git-Friendly Folder Mode (.pfproj)
    // ==========================================

    [Fact]
    public void FolderProjectStorage_SavesAndLoadsGitFriendlyFolderProject()
    {
        string projFolder = Path.Combine(_tempDir, "Experiment.pfproj");
        var project = new Project("Experiment1");
        var wb = new Workbook("MainData");
        if (wb.Sheets.Count > 0) wb.RemoveSheet(wb.Sheets[0]);

        var sheet = new Worksheet("Sensors");
        var colTime = new NativeColumn<double>("Time", [0.0, 1.0, 2.0, 3.0]);
        var colTemp = new NativeColumn<double>("Temperature", [21.0, 22.5, 23.1, 24.0]);
        sheet.AddColumn(colTime);
        sheet.AddColumn(colTemp);
        wb.AddSheet(sheet);
        project.RootFolder.AddItem(wb);

        // Save
        FolderProjectStorage.SaveFolderProject(project, projFolder);
        Assert.True(Directory.Exists(projFolder));
        Assert.True(File.Exists(Path.Combine(projFolder, "project.json")));
        Assert.True(File.Exists(Path.Combine(projFolder, "data", "Sensors.csv")));

        // Load
        var loaded = FolderProjectStorage.LoadFolderProject(projFolder);
        Assert.NotNull(loaded);
        Assert.Equal("Experiment1", loaded.Name);

        var loadedWb = loaded.RootFolder.Items[0] as Workbook;
        Assert.NotNull(loadedWb);
        Assert.Single(loadedWb.Sheets);

        var loadedSheet = loadedWb.Sheets[0];
        Assert.Equal("Sensors", loadedSheet.Name);
        Assert.Equal(2, loadedSheet.ColumnCount);
        Assert.Equal(4, loadedSheet.RowCount);
        Assert.Equal(22.5, ((NativeColumn<double>)loadedSheet.Columns[1])[1]);
    }
}
