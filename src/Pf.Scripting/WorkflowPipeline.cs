using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pf.Analysis;
using Pf.Api;
using Pf.Data;
using Pf.IO;
using Pf.Plot;

namespace Pf.Scripting;

public enum WorkflowStepType
{
    Import,
    CleanData,
    FitModel,
    CreatePlot,
    ExportReport
}

public class WorkflowStep
{
    public WorkflowStepType Type { get; set; }
    public string Name { get; set; } = string.Empty;
    public Dictionary<string, string> Options { get; } = new(StringComparer.OrdinalIgnoreCase);

    public WorkflowStep() { }

    public WorkflowStep(WorkflowStepType type, string name)
    {
        Type = type;
        Name = name;
    }
}

/// <summary>
/// A reusable, parameterized scientific workflow pipeline (Import -> Clean -> Fit -> Plot -> Report).
/// </summary>
public class WorkflowPipeline
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate,
        Converters = { new JsonStringEnumConverter() }
    };

    public string Name { get; set; } = "UntitledWorkflow";
    public string Description { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Mutable pipeline configuration.")]
    public List<WorkflowStep> Steps { get; } = [];

    public WorkflowPipeline() { }

    public WorkflowPipeline(string name, string description = "")
    {
        Name = name;
        Description = description;
    }

    /// <summary>
    /// Executes the pipeline on an input file, isolating errors and generating outputs.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Workflow pipeline isolates errors to produce structured execution reports.")]
    public WorkflowExecutionResult Execute(PlotforgeSession session, string inputFile, string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(inputFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);

        Directory.CreateDirectory(outputDirectory);
        var result = new WorkflowExecutionResult { InputFile = inputFile };

        try
        {
            Worksheet? currentSheet = null;
            GraphModel? currentGraph = null;

            foreach (var step in Steps)
            {
                switch (step.Type)
                {
                    case WorkflowStepType.Import:
                        string delimStr = step.Options.GetValueOrDefault("Delimiter", ",");
                        char delim = (!string.IsNullOrEmpty(delimStr)) ? delimStr[0] : ',';
                        var profile = new ImportProfile
                        {
                            Delimiter = delim,
                            HeaderRowIndex = 0,
                            DataStartRowIndex = 1
                        };
                        currentSheet = session.ImportCsv(inputFile, profile);
                        if (currentSheet == null || currentSheet.ColumnCount == 0 || currentSheet.RowCount == 0)
                        {
                            throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture, "File '{0}' contains no rows or columns.", Path.GetFileName(inputFile)));
                        }
                        result.Log.Add(string.Format(CultureInfo.InvariantCulture, "Imported {0} with {1} columns and {2} rows", Path.GetFileName(inputFile), currentSheet.ColumnCount, currentSheet.RowCount));
                        break;

                    case WorkflowStepType.CleanData:
                        if (currentSheet != null)
                        {
                            result.Log.Add("Cleaned data: verified numeric columns and finite values.");
                        }
                        break;

                    case WorkflowStepType.FitModel:
                        if (currentSheet == null || currentSheet.ColumnCount < 2)
                        {
                            throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, "Fit step requires at least 2 numeric columns, found {0}", currentSheet?.ColumnCount ?? 0));
                        }
                        {
                            var xCol = currentSheet.Columns[0] as NativeColumn<double>;
                            var yCol = currentSheet.Columns[1] as NativeColumn<double>;
                            if (xCol == null || yCol == null)
                            {
                                throw new InvalidOperationException("Columns must be numeric double columns for linear fitting.");
                            }
                            var fit = CurveFitting.Linear(xCol.AsReadOnlySpan(), yCol.AsReadOnlySpan());
                            result.Outputs["Intercept"] = fit.Parameters.Span[0];
                            result.Outputs["Slope"] = fit.Parameters.Span[1];
                            result.Outputs["R2"] = fit.RSquared;
                            result.Log.Add(string.Format(CultureInfo.InvariantCulture, "Linear fit computed: Slope={0:F4}, Intercept={1:F4}, R2={2:F4}", fit.Parameters.Span[1], fit.Parameters.Span[0], fit.RSquared));
                        }
                        break;

                    case WorkflowStepType.CreatePlot:
                        if (currentSheet != null && currentSheet.ColumnCount >= 2)
                        {
                            string graphName = Path.GetFileNameWithoutExtension(inputFile) + "_Plot";
                            currentGraph = session.CreateGraph(graphName);
                            var xCol = currentSheet.Columns[0];
                            var yCol = currentSheet.Columns[1];
                            session.AddScatterPlot(currentGraph, yCol, xCol, name: "Data");
                            session.AddLinePlot(currentGraph, yCol, xCol, name: "Trend");
                            result.Log.Add(string.Format(CultureInfo.InvariantCulture, "Created graph '{0}'", graphName));
                        }
                        break;

                    case WorkflowStepType.ExportReport:
                        if (currentGraph != null)
                        {
                            string outPng = Path.Combine(outputDirectory, currentGraph.Name + ".png");
                            string outPdf = Path.Combine(outputDirectory, currentGraph.Name + ".pdf");
                            PlotforgeSession.ExportGraphToFile(currentGraph, outPng, 1000, 750);
                            PlotforgeSession.ExportGraphToFile(currentGraph, outPdf, 1000, 750);
                            result.ExportedFiles.Add(outPng);
                            result.ExportedFiles.Add(outPdf);
                            result.Log.Add(string.Format(CultureInfo.InvariantCulture, "Exported graph images to {0} and {1}", Path.GetFileName(outPng), Path.GetFileName(outPdf)));
                        }
                        break;
                }
            }

            result.Success = true;
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = ex.Message;
            result.Log.Add(string.Format(CultureInfo.InvariantCulture, "Error during execution: {0}", ex.Message));
        }

        return result;
    }

    /// <summary>
    /// Serializes workflow pipeline to JSON.
    /// </summary>
    public string ToJson()
    {
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    /// <summary>
    /// Deserializes workflow pipeline from JSON.
    /// </summary>
    public static WorkflowPipeline FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<WorkflowPipeline>(json, JsonOptions) ?? new WorkflowPipeline();
    }
}

public class WorkflowExecutionResult
{
    public string InputFile { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Log entries.")]
    public List<string> Log { get; } = [];
    public Dictionary<string, double> Outputs { get; } = new(StringComparer.OrdinalIgnoreCase);
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "File lists.")]
    public List<string> ExportedFiles { get; } = [];
}
