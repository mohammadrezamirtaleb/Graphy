using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;

namespace Pf.Scripting;

public class ScriptExecutionResult
{
    public bool Success { get; set; }
    public string Output { get; set; } = string.Empty;
    public TimeSpan Duration { get; set; }
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Diagnostics list.")]
    public List<ScriptDiagnostic> Diagnostics { get; } = [];
    public object? ReturnValue { get; set; }
}

/// <summary>
/// Execution engine for Plotforge C# scripts and automation workflows.
/// </summary>
public class ScriptEngine
{
    private readonly Dictionary<string, object> _variables = new(StringComparer.OrdinalIgnoreCase);
    private readonly StringBuilder _outputBuffer = new();

    public IReadOnlyDictionary<string, object> Variables => _variables;

    public void SetVariable(string name, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _variables[name] = value;
    }

    public object? GetVariable(string name)
    {
        return _variables.TryGetValue(name, out var val) ? val : null;
    }

    public void ClearVariables()
    {
        _variables.Clear();
    }

    /// <summary>
    /// Executes a script against the provided PlotforgeSession.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Script engine catches runtime exceptions to output diagnostics.")]
    public ScriptExecutionResult Run(string scriptCode, PlotforgeSession session, IDictionary<string, string>? parameters = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        var sw = Stopwatch.StartNew();
        var result = new ScriptExecutionResult();
        _outputBuffer.Clear();

        if (string.IsNullOrWhiteSpace(scriptCode))
        {
            result.Success = true;
            result.Duration = sw.Elapsed;
            return result;
        }

        // Apply parameters if provided
        string processedCode = scriptCode;
        if (parameters != null)
        {
            foreach (var (k, v) in parameters)
            {
                processedCode = processedCode.Replace($"${{{k}}}", v, StringComparison.Ordinal);
                processedCode = processedCode.Replace($"${k}", v, StringComparison.Ordinal);
                processedCode = processedCode.Replace($"{{{{{k}}}}}", v, StringComparison.Ordinal);
            }
        }

        _variables["session"] = session;
        _variables["api"] = session;

        try
        {
            var lines = processedCode.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            int lineNumber = 0;

            foreach (var rawLine in lines)
            {
                lineNumber++;
                string line = rawLine.Trim();

                if (string.IsNullOrEmpty(line) || line.StartsWith("//", StringComparison.Ordinal))
                {
                    continue; // Skip comments and blank lines
                }

                ExecuteLine(line, session, lineNumber, result);
                if (!result.Success && result.Diagnostics.Any(d => d.Severity == ScriptDiagnosticSeverity.Error))
                {
                    break;
                }
            }

            result.Success = !result.Diagnostics.Any(d => d.Severity == ScriptDiagnosticSeverity.Error);
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Diagnostics.Add(new ScriptDiagnostic(ScriptDiagnosticSeverity.Error, ex.Message, 0, 0, 0));
            _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Exception: {0}", ex.Message));
        }

        sw.Stop();
        result.Duration = sw.Elapsed;
        result.Output = _outputBuffer.ToString();
        return result;
    }

    private void ExecuteLine(string line, PlotforgeSession session, int lineNum, ScriptExecutionResult result)
    {
        // Strip trailing semicolon
        if (line.EndsWith(';'))
        {
            line = line[..^1].Trim();
        }

        // Print/echo statement: Print("...") or Console.WriteLine(...)
        var printMatch = Regex.Match(line, @"^(?:Console\.WriteLine|Print)\s*\((.*)\)$", RegexOptions.IgnoreCase);
        if (printMatch.Success)
        {
            string expr = printMatch.Groups[1].Value.Trim();
            string val = EvaluateStringOrVar(expr);
            _outputBuffer.AppendLine(val);
            return;
        }

        // Variable assignment: var x = ... or x = ...
        var assignMatch = Regex.Match(line, @"^(?:var\s+)?([a-zA-Z_][a-zA-Z0-9_]*)\s*=\s*(.*)$");
        if (assignMatch.Success)
        {
            string varName = assignMatch.Groups[1].Value;
            string rhs = assignMatch.Groups[2].Value.Trim();
            object? val = EvaluateRhs(rhs, session);
            if (val != null)
            {
                _variables[varName] = val;
            }
            return;
        }

        // Direct method call statement on session/api
        if (line.StartsWith("session.", StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith("api.", StringComparison.OrdinalIgnoreCase))
        {
            EvaluateRhs(line, session);
            return;
        }

        // If no match, record diagnostic
        result.Diagnostics.Add(new ScriptDiagnostic(
            ScriptDiagnosticSeverity.Warning,
            $"Unrecognized statement at line {lineNum}: {line}",
            lineNum, 1, line.Length));
    }

    private object? EvaluateRhs(string rhs, PlotforgeSession session)
    {
        // 1. session.CreateWorksheet("SheetName")
        var createWsMatch = Regex.Match(rhs, @"(?:session|api)\.CreateWorksheet\s*\(\s*""([^""]*)""\s*\)", RegexOptions.IgnoreCase);
        if (createWsMatch.Success)
        {
            string name = createWsMatch.Groups[1].Value;
            var ws = session.CreateWorksheet(name);
            _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Created worksheet '{0}'", ws.Name));
            return ws;
        }

        // 2. session.AddWorkbook("Name")
        var addWbMatch = Regex.Match(rhs, @"(?:session|api)\.AddWorkbook\s*\(\s*""([^""]*)""\s*\)", RegexOptions.IgnoreCase);
        if (addWbMatch.Success)
        {
            string name = addWbMatch.Groups[1].Value;
            var wb = session.AddWorkbook(name);
            _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Added workbook '{0}'", wb.Name));
            return wb;
        }

        // 3. session.ImportCsv("path")
        var importCsvMatch = Regex.Match(rhs, @"(?:session|api)\.ImportCsv\s*\(\s*""([^""]*)""\s*\)", RegexOptions.IgnoreCase);
        if (importCsvMatch.Success)
        {
            string path = importCsvMatch.Groups[1].Value;
            var ws = session.ImportCsv(path);
            _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Imported CSV from '{0}' into sheet '{1}'", path, ws.Name));
            return ws;
        }

        // 4. session.AddNativeColumn(sheet, "Name", [1, 2, 3])
        var addColMatch = Regex.Match(rhs, @"(?:session|api)\.AddNativeColumn(?:<double>)?\s*\(\s*([a-zA-Z_][a-zA-Z0-9_]*)\s*,\s*""([^""]*)""\s*,\s*\[([^\]]*)\]\s*\)", RegexOptions.IgnoreCase);
        if (addColMatch.Success)
        {
            string sheetVar = addColMatch.Groups[1].Value;
            string colName = addColMatch.Groups[2].Value;
            string itemsStr = addColMatch.Groups[3].Value;

            if (_variables.TryGetValue(sheetVar, out var sheetObj) && sheetObj is Worksheet ws)
            {
                var nums = itemsStr.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => double.Parse(s.Trim(), CultureInfo.InvariantCulture))
                    .ToArray();

                var col = session.AddNativeColumn(ws, colName, nums);
                _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Added column '{0}' with {1} rows", colName, nums.Length));
                return col;
            }
        }

        // 5. session.CreateGraph("GraphName")
        var createGraphMatch = Regex.Match(rhs, @"(?:session|api)\.CreateGraph\s*\(\s*""([^""]*)""\s*\)", RegexOptions.IgnoreCase);
        if (createGraphMatch.Success)
        {
            string name = createGraphMatch.Groups[1].Value;
            var g = session.CreateGraph(name);
            _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Created graph '{0}'", g.Name));
            return g;
        }

        // 6. session.AddLinePlot(graph, yCol, xCol)
        var addLineMatch = Regex.Match(rhs, @"(?:session|api)\.AddLinePlot\s*\(\s*([a-zA-Z_][a-zA-Z0-9_]*)\s*,\s*([a-zA-Z_][a-zA-Z0-9_]*)(?:\s*,\s*([a-zA-Z_][a-zA-Z0-9_]*))?\s*\)", RegexOptions.IgnoreCase);
        if (addLineMatch.Success)
        {
            string gVar = addLineMatch.Groups[1].Value;
            string yVar = addLineMatch.Groups[2].Value;
            string xVar = addLineMatch.Groups[3].Value;

            if (_variables.TryGetValue(gVar, out var gObj) && gObj is GraphModel graph &&
                _variables.TryGetValue(yVar, out var yObj) && yObj is IColumn yCol)
            {
                IColumn? xCol = null;
                if (!string.IsNullOrEmpty(xVar) && _variables.TryGetValue(xVar, out var xObj) && xObj is IColumn xc)
                {
                    xCol = xc;
                }
                var series = session.AddLinePlot(graph, yCol, xCol);
                _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Added line plot '{0}' to graph '{1}'", series.Name, graph.Name));
                return series;
            }
        }

        // 7. session.AddScatterPlot(graph, yCol, xCol)
        var addScatterMatch = Regex.Match(rhs, @"(?:session|api)\.AddScatterPlot\s*\(\s*([a-zA-Z_][a-zA-Z0-9_]*)\s*,\s*([a-zA-Z_][a-zA-Z0-9_]*)(?:\s*,\s*([a-zA-Z_][a-zA-Z0-9_]*))?\s*\)", RegexOptions.IgnoreCase);
        if (addScatterMatch.Success)
        {
            string gVar = addScatterMatch.Groups[1].Value;
            string yVar = addScatterMatch.Groups[2].Value;
            string xVar = addScatterMatch.Groups[3].Value;

            if (_variables.TryGetValue(gVar, out var gObj) && gObj is GraphModel graph &&
                _variables.TryGetValue(yVar, out var yObj) && yObj is IColumn yCol)
            {
                IColumn? xCol = null;
                if (!string.IsNullOrEmpty(xVar) && _variables.TryGetValue(xVar, out var xObj) && xObj is IColumn xc)
                {
                    xCol = xc;
                }
                var series = session.AddScatterPlot(graph, yCol, xCol);
                _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Added scatter plot '{0}' to graph '{1}'", series.Name, graph.Name));
                return series;
            }
        }

        // 8. session.ExportGraphToFile(graph, "path.png", 800, 600)
        var exportMatch = Regex.Match(rhs, @"(?:session|api)\.ExportGraphToFile\s*\(\s*([a-zA-Z_][a-zA-Z0-9_]*)\s*,\s*""([^""]*)""(?:\s*,\s*([0-9.]+)\s*,\s*([0-9.]+))?\s*\)", RegexOptions.IgnoreCase);
        if (exportMatch.Success)
        {
            string gVar = exportMatch.Groups[1].Value;
            string path = exportMatch.Groups[2].Value;
            float w = 800f, h = 600f;
            if (exportMatch.Groups[3].Success) w = float.Parse(exportMatch.Groups[3].Value, CultureInfo.InvariantCulture);
            if (exportMatch.Groups[4].Success) h = float.Parse(exportMatch.Groups[4].Value, CultureInfo.InvariantCulture);

            if (_variables.TryGetValue(gVar, out var gObj) && gObj is GraphModel graph)
            {
                PlotforgeSession.ExportGraphToFile(graph, path, w, h);
                _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Exported graph '{0}' to '{1}' ({2}x{3})", graph.Name, path, w, h));
                return true;
            }
        }

        // 9. session.Save("path.pfp")
        var saveMatch = Regex.Match(rhs, @"(?:session|api)\.Save\s*\(\s*""([^""]*)""\s*\)", RegexOptions.IgnoreCase);
        if (saveMatch.Success)
        {
            string path = saveMatch.Groups[1].Value;
            session.Save(path);
            _outputBuffer.AppendLine(string.Format(CultureInfo.InvariantCulture, "Saved project to '{0}'", path));
            return true;
        }

        // 10. Simple literals / numbers / string
        if (rhs.StartsWith('"') && rhs.EndsWith('"') && rhs.Length >= 2)
        {
            return rhs[1..^1];
        }

        if (double.TryParse(rhs, NumberStyles.Float, CultureInfo.InvariantCulture, out double num))
        {
            return num;
        }

        // Check if existing variable reference
        if (_variables.TryGetValue(rhs, out var existing))
        {
            return existing;
        }

        return null;
    }

    private string EvaluateStringOrVar(string expr)
    {
        if (expr.StartsWith('"') && expr.EndsWith('"') && expr.Length >= 2)
        {
            return expr[1..^1];
        }
        if (_variables.TryGetValue(expr, out var v))
        {
            return Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;
        }
        return expr;
    }
}
