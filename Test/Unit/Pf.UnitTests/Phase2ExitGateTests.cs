using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.IO;
using Pf.Plot;
using Pf.Render;
using Xunit;

namespace Pf.UnitTests;

public class Phase2ExitGateTests
{
    [Fact]
    public void SampleProjects_GenerateExpectedStructuresAndGraphs()
    {
        // 1. Spectroscopy
        var specProj = SampleProjects.CreateSpectroscopySample();
        Assert.NotNull(specProj);
        Assert.Single(specProj.RootFolder.Items.OfType<Workbook>());
        Assert.Single(specProj.RootFolder.Items.OfType<GraphModel>());
        var specGraph = specProj.RootFolder.Items.OfType<GraphModel>().First();
        Assert.Single(specGraph.Series);
        Assert.Equal("Absorbance", specGraph.Series[0].Name);

        // 2. Sensor Kinetics
        var sensorProj = SampleProjects.CreateSensorKineticsSample();
        Assert.NotNull(sensorProj);
        var sensorGraph = sensorProj.RootFolder.Items.OfType<GraphModel>().First();
        Assert.Single(sensorGraph.Series);
        Assert.Equal("Voltage (V)", sensorGraph.Series[0].Name);

        // 3. Dose Response
        var doseProj = SampleProjects.CreateDoseResponseSample();
        Assert.NotNull(doseProj);
        var doseGraph = doseProj.RootFolder.Items.OfType<GraphModel>().First();
        Assert.Single(doseGraph.Series);
        Assert.IsType<LineAndSymbolSeries>(doseGraph.Series[0]);
    }

    [Fact]
    public void Session_LoadSampleProjects_AuditLogged()
    {
        var session = new PlotforgeSession();
        var proj = session.LoadSampleProject(SampleProjectType.Spectroscopy);
        Assert.NotNull(proj);
        Assert.Equal("Spectroscopy_Sample", session.Project.Name);

        var verify = session.VerifyAuditLog();
        Assert.True(verify.IsValid);
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "LoadSampleProject");
    }

    [Fact]
    public void Phase2_UsabilityExitGate_FullRecordedScenario()
    {
        // Phase 2 Exit Gate:
        // "new user imports a messy CSV, drags two columns, edits data, sees live update,
        //  exports vector PDF in < 2 min with no docs. Run a recorded usability script."
        var totalStopwatch = Stopwatch.StartNew();

        var session = new PlotforgeSession("Phase2_ExitGate_Test");

        // Step 1: Messy CSV (German decimal comma, commented headers, units in brackets, mixed formatting)
        string messyCsv =
            "# Instrument: SpectroMax 4000\n" +
            "# Operator: LabTech\n" +
            "# Date: 2026-11-01\n" +
            "\n" + // blank line
            "Wavelength [nm];Absorbance [a.u.]\n" +
            "400,0;0,052\n" +
            "450,0;0,128\n" +
            "500,0;0,845\n" +
            "550,0;0,912\n" +
            "600,0;0,430\n" +
            "650,0;0,115\n" +
            "700,0;0,048\n";

        var profile = CsvDetector.AutoDetect(messyCsv);

        Assert.Equal(';', profile.Delimiter);
        Assert.Equal(',', profile.DecimalSeparator);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(messyCsv));
        var sheet = CsvImporter.ImportFromStream(stream, "Messy_Run", profile);

        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal("Wavelength", sheet.Columns[0].Name);
        Assert.Equal("nm", sheet.Columns[0].Units);
        Assert.Equal("Absorbance", sheet.Columns[1].Name);
        Assert.Equal("a.u.", sheet.Columns[1].Units);

        var workbook = new Workbook("LabRun");
        workbook.AddSheet(sheet);
        session.Project.RootFolder.AddItem(workbook);

        // Step 2: Auto Plot (Smart Plot recommendation based on data monotonicity)
        var suggestions = PlotforgeSession.SuggestPlots(sheet.Columns);
        Assert.NotEmpty(suggestions);
        var bestSuggestion = suggestions[0];
        Assert.Equal(SuggestedPlotType.Line, bestSuggestion.PlotType);

        var graph = session.ApplyPlotSuggestion(bestSuggestion, graphName: "Messy CSV Absorption");
        Assert.Single(graph.Series);

        // Initial scene build
        var initialScene = graph.BuildScene(800, 600);
        Assert.NotNull(initialScene);

        // Step 3: Edit data cell and verify live graph update < 100 ms
        var waveCol = (NativeColumn<double>)sheet.Columns[0];
        var absCol = (NativeColumn<double>)sheet.Columns[1];

        var updateStopwatch = Stopwatch.StartNew();

        // User edits cell row 3 (Peak absorbance from 0.912 to 1.450)
        var editCmd = new SetCellValueCommand<double>(absCol, 3, 1.450);
        session.Commands.Execute(editCmd);

        // Build updated scene
        var updatedScene = graph.BuildScene(800, 600);
        updateStopwatch.Stop();

        Assert.NotNull(updatedScene);
        // Acceptance budget: cell edit updates graph < 100 ms
        Assert.True(updateStopwatch.ElapsedMilliseconds < 100, $"Update took {updateStopwatch.ElapsedMilliseconds} ms, expected < 100 ms");

        // Step 4: Export vector PDF and SVG
        var exportStopwatch = Stopwatch.StartNew();

        byte[] pdfBytes = PlotforgeSession.RenderGraphToPdf(graph, 800, 600);
        string svgText = PlotforgeSession.RenderGraphToSvg(graph, 800, 600);
        byte[] pngBytes = PlotforgeSession.RenderGraphToPng(graph, 800, 600, scale: 2f);

        exportStopwatch.Stop();

        Assert.NotNull(pdfBytes);
        Assert.True(pdfBytes.Length > 100);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes.AsSpan(0, 5)));

        Assert.NotNull(svgText);
        Assert.Contains("<svg", svgText, StringComparison.OrdinalIgnoreCase);

        Assert.NotNull(pngBytes);
        Assert.Equal(0x89, pngBytes[0]); // PNG magic byte

        Assert.True(exportStopwatch.ElapsedMilliseconds < 5000, $"Export took {exportStopwatch.ElapsedMilliseconds} ms, expected < 5000 ms");

        // Step 5: Repeat Last Action test on another column
        var absCol2 = new NativeColumn<double>("Absorbance_2", 7);
        sheet.AddColumn(absCol2);
        var repeatedCmd = session.RepeatLastAction((absCol2, 3));
        Assert.NotNull(repeatedCmd);
        Assert.Equal(1.450, absCol2[3]);

        // Step 6: Verify total scenario time & audit log integrity
        totalStopwatch.Stop();
        // Complete workflow executed in well under 2 minutes (typically < 500 ms)
        Assert.True(totalStopwatch.ElapsedMilliseconds < 120_000, $"Total workflow took {totalStopwatch.ElapsedMilliseconds} ms");

        var auditVerification = session.VerifyAuditLog();
        Assert.True(auditVerification.IsValid, $"Audit verification failed: {auditVerification.Message}");
        Assert.True(session.Audit.Count >= 3);
    }
}
