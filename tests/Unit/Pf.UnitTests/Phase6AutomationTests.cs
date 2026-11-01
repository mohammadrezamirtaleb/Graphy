using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using Pf.Api;
using Pf.Cli;
using Pf.Com;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using Pf.Plugins.Abstractions;
using Pf.Scripting;
using Xunit;

namespace Pf.UnitTests;

public sealed class Phase6AutomationTests : IDisposable
{
    private readonly string _tempDir;

    public Phase6AutomationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "Pf_Phase6Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Best-effort test cleanup.")]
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
            // Ignore temp folder cleanup errors
        }
        GC.SuppressFinalize(this);
    }

    // ==========================================
    // P6-01: Public API Plot Methods
    // ==========================================

    [Fact]
    public void Api_AddExpandedPlots_AddsSeriesToGraphAndAudits()
    {
        var session = PlotforgeSession.Create("ApiTest");
        var sheet = session.CreateWorksheet("Data");
        var xCol = session.AddNativeColumn(sheet, "X", [1.0, 2.0, 3.0, 4.0, 5.0]);
        var yCol = session.AddNativeColumn(sheet, "Y", [10.0, 20.0, 15.0, 30.0, 25.0]);
        var zCol = session.AddNativeColumn(sheet, "Z", [100.0, 150.0, 200.0, 250.0, 300.0]);

        var matrix = new MatrixData("MatGrid", 4, 4, 0, 3, 0, 3);
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 4; c++)
                matrix[r, c] = r * c;

        var graph = session.CreateGraph("Graph1");

        var hist = session.AddHistogramPlot(graph, yCol, binCount: 5);
        var box = session.AddBoxPlot(graph, yCol, positionX: 2.0);
        var violin = session.AddViolinPlot(graph, yCol, positionX: 3.0);
        var heat = session.AddHeatmapPlot(graph, matrix);
        var contour = session.AddContourPlot(graph, matrix);
        var polar = session.AddPolarPlot(graph, xCol, yCol);
        var s3d = session.AddScatter3DPlot(graph, xCol, yCol, zCol);
        var surf3d = session.AddSurface3DPlot(graph, matrix);

        Assert.Equal(8, graph.Layers[0].Series.Count);
        Assert.NotNull(hist);
        Assert.NotNull(box);
        Assert.NotNull(violin);
        Assert.NotNull(heat);
        Assert.NotNull(contour);
        Assert.NotNull(polar);
        Assert.NotNull(s3d);
        Assert.NotNull(surf3d);

        Assert.True(session.Audit.Entries.Count >= 9);
    }

    // ==========================================
    // P6-02: Script Tokenizer & Completion Provider
    // ==========================================

    [Fact]
    public void ScriptTokenizer_TokenizesScriptIntoCorrectCategories()
    {
        string code = "var sheet = session.CreateWorksheet(\"Test\"); // Create sheet\nint count = 42;";
        var tokens = ScriptTokenizer.Tokenize(code);

        Assert.Contains(tokens, t => t.Type == ScriptTokenType.Keyword && t.Text == "var");
        Assert.Contains(tokens, t => t.Type == ScriptTokenType.Identifier && t.Text == "session");
        Assert.Contains(tokens, t => t.Type == ScriptTokenType.Identifier && t.Text == "CreateWorksheet");
        Assert.Contains(tokens, t => t.Type == ScriptTokenType.StringLiteral && t.Text == "\"Test\"");
        Assert.Contains(tokens, t => t.Type == ScriptTokenType.Comment);
        Assert.Contains(tokens, t => t.Type == ScriptTokenType.NumberLiteral && t.Text == "42");
    }

    [Fact]
    public void ScriptCompletionProvider_ProvidesSessionCompletions()
    {
        string prefix = "session.";
        var completions = ScriptCompletionProvider.GetCompletions(prefix, prefix.Length);

        Assert.NotEmpty(completions);
        Assert.Contains(completions, c => c.Label == "CreateWorksheet");
        Assert.Contains(completions, c => c.Label == "AddLinePlot");
        Assert.Contains(completions, c => c.Label == "ExportGraphToFile");
    }

    // ==========================================
    // P6-03: ScriptEngine and MacroRecorder
    // ==========================================

    [Fact]
    public void ScriptEngine_ExecutesCommandsAndAssignsVariables()
    {
        var session = PlotforgeSession.Create("ScriptTest");
        var engine = new ScriptEngine();

        string script = @"
            var sheet = session.CreateWorksheet(""Measurements"");
            var x = session.AddNativeColumn<double>(sheet, ""Time"", [1.0, 2.0, 3.0]);
            var y = session.AddNativeColumn<double>(sheet, ""Signal"", [10.0, 20.0, 30.0]);
            var graph = session.CreateGraph(""Plot1"");
            session.AddLinePlot(graph, y, x);
            Console.WriteLine(""Done!"");
        ";

        var result = engine.Run(script, session);
        Assert.True(result.Success);
        Assert.Contains("Done!", result.Output, StringComparison.Ordinal);
        Assert.True(engine.Variables.ContainsKey("sheet"));
        Assert.True(engine.Variables.ContainsKey("graph"));
        Assert.Single(session.Project.RootFolder.Items.OfType<GraphModel>());
    }

    [Fact]
    public void MacroRecorder_RecordsActions_ParameterizesLiterals_AndReplays()
    {
        var session1 = PlotforgeSession.Create("Session1");
        var recorder = new MacroRecorder();
        recorder.AttachToSession(session1);

        recorder.StartRecording();
        var sheet = session1.CreateWorksheet("Data1");
        session1.AddNativeColumn(sheet, "Temp", [25.0, 26.0, 27.0]);
        recorder.RecordAction("CustomLog", "Console.WriteLine(\"Data analyzed\");");
        recorder.StopRecording();

        Assert.NotEmpty(recorder.Entries);

        // Parameterize literal
        recorder.ParameterizeLiteral("Data1", "SheetName");
        string script = recorder.GenerateScript();
        Assert.Contains("${SheetName}", script, StringComparison.Ordinal);

        // Save and Load
        string macroFile = Path.Combine(_tempDir, "test.pfmacro");
        recorder.SaveToFile(macroFile);
        Assert.True(File.Exists(macroFile));

        var loadedRecorder = new MacroRecorder();
        loadedRecorder.LoadFromFile(macroFile);
        Assert.Equal(recorder.Entries.Count, loadedRecorder.Entries.Count);
    }

    // ==========================================
    // P6-04 & P6-05: Workflows and Batch Processor
    // ==========================================

    [Fact]
    public void WorkflowPipeline_SerializesToJson_AndExecutesSteps()
    {
        var pipeline = new WorkflowPipeline("AutoAnalysis", "End-to-end import and regression");
        pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.Import, "ImportData") { Options = { ["Delimiter"] = "," } });
        pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.CleanData, "Clean"));
        pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.FitModel, "LinearRegression"));
        pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.CreatePlot, "PlotTrends"));
        pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.ExportReport, "ExportFigures"));

        string json = pipeline.ToJson();
        var reloaded = WorkflowPipeline.FromJson(json);
        Assert.Equal(pipeline.Name, reloaded.Name);
        Assert.Equal(5, reloaded.Steps.Count);

        // Create sample CSV file
        string csvFile = Path.Combine(_tempDir, "sample_data.csv");
        File.WriteAllLines(csvFile, [
            "Time,Value",
            "1,10",
            "2,20",
            "3,31",
            "4,39",
            "5,51"
        ]);

        var session = PlotforgeSession.Create("WorkflowTest");
        string outDir = Path.Combine(_tempDir, "wf_out");
        var res = reloaded.Execute(session, csvFile, outDir);

        Assert.True(res.Success);
        Assert.True(res.Outputs.ContainsKey("Slope"));
        Assert.True(res.Outputs["Slope"] > 9.0);
        Assert.Equal(2, res.ExportedFiles.Count); // PNG + PDF
        Assert.True(File.Exists(res.ExportedFiles[0]));
    }

    [Fact]
    public void BatchProcessor_ProcessesMultipleFiles_WithPerFileErrorIsolation()
    {
        string file1 = Path.Combine(_tempDir, "file1.csv");
        string file2 = Path.Combine(_tempDir, "file2.csv");
        string fileCorrupt = Path.Combine(_tempDir, "corrupt.csv");

        File.WriteAllLines(file1, ["X,Y", "1,2", "2,4", "3,6"]);
        File.WriteAllLines(file2, ["X,Y", "1,3", "2,6", "3,9"]);
        File.WriteAllText(fileCorrupt, ""); // empty corrupt file

        var pipeline = new WorkflowPipeline("BatchPipe");
        pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.Import, "Import"));
        pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.FitModel, "Fit"));

        var processor = new BatchProcessor();
        int eventCount = 0;
        processor.FileProcessed += (s, e) => eventCount++;

        string outDir = Path.Combine(_tempDir, "batch_out");
        var summary = processor.ProcessFiles([file1, fileCorrupt, file2], pipeline, outDir);

        Assert.Equal(3, summary.TotalFiles);
        Assert.Equal(2, summary.SucceededCount);
        Assert.Equal(1, summary.FailedCount);
        Assert.Equal(3, eventCount);
        Assert.True(File.Exists(Path.Combine(outDir, "batch_summary.json")));
    }

    // ==========================================
    // P6-06: CLI pf.exe
    // ==========================================

    [Fact]
    public void Cli_RunScript_And_Convert_WorkHeadlessly()
    {
        // 1. Convert CSV to PFP
        string csvPath = Path.Combine(_tempDir, "input.csv");
        string pfpPath = Path.Combine(_tempDir, "output.pfp");
        File.WriteAllLines(csvPath, ["A,B", "1,2", "3,4"]);

        int convertExit = Program.Main(["convert", csvPath, pfpPath]);
        Assert.Equal(0, convertExit);
        Assert.True(File.Exists(pfpPath));

        // 2. Run Script
        string scriptFile = Path.Combine(_tempDir, "automation.cs");
        File.WriteAllText(scriptFile, @"
            var sheet = session.CreateWorksheet(""AutoSheet"");
            Console.WriteLine(""CLI Automation Finished"");
        ");

        int runExit = Program.Main(["run", scriptFile]);
        Assert.Equal(0, runExit);

        // 3. Version and Help
        Assert.Equal(0, Program.Main(["--version"]));
        Assert.Equal(0, Program.Main(["--help"]));
    }

    // ==========================================
    // P6-07: COM Automation Server
    // ==========================================

    [Fact]
    public void ComApplication_AutomatesSessionWorkbookAndGraph()
    {
        var app = new PlotforgeComApplication();
        Assert.Equal("0.1.0", app.Version);

        var comSession = app.CreateSession("ComAutomationProject");
        Assert.Equal("ComAutomationProject", comSession.ProjectName);

        var ws = comSession.CreateWorksheet("LabData");
        ws.SetCellValue(0, 0, 123.45);
        ws.SetCellValue(1, 0, 678.90);

        Assert.Equal(123.45, ws.GetCellValue(0, 0));
        Assert.Equal(678.90, ws.GetCellValue(1, 0));

        var graph = comSession.CreateGraph("LabGraph");
        string outPng = Path.Combine(_tempDir, "com_out.png");
        graph.ExportImage(outPng, 800, 600);
        Assert.True(File.Exists(outPng));
    }

    // ==========================================
    // P6-09: Reproducibility Exporter
    // ==========================================

    [Fact]
    public void ReproducibilityExporter_ExportsFullBundle_WithScriptDataAndHashes()
    {
        var session = PlotforgeSession.Create("ReproducibleExp");
        var sheet = session.CreateWorksheet("ExperimentData");
        var colX = session.AddNativeColumn(sheet, "Time", [0.0, 1.0, 2.0, 3.0]);
        var colY = session.AddNativeColumn(sheet, "Signal", [10.0, 25.0, 45.0, 80.0]);

        var graph = session.CreateGraph("ResultPlot");
        session.AddLinePlot(graph, colY, colX);

        string bundleDir = Path.Combine(_tempDir, "repro_bundle");
        var manifest = ReproducibilityExporter.ExportBundle(session, bundleDir);

        Assert.NotNull(manifest);
        Assert.Equal("ReproducibleExp", manifest.ProjectName);
        Assert.True(manifest.FileHashes.ContainsKey("run.cs"));
        Assert.True(File.Exists(Path.Combine(bundleDir, "run.cs")));
        Assert.True(File.Exists(Path.Combine(bundleDir, "manifest.json")));
        Assert.True(File.Exists(Path.Combine(bundleDir, "README.md")));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(bundleDir, "data"), "*.csv"));
    }

    // ==========================================
    // P6-10: IPC Bridge Protocol
    // ==========================================

    [Fact]
    public void IpcBridge_SerializesAndDeserializesMessages()
    {
        var msg = new IpcMessage
        {
            Type = IpcMessageType.ExecuteScript,
            Action = "FitModel",
            Payload = "{ \"algorithm\": \"LM\" }"
        };

        string json = IpcBridge.SerializeMessage(msg);
        Assert.Contains("ExecuteScript", json, StringComparison.Ordinal);

        var restored = IpcBridge.DeserializeMessage(json);
        Assert.NotNull(restored);
        Assert.Equal(msg.MessageId, restored.MessageId);
        Assert.Equal(IpcMessageType.ExecuteScript, restored.Type);
        Assert.Equal("FitModel", restored.Action);
    }
}
