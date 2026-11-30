# Numeric batch workflows

WorkflowPipeline and BatchProcessor run saved workflow definitions through the scripting API. A typical definition imports CSV, extracts finite rows, fits a line, creates a graph and exports PNG/PDF.

```csharp
var pipeline = new WorkflowPipeline("Finite-row regression");
pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.Import, "Import")
{
    Options = { ["Delimiter"] = "," }
});
pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.CleanData, "Clean")
{
    Options = { ["Method"] = "DropNonFiniteRows" }
});
pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.FitModel, "Fit")
{
    Options = { ["Model"] = "Linear" }
});
pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.CreatePlot, "Plot"));
pipeline.Steps.Add(new WorkflowStep(WorkflowStepType.ExportReport, "Export"));
var summary = new BatchProcessor().ProcessFiles(files, pipeline, outputDirectory);
```

Use the Pf.Scripting namespace in a .NET client. To inspect one file in a retained session, call pipeline.Execute(session, inputFile, outputDirectory). Definitions serialize through ToJson and FromJson. BatchProcessor creates a separate session for each file and writes batch_summary.json.

The current FitModel operation supports Linear. Unknown models, methods, option names, step types and invalid ordering produce an error before importing data. Empty definitions fail. Import accepts a single-character delimiter. The defaults are comma, DropNonFiniteRows and Linear.

CleanData accepts equally sized numeric double columns. It drops a whole row if any column contains NaN, infinity or a masked observation. It creates a separate workbook, retaining column names, units, comments, plot designations and custom metadata. Raw data stays in the imported worksheet. The output is attached as one undoable API command with an audit entry. The same operation is available as PlotforgeSession.ExtractFiniteRows(source).

FitModel and CreatePlot use the first two columns as X and Y. Plotting displays raw scatter points and a connecting line labeled Connected data. Creating the graph uses one undoable API command. ExportReport writes PNG and PDF for the current graph. Importing or cleaning new data requires creating a new graph before export.

Failures during execution retain earlier completed steps and report an error. File exports already written remain on disk. Check Success and ErrorMessage for a single execution, or each FileResult in a batch summary.
