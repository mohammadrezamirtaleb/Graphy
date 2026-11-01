using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using Pf.Api;
using Pf.Core;
using Pf.IO;
using Pf.Plot;
using Pf.Scripting;

namespace Pf.Cli;

public static class Program
{
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "CLI top-level error handling.")]
    public static int Main(string[] args)
    {
        if (args == null || args.Length == 0)
        {
            PrintUsage();
            return 0;
        }

        string command = args[0].ToUpperInvariant();

        try
        {
            return command switch
            {
                "RUN" => ExecuteRun(args.Skip(1).ToArray()),
                "EXPORT" => ExecuteExport(args.Skip(1).ToArray()),
                "BATCH" => ExecuteBatch(args.Skip(1).ToArray()),
                "CONVERT" => ExecuteConvert(args.Skip(1).ToArray()),
                "AUDIT" => ExecuteAudit(args.Skip(1).ToArray()),
                "--VERSION" or "-V" => PrintVersion(),
                "--HELP" or "-H" => PrintUsageAndReturn(),
                _ => HandleUnknownCommand(args[0])
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "[ERROR] {0}", ex.Message));
            return 1;
        }
    }

    private static int PrintVersion()
    {
        Console.WriteLine("Plotforge CLI (pf) v0.1.0 (.NET 10 LTS x64)");
        return 0;
    }

    private static int PrintUsageAndReturn()
    {
        PrintUsage();
        return 0;
    }

    private static int HandleUnknownCommand(string cmd)
    {
        Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "Error: Unknown command '{0}'.", cmd));
        PrintUsage();
        return 1;
    }

    /// <summary>
    /// pf run <script.cs>
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "CLI run execution.")]
    private static int ExecuteRun(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Usage: pf run <script.cs> [key=value ...]");
            return 1;
        }

        string scriptPath = args[0];
        if (!File.Exists(scriptPath))
        {
            Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "Error: Script file '{0}' not found.", scriptPath));
            return 1;
        }

        string scriptCode = File.ReadAllText(scriptPath);
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 1; i < args.Length; i++)
        {
            int eq = args[i].IndexOf('=', StringComparison.Ordinal);
            if (eq > 0)
            {
                string key = args[i][..eq];
                string val = args[i][(eq + 1)..];
                parameters[key] = val;
            }
        }

        var session = PlotforgeSession.Create(Path.GetFileNameWithoutExtension(scriptPath));
        var engine = new ScriptEngine();

        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "Running script '{0}'...", Path.GetFileName(scriptPath)));
        var result = engine.Run(scriptCode, session, parameters);

        if (!string.IsNullOrWhiteSpace(result.Output))
        {
            Console.Write(result.Output);
        }

        if (result.Success)
        {
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "[PASS] Script completed successfully in {0:F2} ms.", result.Duration.TotalMilliseconds));
            return 0;
        }
        else
        {
            foreach (var diag in result.Diagnostics)
            {
                Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "[{0}] Line {1}: {2}", diag.Severity, diag.Line, diag.Message));
            }
            return 1;
        }
    }

    /// <summary>
    /// pf export <project.pfp> <output.png|pdf|svg> [--width 800] [--height 600] [--graph GraphName]
    /// </summary>
    private static int ExecuteExport(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: pf export <project.pfp> <output.png|pdf|svg|html> [--graph <name>] [--width <px>] [--height <px>]");
            return 1;
        }

        string projectPath = args[0];
        string outputPath = args[1];

        if (!File.Exists(projectPath))
        {
            Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "Error: Project file '{0}' not found.", projectPath));
            return 1;
        }

        float width = 1000f, height = 750f;
        string? targetGraph = null;

        for (int i = 2; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--width", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                width = float.Parse(args[++i], CultureInfo.InvariantCulture);
            }
            else if (string.Equals(args[i], "--height", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                height = float.Parse(args[++i], CultureInfo.InvariantCulture);
            }
            else if (string.Equals(args[i], "--graph", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                targetGraph = args[++i];
            }
        }

        var session = PlotforgeSession.Open(projectPath);
        var graphs = session.Project.RootFolder.Items.OfType<GraphModel>().ToList();

        if (graphs.Count == 0)
        {
            Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "Error: Project '{0}' contains no graphs.", projectPath));
            return 1;
        }

        var graph = string.IsNullOrWhiteSpace(targetGraph)
            ? graphs[0]
            : graphs.FirstOrDefault(g => string.Equals(g.Name, targetGraph, StringComparison.OrdinalIgnoreCase));

        if (graph == null)
        {
            Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "Error: Graph '{0}' not found in project.", targetGraph));
            return 1;
        }

        PlotforgeSession.ExportGraphToFile(graph, outputPath, width, height);
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "[PASS] Exported graph '{0}' to '{1}' ({2}x{3}).", graph.Name, outputPath, width, height));
        return 0;
    }

    /// <summary>
    /// pf batch <workflow.json> <files...> --outdir <dir>
    /// </summary>
    private static int ExecuteBatch(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: pf batch <workflow.json> <file1.csv> <file2.csv> ... [--outdir <outputDirectory>]");
            return 1;
        }

        string workflowPath = args[0];
        if (!File.Exists(workflowPath))
        {
            Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "Error: Workflow file '{0}' not found.", workflowPath));
            return 1;
        }

        string workflowJson = File.ReadAllText(workflowPath);
        var pipeline = WorkflowPipeline.FromJson(workflowJson);

        string outputDir = Path.Combine(Directory.GetCurrentDirectory(), "batch_output");
        var files = new List<string>();

        for (int i = 1; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--outdir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                outputDir = args[++i];
            }
            else
            {
                files.Add(args[i]);
            }
        }

        var processor = new BatchProcessor();
        processor.FileProcessed += (s, e) =>
        {
            string status = e.Result.Success ? "PASS" : "FAIL";
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  [{0}] {1} ({2:F1} ms)", status, Path.GetFileName(e.Result.FilePath), e.Result.Duration.TotalMilliseconds));
        };

        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "Starting batch execution of workflow '{0}' over {1} files...", pipeline.Name, files.Count));
        var summary = processor.ProcessFiles(files, pipeline, outputDir);

        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "Batch finished in {0:F2} s: {1} passed, {2} failed.",
            summary.TotalDuration.TotalSeconds, summary.SucceededCount, summary.FailedCount));

        return summary.FailedCount == 0 ? 0 : 1;
    }

    /// <summary>
    /// pf convert <input.csv|xlsx> <output.pfp>
    /// </summary>
    private static int ExecuteConvert(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: pf convert <input.csv|xlsx> <output.pfp>");
            return 1;
        }

        string input = args[0];
        string output = args[1];

        if (!File.Exists(input))
        {
            Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "Error: Input file '{0}' not found.", input));
            return 1;
        }

        var session = PlotforgeSession.Create(Path.GetFileNameWithoutExtension(input));
        string ext = Path.GetExtension(input).ToUpperInvariant();

        if (ext == ".CSV" || ext == ".TSV" || ext == ".TXT")
        {
            session.ImportCsv(input);
        }
        else if (ext == ".XLSX")
        {
            session.ImportExcel(input);
        }
        else
        {
            Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "Error: Unsupported input format '{0}'.", ext));
            return 1;
        }

        session.Save(output);
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "[PASS] Converted '{0}' to project file '{1}'.", Path.GetFileName(input), output));
        return 0;
    }

    /// <summary>
    /// pf audit verify <file.json>
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "CLI audit verification.")]
    private static int ExecuteAudit(string[] args)
    {
        if (args.Length >= 2 && string.Equals(args[0], "verify", StringComparison.OrdinalIgnoreCase))
        {
            string path = args[1];
            if (!File.Exists(path))
            {
                Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "Error: Audit log file not found at '{0}'.", path));
                return 1;
            }

            try
            {
                string json = File.ReadAllText(path);
                var log = AuditLog.FromJson(json);
                var result = log.Verify();

                if (result.IsValid)
                {
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "[PASS] {0}", result.Message));
                    return 0;
                }
                else
                {
                    Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "[FAIL] {0}", result.Message));
                    return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "[ERROR] Failed to verify audit log: {0}", ex.Message));
                return 1;
            }
        }

        Console.Error.WriteLine("Usage: pf audit verify <file.json>");
        return 1;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Plotforge Command-Line Interface (pf)");
        Console.WriteLine("Usage:");
        Console.WriteLine("  pf run <script.cs> [k=v ...]           Run automation script headlessly");
        Console.WriteLine("  pf export <project.pfp> <out.png|pdf>  Export graph to image/vector/html");
        Console.WriteLine("  pf batch <workflow.json> <files...>    Run batch processing pipeline across files");
        Console.WriteLine("  pf convert <input.csv> <output.pfp>    Convert table files directly to Plotforge projects");
        Console.WriteLine("  pf audit verify <file.json>            Verify cryptographic hash chain of an audit log");
        Console.WriteLine("  pf --version                           Show version information");
        Console.WriteLine("  pf --help                              Show this usage reference");
    }
}
