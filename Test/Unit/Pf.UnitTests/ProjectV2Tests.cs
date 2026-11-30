using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Pf.Core;
using Pf.Data;
using Pf.IO;

namespace Pf.UnitTests;

public sealed class ProjectV2Tests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Version2_PreservesTypedColumnsFormulaMetadataAndStableSheetIdentity(bool folderMode)
    {
        var project = new Project("Typed"); var workbook = new Workbook("Book"); var sheet = workbook[0]; project.RootFolder.AddItem(workbook);
        var source = new NativeColumn<double>("X", [1, 2, 3]) { Designation = ColumnDesignation.X }; sheet.AddColumn(source);
        var formula = new FormulaColumn<double>("Y", "X * 2"); formula.SetEvaluatedData([2, 4, 6]); sheet.AddColumn(formula);
        sheet.AddColumn(new TextColumn("Labels", ["alpha", "βeta", ""]));
        sheet.AddColumn(new NativeColumn<long>("Counts", [long.MaxValue, 3, 4]));
        sheet.AddColumn(new NativeColumn<bool>("Flags", [true, false, true]));
        sheet.AddColumn(new MirrorColumn<double>("Mirror", source));
        formula.UserParameters["Recipe"] = "safe metadata"; source.Mask.SetMasked(1, true);
        project.Variables["gain"] = "1.25"; project.Settings["analysis"] = "snapshot";
        string path = Path.Combine(Path.GetTempPath(), "pfv2-" + Guid.NewGuid().ToString("N") + (folderMode ? ".pfp.d" : ".pfp"));
        try
        {
            ProjectStorage.Save(project, path, folderMode);
            var loaded = ProjectStorage.Load(path); var restored = Assert.IsType<Workbook>(loaded.RootFolder.Items[0])[0];
            Assert.Equal(sheet.Id, restored.Id);
            Assert.Equal("gain", loaded.Variables.Keys.Single()); Assert.Equal("snapshot", loaded.Settings["analysis"]);
            Assert.Equal("X * 2", Assert.IsType<FormulaColumn<double>>(restored[1]).Formula);
            Assert.Equal("safe metadata", restored[1].UserParameters["Recipe"]);
            Assert.Equal("βeta", Assert.IsType<TextColumn>(restored[2])[1]);
            Assert.Equal(long.MaxValue, Assert.IsType<NativeColumn<long>>(restored[3])[0]);
            Assert.True(Assert.IsType<NativeColumn<bool>>(restored[4])[0]);
            var native = Assert.IsType<NativeColumn<double>>(restored[0]);
            Assert.Equal(ColumnDesignation.X, native.Designation); Assert.True(native.Mask.IsMasked(1));
            var mirror = Assert.IsType<MirrorColumn<double>>(restored[5]);
            Assert.Same(native, mirror.SourceColumn); native[0] = 99; Assert.Equal(99, mirror[0]);
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path, true); else if (File.Exists(path)) File.Delete(path); }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void LegacyWorkbook_MigratesAutomaticallyAndRejectsFutureVersions(int version)
    {
        string path = Path.Combine(Path.GetTempPath(), "pfv1-" + Guid.NewGuid().ToString("N") + ".pfp");
        Guid columnId = Guid.NewGuid();
        try
        {
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                WriteText(archive, "manifest.json", JsonSerializer.Serialize(new { Format = "GraphyProject", SchemaVersion = version }));
                WriteText(archive, "project.json", JsonSerializer.Serialize(new
                {
                    Name = "Legacy", Workbooks = new[] { new { Name = "Book", Sheets = new[] { new { Name = "Data", Columns = new[] { new { Name = "X", Id = columnId, RowCount = 3 } } } } } }
                }));
                using var stream = archive.CreateEntry("data/" + columnId.ToString("N") + ".bin").Open();
                stream.Write(MemoryMarshal.AsBytes(new double[] { 1, 2, 3 }.AsSpan()));
            }
            Assert.Equal("3", Assert.IsType<Workbook>(ProjectStorage.Load(path).RootFolder.Items[0])[0][0].GetFormattedValue(2));
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Update))
            {
                archive.GetEntry("manifest.json")!.Delete();
                WriteText(archive, "manifest.json", "{\"Format\":\"GraphyProject\",\"SchemaVersion\":999}");
            }
            Assert.Throws<InvalidDataException>(() => ProjectStorage.Load(path));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private static void WriteText(ZipArchive archive, string name, string value)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open(), Encoding.UTF8); writer.Write(value);
    }
}
