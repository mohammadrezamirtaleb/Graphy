using System;
using System.IO;
using System.Text;
using System.Threading;
using Pf.Api;
using Pf.Data;
using Pf.IO;
using Xunit;

namespace Pf.UnitTests;

public sealed class CsvImportTests
{
    [Fact]
    public void Case01_StandardCommaSeparatedWithHeader_ImportsCleanly()
    {
        string text = "Time,Voltage,Current\n0.1,1.5,10.2\n0.2,2.5,20.4\n0.3,3.5,30.6";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "StdCsv");

        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(3, sheet.RowCount);
        Assert.Equal("Time", sheet.Columns[0].Name);
        Assert.Equal(ColumnDesignation.X, sheet.Columns[0].Designation);
        Assert.Equal(1.5, ((NativeColumn<double>)sheet.Columns[1])[0]);
    }

    [Fact]
    public void Case02_EuropeanSemicolonWithDecimalCommas_ParsesCorrectly()
    {
        string text = "Zeit;Spannung;Strom\n0,1;1,55;10,25\n0,2;2,75;20,45\n0,3;3,95;30,65";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "EuroCsv");

        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(3, sheet.RowCount);
        Assert.Equal(1.55, ((NativeColumn<double>)sheet.Columns[1])[0]);
        Assert.Equal(2.75, ((NativeColumn<double>)sheet.Columns[1])[1]);
    }

    [Fact]
    public void Case03_TabSeparatedData_ImportsCorrectly()
    {
        string text = "X\tY1\tY2\n1.0\t10.0\t100.0\n2.0\t20.0\t200.0";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "TsvData");

        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(2, sheet.RowCount);
        Assert.Equal(100.0, ((NativeColumn<double>)sheet.Columns[2])[0]);
    }

    [Fact]
    public void Case04_PipeDelimitedData_ImportsCorrectly()
    {
        string text = "Index|Signal|Baseline\n1|4.5|1.2\n2|5.8|1.3\n3|6.2|1.1";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "PipeData");

        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(3, sheet.RowCount);
        Assert.Equal(4.5, ((NativeColumn<double>)sheet.Columns[1])[0]);
    }

    [Fact]
    public void Case05_SpaceDelimitedTable_ImportsCorrectly()
    {
        string text = "A B C\n1.1 2.2 3.3\n4.4 5.5 6.6";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "SpaceData");

        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(2, sheet.RowCount);
        Assert.Equal(2.2, ((NativeColumn<double>)sheet.Columns[1])[0]);
    }

    [Fact]
    public void Case06_QuotedFieldsWithCommas_PreservesTokenStructure()
    {
        string text = "\"Time, s\",\"Sensor, A\",\"Sensor, B\"\n1.0,20.5,30.2\n2.0,25.5,35.2";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "QuotedHeader");

        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(2, sheet.RowCount);
        Assert.Contains("Sensor", sheet.Columns[1].Name, StringComparison.Ordinal);
    }

    [Fact]
    public void Case07_QuotedFieldsWithEscapedQuotes_ParsesCorrectly()
    {
        string text = "\"Sample \"\"Alpha\"\"\",Value\n1.0,99.9";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "EscapedQuotes");

        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(99.9, ((NativeColumn<double>)sheet.Columns[1])[0]);
    }

    [Fact]
    public void Case08_UnitsInParentheses_ExtractsNameAndUnits()
    {
        string text = "Time (s),Voltage (mV),Power (W)\n0,10,0.5\n1,20,1.2";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "UnitsParen");

        Assert.Equal("Time", sheet.Columns[0].Name);
        Assert.Equal("s", sheet.Columns[0].Units);
        Assert.Equal("Voltage", sheet.Columns[1].Name);
        Assert.Equal("mV", sheet.Columns[1].Units);
        Assert.Equal("Power", sheet.Columns[2].Name);
        Assert.Equal("W", sheet.Columns[2].Units);
    }

    [Fact]
    public void Case09_UnitsInSquareBrackets_ExtractsNameAndUnits()
    {
        string text = "Distance [nm],Force [pN]\n0.5,12.3\n1.5,24.6";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "UnitsBracket");

        Assert.Equal("Distance", sheet.Columns[0].Name);
        Assert.Equal("nm", sheet.Columns[0].Units);
        Assert.Equal("Force", sheet.Columns[1].Name);
        Assert.Equal("pN", sheet.Columns[1].Units);
    }

    [Fact]
    public void Case10_UnitsInCurlyBraces_ExtractsNameAndUnits()
    {
        string text = "Temp {K},Heat {J}\n293.15,100\n300.0,250";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "UnitsBrace");

        Assert.Equal("Temp", sheet.Columns[0].Name);
        Assert.Equal("K", sheet.Columns[0].Units);
        Assert.Equal("Heat", sheet.Columns[1].Name);
        Assert.Equal("J", sheet.Columns[1].Units);
    }

    [Fact]
    public void Case11_SeparateUnitsRow_ImportsHeaderAndUnits()
    {
        string text = "Speed,Torque\nm/s,N*m\n10.5,50.2\n20.5,80.1";
        var profile = new ImportProfile
        {
            HeaderRowIndex = 0,
            UnitsRowIndex = 1,
            DataStartRowIndex = 2
        };

        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "SeparateUnits", profile);

        Assert.Equal("Speed", sheet.Columns[0].Name);
        Assert.Equal("m/s", sheet.Columns[0].Units);
        Assert.Equal("Torque", sheet.Columns[1].Name);
        Assert.Equal("N*m", sheet.Columns[1].Units);
        Assert.Equal(2, sheet.RowCount);
    }

    [Fact]
    public void Case12_LeadingHashComments_IgnoredGracefully()
    {
        string text = "# Experiment log 2026-11-01\n# Calibration factor: 1.05\nTime,Value\n0,1.0\n1,2.0";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "HashComments");

        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(2, sheet.RowCount);
        Assert.Equal("Time", sheet.Columns[0].Name);
    }

    [Fact]
    public void Case13_LeadingSlashComments_IgnoredGracefully()
    {
        string text = "// Origin export\n// Operator: LabTech\nX,Y\n10,20\n30,40";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "SlashComments");

        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(2, sheet.RowCount);
    }

    [Fact]
    public void Case14_LeadingPercentComments_IgnoredGracefully()
    {
        string text = "% MATLAB data dump\n% Matrix 2x2\nA,B\n5,6\n7,8";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "PercentComments");

        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(2, sheet.RowCount);
    }

    [Fact]
    public void Case15_TrailingBlankLines_DoNotCorruptRowCount()
    {
        string text = "X,Y\n1,2\n3,4\n\n   \n\r\n";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "BlankLines");

        Assert.Equal(2, sheet.RowCount);
    }

    [Fact]
    public void Case16_EmptyCellsAndMissingValues_SetToNaN()
    {
        string text = "A,B,C\n1,,3\n4,5,\n,7,8";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "MissingCells");

        Assert.Equal(3, sheet.RowCount);
        Assert.True(double.IsNaN(((NativeColumn<double>)sheet.Columns[1])[0]));
        Assert.True(double.IsNaN(((NativeColumn<double>)sheet.Columns[2])[1]));
        Assert.True(double.IsNaN(((NativeColumn<double>)sheet.Columns[0])[2]));
    }

    [Fact]
    public void Case17_ExplicitNanNullAndNA_SetToNaN()
    {
        string text = "Val1,Val2,Val3\nNaN,null,#N/A\n1.0,2.0,3.0";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "TokenMissing");

        Assert.True(double.IsNaN(((NativeColumn<double>)sheet.Columns[0])[0]));
        Assert.True(double.IsNaN(((NativeColumn<double>)sheet.Columns[1])[0]));
        Assert.True(double.IsNaN(((NativeColumn<double>)sheet.Columns[2])[0]));
        Assert.Equal(1.0, ((NativeColumn<double>)sheet.Columns[0])[1]);
    }

    [Fact]
    public void Case18_ScientificNotationPositiveExponent_ParsesExactValue()
    {
        string text = "Wavelength,Flux\n5.5E+02,1.25E+05\n6.0e+02,2.50e+05";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "SciPos");

        Assert.Equal(550.0, ((NativeColumn<double>)sheet.Columns[0])[0]);
        Assert.Equal(125000.0, ((NativeColumn<double>)sheet.Columns[1])[0]);
    }

    [Fact]
    public void Case19_ScientificNotationNegativeExponent_ParsesExactValue()
    {
        string text = "Time,Current\n1.0E-03,3.45E-09\n2.0e-03,6.78e-09";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "SciNeg");

        Assert.Equal(0.001, ((NativeColumn<double>)sheet.Columns[0])[0]);
        Assert.Equal(3.45E-09, ((NativeColumn<double>)sheet.Columns[1])[0]);
    }

    [Fact]
    public void Case20_IrregularWhitespacePadding_TrimmedCorrectly()
    {
        string text = "   Col1  ,   Col2   \n   12.34   ,   56.78   \n  90.12  ,  34.56  ";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "PaddedData");

        Assert.Equal("Col1", sheet.Columns[0].Name);
        Assert.Equal("Col2", sheet.Columns[1].Name);
        Assert.Equal(12.34, ((NativeColumn<double>)sheet.Columns[0])[0]);
        Assert.Equal(56.78, ((NativeColumn<double>)sheet.Columns[1])[0]);
    }

    [Fact]
    public void Case21_HeaderlessNumericMatrix_AssignsDefaultColumnNames()
    {
        string text = "1.0,2.0,3.0\n4.0,5.0,6.0\n7.0,8.0,9.0";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "Headerless");

        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(3, sheet.RowCount);
        Assert.Equal(1.0, ((NativeColumn<double>)sheet.Columns[0])[0]);
    }

    [Fact]
    public void Case22_SingleColumnDataFile_ImportsCorrectly()
    {
        string text = "SingleSeries\n100\n200\n300\n400";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "SingleCol");

        Assert.Equal(1, sheet.ColumnCount);
        Assert.Equal(4, sheet.RowCount);
        Assert.Equal(300.0, ((NativeColumn<double>)sheet.Columns[0])[2]);
    }

    [Fact]
    public void Case23_SingleRowDataFile_ImportsCorrectly()
    {
        string text = "X,Y\n42.0,84.0";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "SingleRow");

        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(1, sheet.RowCount);
        Assert.Equal(42.0, ((NativeColumn<double>)sheet.Columns[0])[0]);
    }

    [Fact]
    public void Case24_UnicodeCharactersInHeaderAndUnits_PreservedBitExact()
    {
        string text = "Temperatur (°C),Spannung (µV),Widerstand (Ω)\n25.0,150.5,1000.0\n30.0,180.2,1050.0";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "UnicodeHeaders");

        Assert.Equal("Temperatur", sheet.Columns[0].Name);
        Assert.Equal("°C", sheet.Columns[0].Units);
        Assert.Equal("Spannung", sheet.Columns[1].Name);
        Assert.Equal("µV", sheet.Columns[1].Units);
        Assert.Equal("Widerstand", sheet.Columns[2].Name);
        Assert.Equal("Ω", sheet.Columns[2].Units);
    }

    [Fact]
    public void Case25_Utf8WithBom_DetectsAndImportsWithoutCorruption()
    {
        byte[] bom = [0xEF, 0xBB, 0xBF];
        byte[] content = Encoding.UTF8.GetBytes("Time,Amplitude\n1.0,10.0\n2.0,20.0");
        byte[] full = new byte[bom.Length + content.Length];
        Buffer.BlockCopy(bom, 0, full, 0, bom.Length);
        Buffer.BlockCopy(content, 0, full, bom.Length, content.Length);

        using var ms = new MemoryStream(full);
        var sheet = CsvImporter.ImportFromStream(ms, "BomSheet");

        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal("Time", sheet.Columns[0].Name);
        Assert.Equal(2, sheet.RowCount);
    }

    [Fact]
    public void Case26_DuplicateColumnNames_AutomaticallyDisambiguated()
    {
        string text = "Signal,Signal,Signal\n1,2,3\n4,5,6";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var sheet = CsvImporter.ImportFromStream(ms, "DedupeCols");

        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal("Signal", sheet.Columns[0].Name);
        Assert.Equal("Signal_2", sheet.Columns[1].Name);
        Assert.Equal("Signal_3", sheet.Columns[2].Name);
    }

    [Fact]
    public void Case27_LivePreviewGeneration_YieldsAccurateRows()
    {
        string text = "ColA,ColB\n1,2\n3,4\n5,6\n7,8\n9,10";
        var preview = CsvImporter.GeneratePreview(text, 3);

        Assert.Equal(3, preview.Count);
        Assert.Equal(["ColA", "ColB"], preview[0]);
        Assert.Equal(["1", "2"], preview[1]);
        Assert.Equal(["3", "4"], preview[2]);
    }

    [Fact]
    public void Case28_ImportProfile_SerializationRoundTrip_MatchesProperties()
    {
        var profile = new ImportProfile
        {
            Name = "Chromatography",
            Delimiter = ';',
            DecimalSeparator = ',',
            HeaderRowIndex = 2,
            UnitsRowIndex = 3,
            ParseUnitsFromHeaders = false,
            EnableFileWatcher = true
        };

        string json = profile.ToJson();
        var restored = ImportProfile.FromJson(json);

        Assert.Equal("Chromatography", restored.Name);
        Assert.Equal(';', restored.Delimiter);
        Assert.Equal(',', restored.DecimalSeparator);
        Assert.Equal(2, restored.HeaderRowIndex);
        Assert.Equal(3, restored.UnitsRowIndex);
        Assert.False(restored.ParseUnitsFromHeaders);
        Assert.True(restored.EnableFileWatcher);
    }

    [Fact]
    public void Case29_MultiFileBatchImport_CreatesWorkbookWithAllSheets()
    {
        string f1 = Path.Combine(Path.GetTempPath(), $"multi1_{Guid.NewGuid():N}.csv");
        string f2 = Path.Combine(Path.GetTempPath(), $"multi2_{Guid.NewGuid():N}.csv");

        try
        {
            File.WriteAllText(f1, "T,V\n1,10\n2,20");
            File.WriteAllText(f2, "Freq,Gain\n100,5\n200,8");

            var wb = CsvImporter.ImportFiles([f1, f2], "BatchBook");
            Assert.Equal(2, wb.Sheets.Count);
            Assert.Equal("T", wb.Sheets[0].Columns[0].Name);
            Assert.Equal("Freq", wb.Sheets[1].Columns[0].Name);
        }
        finally
        {
            if (File.Exists(f1)) File.Delete(f1);
            if (File.Exists(f2)) File.Delete(f2);
        }
    }

    [Fact]
    public void Case30_FileWatcherImporter_ReloadsOnDiskChange()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"watch_{Guid.NewGuid():N}.csv");
        try
        {
            File.WriteAllText(tempFile, "X,Y\n1,10\n2,20");
            var sheet = CsvImporter.Import(tempFile);

            using var reloadedEvent = new ManualResetEventSlim(false);
            using var watcher = new FileWatcherImporter(tempFile, sheet);
            Exception? reloadError = null;
            watcher.Reloaded += (_, _) =>
            {
                try
                {
                    // Reload completion must release the source file for callers.
                    using var exclusive = new FileStream(tempFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException error)
                {
                    reloadError = error;
                }
                finally
                {
                    reloadedEvent.Set();
                }
            };

            // Append a row and update file
            Thread.Sleep(50);
            File.WriteAllText(tempFile, "X,Y\n1,10\n2,20\n3,30");

            bool triggered = reloadedEvent.Wait(TimeSpan.FromSeconds(3));
            Assert.True(triggered, "FileWatcher did not trigger reload event in time.");
            Assert.Null(reloadError);
            Assert.Equal(3, sheet.RowCount);
            Assert.Equal(30.0, ((NativeColumn<double>)sheet.Columns[1])[2]);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void Case31_PlotforgeSession_ApiImportParity_WorksCorrectly()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"api_import_{Guid.NewGuid():N}.csv");
        try
        {
            File.WriteAllText(tempFile, "Time (s),Signal (V)\n0.0,1.0\n1.0,2.5\n2.0,3.5");

            var session = PlotforgeSession.Create("SessionImportTest");
            var sheet = session.ImportCsv(tempFile);

            Assert.Equal("Time", sheet.Columns[0].Name);
            Assert.Equal("s", sheet.Columns[0].Units);
            Assert.Equal(3, sheet.RowCount);

            var verification = session.VerifyAuditLog();
            Assert.True(verification.IsValid);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
