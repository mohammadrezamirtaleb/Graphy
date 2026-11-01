using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Pf.Api;

namespace Pf.Scripting;

public class BatchFileResult
{
    public string FilePath { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public TimeSpan Duration { get; set; }
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Mutable result items.")]
    public List<string> GeneratedFiles { get; } = [];
}

public class BatchSummary
{
    public int TotalFiles { get; set; }
    public int SucceededCount { get; set; }
    public int FailedCount { get; set; }
    public TimeSpan TotalDuration { get; set; }
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Mutable result items.")]
    public List<BatchFileResult> FileResults { get; } = [];
    public string OutputDirectory { get; set; } = string.Empty;
}

public class BatchFileEventArgs : EventArgs
{
    public BatchFileResult Result { get; }

    public BatchFileEventArgs(BatchFileResult result)
    {
        Result = result;
    }
}

/// <summary>
/// Batch processor executing workflows or scripts across collections of data files with error isolation.
/// </summary>
public class BatchProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public event EventHandler<BatchFileEventArgs>? FileProcessed;

    /// <summary>
    /// Processes a collection of files using a workflow pipeline with complete error isolation.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Batch processing requires complete per-file error isolation.")]
    public BatchSummary ProcessFiles(
        IEnumerable<string> filePaths,
        WorkflowPipeline pipeline,
        string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(filePaths);
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);

        Directory.CreateDirectory(outputDirectory);
        var totalSw = Stopwatch.StartNew();

        var summary = new BatchSummary
        {
            OutputDirectory = outputDirectory
        };

        foreach (var file in filePaths)
        {
            summary.TotalFiles++;
            var fileSw = Stopwatch.StartNew();

            var fileResult = new BatchFileResult
            {
                FilePath = file
            };

            try
            {
                // Each file gets an isolated session
                var session = PlotforgeSession.Create("Batch_" + Path.GetFileNameWithoutExtension(file));
                var wfResult = pipeline.Execute(session, file, outputDirectory);

                fileSw.Stop();
                fileResult.Duration = fileSw.Elapsed;
                fileResult.Success = wfResult.Success;
                fileResult.ErrorMessage = wfResult.ErrorMessage;
                fileResult.GeneratedFiles.AddRange(wfResult.ExportedFiles);

                if (wfResult.Success)
                {
                    summary.SucceededCount++;
                }
                else
                {
                    summary.FailedCount++;
                }
            }
            catch (Exception ex)
            {
                fileSw.Stop();
                fileResult.Duration = fileSw.Elapsed;
                fileResult.Success = false;
                fileResult.ErrorMessage = ex.Message;
                summary.FailedCount++;
            }

            summary.FileResults.Add(fileResult);
            FileProcessed?.Invoke(this, new BatchFileEventArgs(fileResult));
        }

        totalSw.Stop();
        summary.TotalDuration = totalSw.Elapsed;

        // Write batch summary log to output directory
        string summaryPath = Path.Combine(outputDirectory, "batch_summary.json");
        string json = JsonSerializer.Serialize(summary, JsonOptions);
        File.WriteAllText(summaryPath, json);

        return summary;
    }
}
