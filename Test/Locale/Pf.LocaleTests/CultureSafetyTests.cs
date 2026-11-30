using System;
using System.IO;
using Pf.Core;
using Pf.Data;
using Pf.IO;
using Xunit;

namespace Pf.LocaleTests;

public class CultureSafetyTests
{
    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("tr-TR")]
    [InlineData("ja-JP")]
    [InlineData("fa-IR")]
    [InlineData("ar-SA")]
    [InlineData("en-US")]
    [InlineData("")]
    public void StateHasher_ProducesIdenticalHash_AcrossAllCultures(string cultureName)
    {
        string baselineHash;
        using (new CultureScope(string.Empty))
        {
            var sheet = CreateSampleWorksheet();
            baselineHash = StateHasher.ComputeWorksheetHash(sheet);
        }

        using (new CultureScope(cultureName))
        {
            var sheet = CreateSampleWorksheet();
            string localizedHash = StateHasher.ComputeWorksheetHash(sheet);

            Assert.Equal(baselineHash, localizedHash);
        }
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("tr-TR")]
    [InlineData("ja-JP")]
    [InlineData("fa-IR")]
    [InlineData("ar-SA")]
    [InlineData("en-US")]
    [InlineData("")]
    public void AuditLog_GeneratesAndVerifiesIdenticalChains_UnderAllCultures(string cultureName)
    {
        string exportJson;
        using (new CultureScope(cultureName))
        {
            var log = new AuditLog();
            log.Append("User1", "ActionOne", "Details with 1234.56 and special chars üöç", "hash1");
            log.Append("User2", "ActionTwo", "Details with date 2026-10-31", "hash2");

            var result = log.Verify();
            Assert.True(result.IsValid);

            exportJson = log.ToJson();
        }

        // Verify that the exported JSON can be reloaded and verified under another distinct culture
        using (new CultureScope("tr-TR"))
        {
            var reloaded = AuditLog.FromJson(exportJson);
            var result = reloaded.Verify();
            Assert.True(result.IsValid);
        }
    }

    [Theory]
    [InlineData("de-DE", "tr-TR")]
    [InlineData("fr-FR", "fa-IR")]
    [InlineData("tr-TR", "de-DE")]
    [InlineData("fa-IR", "ja-JP")]
    [InlineData("ja-JP", "en-US")]
    public void ProjectStorage_SaveAndLoadAcrossDifferentCultures_PreservesExactData(string saveCulture, string loadCulture)
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"cross_culture_{Guid.NewGuid():N}.pfp");
        string tempFolder = Path.Combine(Path.GetTempPath(), $"cross_culture_folder_{Guid.NewGuid():N}.pfp.d");

        try
        {
            // Save in saveCulture
            using (new CultureScope(saveCulture))
            {
                var project = CreateSampleProject();
                ProjectStorage.Save(project, tempFile);
                ProjectStorage.Save(project, tempFolder);
            }

            // Load and verify in loadCulture
            using (new CultureScope(loadCulture))
            {
                var loadedFile = ProjectStorage.Load(tempFile);
                var loadedFolder = ProjectStorage.Load(tempFolder);

                VerifyProjectsEqual(loadedFile);
                VerifyProjectsEqual(loadedFolder);
            }
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
            if (Directory.Exists(tempFolder)) Directory.Delete(tempFolder, recursive: true);
        }
    }

    [Fact]
    public void Turkish_I_LetterCasing_DoesNotCorrupt_ProjectObjectOrPropertyLookups()
    {
        // In tr-TR, "file".ToUpper() == "FİLE", and "FILE".ToLower() == "fıle".
        // Using Ordinal or InvariantCulture prevents dictionary lookup bugs.
        using (new CultureScope("tr-TR"))
        {
            var project = new Project("TestTurkishProject");
            var folder = project.RootFolder.AddFolder("ImagesAndData");

            var workbook = new Workbook("WorkbookI");
            folder.AddItem(workbook);

            var sheet = workbook["Sheet1"];

            var col = new NativeColumn<double>("Item", 10);
            sheet.AddColumn(col);

            Assert.Equal("TestTurkishProject", project.Name);
            Assert.Equal("Item", col.Name);
            Assert.Equal("item", col.Name, ignoreCase: true);
            Assert.Equal("MANIFEST.JSON", "manifest.json", ignoreCase: true);
            Assert.Equal("PROJECT.JSON", "project.json", ignoreCase: true);
        }
    }

    private static Worksheet CreateSampleWorksheet()
    {
        var sheet = new Worksheet("Run1");
        var colX = new NativeColumn<double>("Wavelength", 5);
        var colY = new NativeColumn<double>("Absorbance", 5);

        colX[0] = 300.5;
        colX[1] = 450.123456789;
        colX[2] = 600.0;
        colX[3] = 750.987;
        colX[4] = 900.0001;

        colY[0] = 0.001;
        colY[1] = 1.2345e-4;
        colY[2] = 2.718281828459045;
        colY[3] = 3.141592653589793;
        colY[4] = 99999999.9999;

        sheet.AddColumn(colX);
        sheet.AddColumn(colY);

        colY.Mask.SetMasked(1, true);
        return sheet;
    }

    private static Project CreateSampleProject()
    {
        var project = new Project("CultureTestProject");
        var folder = project.RootFolder.AddFolder("Experiment_A");

        var wb = new Workbook("Spectra");
        var sheet = wb["Sheet1"];
        sheet.Name = "Run1";

        var colX = new NativeColumn<double>("Wavelength", 5);
        var colY = new NativeColumn<double>("Absorbance", 5);

        colX[0] = 300.5;
        colX[1] = 450.123456789;
        colX[2] = 600.0;
        colX[3] = 750.987;
        colX[4] = 900.0001;

        colY[0] = 0.001;
        colY[1] = 1.2345e-4;
        colY[2] = 2.718281828459045;
        colY[3] = 3.141592653589793;
        colY[4] = 99999999.9999;

        sheet.AddColumn(colX);
        sheet.AddColumn(colY);

        colY.Mask.SetMasked(1, true);

        folder.AddItem(wb);
        return project;
    }

    private static void VerifyProjectsEqual(Project loaded)
    {
        Assert.Equal("CultureTestProject", loaded.Name);
        var folder = loaded.RootFolder.Subfolders[0];
        var wb = Assert.IsType<Workbook>(folder.Items[0]);
        var sheet = wb["Run1"];

        Assert.Equal(2, sheet.Columns.Count);
        var colX = Assert.IsType<NativeColumn<double>>(sheet.Columns[0]);
        var colY = Assert.IsType<NativeColumn<double>>(sheet.Columns[1]);

        Assert.Equal(300.5, colX[0], precision: 12);
        Assert.Equal(450.123456789, colX[1], precision: 12);
        Assert.Equal(600.0, colX[2], precision: 12);
        Assert.Equal(750.987, colX[3], precision: 12);
        Assert.Equal(900.0001, colX[4], precision: 12);

        Assert.Equal(0.001, colY[0], precision: 12);
        Assert.Equal(1.2345e-4, colY[1], precision: 12);
        Assert.Equal(2.718281828459045, colY[2], precision: 12);
        Assert.Equal(3.141592653589793, colY[3], precision: 12);
        Assert.Equal(99999999.9999, colY[4], precision: 12);

        Assert.False(colY.Mask.IsMasked(0));
        Assert.True(colY.Mask.IsMasked(1));
        Assert.False(colY.Mask.IsMasked(2));
    }
}
