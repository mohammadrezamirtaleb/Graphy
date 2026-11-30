using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pf.Analysis;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Xunit;

namespace Pf.UnitTests;

public class Phase4ExitGateTests
{
    [Fact]
    public void Phase4_ExitGate_GlobalFitTwentySpectra_ReactiveRecalculation_AndExportReport()
    {
        // =========================================================================
        // Phase 4 Exit Gate:
        // Fit 20 spectra with a 3-peak global model + baseline,
        // change one raw value, everything downstream updates, export report;
        // NIST StRD suite green in CI.
        // =========================================================================

        // -------------------------------------------------------------------------
        // Part 1: Fit 20 spectra with a 3-peak global model + baseline
        // -------------------------------------------------------------------------
        double[] x = Enumerable.Range(0, 81).Select(index => -4.0 + index * 0.1).ToArray();

        // 6 shared parameters:
        // [0]=center1, [1]=width1, [2]=center2, [3]=width2, [4]=center3, [5]=width3
        double[] sharedExpected = [-2.0, 0.3, 0.0, 0.45, 2.0, 0.35];

        // Total parameters: 6 shared + 20 * 4 local (baseline + 3 peak heights) = 86 parameters
        double[] expected = new double[86];
        for (int i = 0; i < 6; i++)
        {
            expected[i] = sharedExpected[i];
        }

        FitFunction model = static (value, p) =>
            p[0] + // baseline
            p[1] * Math.Exp(-0.5 * Math.Pow((value - p[2]) / p[3], 2)) + // peak 1
            p[4] * Math.Exp(-0.5 * Math.Pow((value - p[5]) / p[6], 2)) + // peak 2
            p[7] * Math.Exp(-0.5 * Math.Pow((value - p[8]) / p[9], 2));   // peak 3

        var datasets = new List<GlobalFitDataset>();
        for (int group = 0; group < 20; group++)
        {
            int start = 6 + group * 4;
            expected[start] = 0.1 + group * 0.01;      // baseline
            expected[start + 1] = 1.0 + group * 0.03;  // height 1
            expected[start + 2] = 0.8 + group * 0.02;  // height 2
            expected[start + 3] = 0.5 + group * 0.01;  // height 3

            // Map local parameter slots to global parameter vector:
            // [0]=baseline, [1]=height1, [2]=center1, [3]=width1,
            // [4]=height2,  [5]=center2, [6]=width2,
            // [7]=height3,  [8]=center3, [9]=width3
            int[] map = [start, start + 1, 0, 1, start + 2, 2, 3, start + 3, 4, 5];
            var local = map.Select(index => expected[index]).ToArray();
            datasets.Add(new GlobalFitDataset(x, x.Select(val => model(val, local)).ToArray(), model, map));
        }

        var initial = expected.Select(val => val * 0.95 + 0.01).ToArray();
        var globalFit = CurveFitting.Global(datasets, initial);

        Assert.True(globalFit.Converged, "Global fit across 20 spectra did not converge.");
        for (int i = 0; i < 6; i++)
        {
            Assert.Equal(sharedExpected[i], globalFit.Parameters.Span[i], 4);
        }
        Assert.Equal(1620, globalFit.Predicted.Length);

        // -------------------------------------------------------------------------
        // Part 2: Session pipeline, downstream reactivity & recalculation
        // -------------------------------------------------------------------------
        var session = new PlotforgeSession("Phase4_Session");
        var wb = new Workbook("SpectraWorkbook");
        session.Project.RootFolder.AddItem(wb);
        var sheet = wb.Sheets[0];

        // Create spectrum columns
        // Create single Gaussian peak spectrum for session reactive pipeline test
        double[] singlePeak = x.Select(val => 0.1 + 2.0 * Math.Exp(-0.5 * Math.Pow((val - 0.0) / 0.8, 2))).ToArray();
        var colX = new NativeColumn<double>("Wavelength", (double[])x.Clone()) { Designation = ColumnDesignation.X };
        var colY = new NativeColumn<double>("Absorbance", singlePeak) { Designation = ColumnDesignation.Y };
        sheet.AddColumn(colX);
        sheet.AddColumn(colY);

        // Run analysis in session
        var analysisEntry = session.Analyze(sheet, colY, AnalysisOperation.GaussianFit, colX, parameter: 0);
        Assert.NotNull(analysisEntry);
        Assert.False(analysisEntry.IsStale);

        double initialRSquared = analysisEntry.Snapshot.Report.Metrics.First(m => m.Name == "R²").Value;
        Assert.True(initialRSquared > 0.95);

        // Change one raw value in colY
        colY[20] = colY[20] + 5.0; // perturbation
        Assert.True(analysisEntry.IsStale, "Analysis must be flagged as stale after raw data change.");

        // Recalculate downstream
        session.RecalculateAll();
        Assert.False(analysisEntry.IsStale, "Analysis must be up-to-date after recalculation.");

        double updatedRSquared = analysisEntry.Snapshot.Report.Metrics.First(m => m.Name == "R²").Value;
        Assert.NotEqual(initialRSquared, updatedRSquared);

        // -------------------------------------------------------------------------
        // Part 3: Export Structured Reports (Markdown, HTML, PDF)
        // -------------------------------------------------------------------------
        string tempDir = Path.Combine(Path.GetTempPath(), "Plotforge_Phase4_Report_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string mdPath = Path.Combine(tempDir, "SpectrumReport.md");
            string htmlPath = Path.Combine(tempDir, "SpectrumReport.html");
            string pdfPath = Path.Combine(tempDir, "SpectrumReport.pdf");

            session.ExportAnalysis(analysisEntry, mdPath);
            session.ExportAnalysis(analysisEntry, htmlPath);
            session.ExportAnalysis(analysisEntry, pdfPath);

            Assert.True(File.Exists(mdPath) && new FileInfo(mdPath).Length > 0);
            Assert.True(File.Exists(htmlPath) && new FileInfo(htmlPath).Length > 0);
            Assert.True(File.Exists(pdfPath) && new FileInfo(pdfPath).Length > 0);

            string mdContent = File.ReadAllText(mdPath);
            Assert.Contains("Gaussian Fit", mdContent, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("R²", mdContent, StringComparison.OrdinalIgnoreCase);

            string htmlContent = File.ReadAllText(htmlPath);
            Assert.Contains("<html", htmlContent, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }

        // -------------------------------------------------------------------------
        // Part 4: Cryptographic Audit Verification
        // -------------------------------------------------------------------------
        var auditCheck = session.VerifyAuditLog();
        Assert.True(auditCheck.IsValid, "Session audit log chain must be cryptographically valid.");
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "Analyze");
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "RecalculateAll");
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "ExportAnalysis");
    }
}
