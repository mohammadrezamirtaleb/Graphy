using System;
using System.IO;
using Pf.Api;
using Pf.Data;
using Xunit;

namespace Pf.UnitTests;

public class Phase1ExitTests
{
    [Fact]
    public void Phase1_MilestoneExitTest_EndToEndVerification()
    {
        string tempPfp = Path.Combine(Path.GetTempPath(), $"phase1_exit_{Guid.NewGuid():N}.pfp");
        string tempFolder = Path.Combine(Path.GetTempPath(), $"phase1_exit_folder_{Guid.NewGuid():N}.pfp.d");

        try
        {
            // 1. Create project via API session
            var session = PlotforgeSession.Create("Phase1MilestoneProject");
            Assert.Equal("Phase1MilestoneProject", session.Project.Name);

            // 2. Add workbook with raw data
            var wb1 = session.AddWorkbook("RawDataBook", "Experiments/Spectra");
            var sheet1 = wb1.Sheets[0];
            sheet1.Name = "RawSpectra";

            double[] wavelengths = [400.0, 450.0, 500.0, 550.0, 600.0];
            var colX = session.AddNativeColumn(sheet1, "Wavelength", wavelengths);
            colX.Units = "nm";

            double[] absorbance = [0.12, 0.45, 0.89, 0.34, 0.15];
            var colY = session.AddNativeColumn(sheet1, "Absorbance", absorbance);
            colY.Units = "OD";

            // 3. Add second workbook with a MirrorColumn referencing the raw absorbance column
            var wb2 = session.AddWorkbook("AnalysisBook", "Experiments/Processed");
            var sheet2 = wb2.Sheets[0];
            sheet2.Name = "NormalizedView";

            var mirrorY = session.AddMirrorColumn(sheet2, "MirrorAbsorbance", colY);
            Assert.Equal(5, mirrorY.RowCount);
            Assert.Equal(0.89, mirrorY[2]);

            // 4. Edit cell via API
            session.SetCellValue(colY, row: 2, value: 0.999);

            // 5. Verify mirror column updates instantly with zero copy
            Assert.Equal(0.999, colY[2]);
            Assert.Equal(0.999, mirrorY[2]);

            // 6. Verify audit log integrity before saving
            var auditBeforeSave = session.VerifyAuditLog();
            Assert.True(auditBeforeSave.IsValid);

            // 7. Save project in both container (.pfp) and folder mode (.pfp.d)
            session.Save(tempPfp, folderMode: false);
            session.Save(tempFolder, folderMode: true);

            Assert.True(File.Exists(tempPfp));
            Assert.True(Directory.Exists(tempFolder));
            Assert.True(File.Exists(Path.Combine(tempFolder, "manifest.json")));
            Assert.True(File.Exists(Path.Combine(tempFolder, "project.json")));

            // 8. Reload project from .pfp container via API
            var reloadedSession = PlotforgeSession.Open(tempPfp);
            Assert.Equal("Phase1MilestoneProject", reloadedSession.Project.Name);

            var loadedFolder = reloadedSession.Project.FindOrCreatePath("Experiments/Spectra");
            var loadedWb = Assert.IsType<Workbook>(loadedFolder.Items[0]);
            var loadedSheet = loadedWb["RawSpectra"];
            var loadedColY = Assert.IsType<NativeColumn<double>>(loadedSheet["Absorbance"]);

            Assert.Equal(0.999, loadedColY[2]);
            Assert.Equal("OD", loadedColY.Units);

            // 9. Undo the edit on original session
            bool undone = session.Undo();
            Assert.True(undone);
            Assert.Equal(0.89, colY[2]);
            Assert.Equal(0.89, mirrorY[2]); // Mirror reverts instantly

            // 10. Redo the edit on original session
            bool redone = session.Redo();
            Assert.True(redone);
            Assert.Equal(0.999, colY[2]);
            Assert.Equal(0.999, mirrorY[2]);

            // 11. Final verification of audit log chain
            var finalAudit = session.VerifyAuditLog();
            Assert.True(finalAudit.IsValid);
            Assert.True(session.Audit.Count >= 6);
        }
        finally
        {
            if (File.Exists(tempPfp)) File.Delete(tempPfp);
            if (Directory.Exists(tempFolder)) Directory.Delete(tempFolder, recursive: true);
        }
    }
}
