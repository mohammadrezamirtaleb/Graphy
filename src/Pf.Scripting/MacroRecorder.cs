using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Pf.Api;
using Pf.Core;
using Pf.Data;

namespace Pf.Scripting;

public class MacroEntry
{
    public string Action { get; set; } = string.Empty;
    public string ScriptLine { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public Dictionary<string, string> Parameters { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Records user operations and API commands into an editable, parameterizable, replayable script.
/// </summary>
public class MacroRecorder
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly List<MacroEntry> _entries = [];
    private bool _isRecording;

    public bool IsRecording => _isRecording;
    public IReadOnlyList<MacroEntry> Entries => _entries;

    public event EventHandler? RecordingChanged;

    public void StartRecording()
    {
        _entries.Clear();
        _isRecording = true;
        RecordingChanged?.Invoke(this, EventArgs.Empty);
    }

    public void StopRecording()
    {
        _isRecording = false;
        RecordingChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RecordAction(string actionName, string scriptCode, Dictionary<string, string>? parameters = null)
    {
        if (!_isRecording) return;

        var entry = new MacroEntry
        {
            Action = actionName,
            ScriptLine = scriptCode,
            Timestamp = DateTime.UtcNow
        };

        if (parameters != null)
        {
            foreach (var (k, v) in parameters)
            {
                entry.Parameters[k] = v;
            }
        }

        _entries.Add(entry);
    }

    /// <summary>
    /// Attaches to a PlotforgeSession's CommandManager to record state changes automatically.
    /// </summary>
    public void AttachToSession(PlotforgeSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        session.Commands.CommandExecuted += (s, e) =>
        {
            if (!_isRecording) return;
            string script = e.Command.ToScript();
            if (!string.IsNullOrWhiteSpace(script))
            {
                RecordAction(e.Command.GetType().Name, script);
            }
        };
    }

    /// <summary>
    /// Generates parameterized C# script code from the recorded entries.
    /// </summary>
    public string GenerateScript(bool includeHeader = true)
    {
        var sb = new StringBuilder();
        if (includeHeader)
        {
            sb.AppendLine("// Plotforge Automated Macro Script");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "// Generated at: {0:yyyy-MM-dd HH:mm:ss} UTC", DateTime.UtcNow));
            sb.AppendLine("// Compatible with Pf.Api.PlotforgeSession");
            sb.AppendLine();
        }

        foreach (var entry in _entries)
        {
            sb.AppendLine(entry.ScriptLine);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Parameterizes hardcoded literal occurrences (e.g. replacing a file path with '${InputPath}').
    /// </summary>
    public void ParameterizeLiteral(string literalValue, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(literalValue);
        ArgumentException.ThrowIfNullOrWhiteSpace(parameterName);

        string paramPlaceholder = string.Format(CultureInfo.InvariantCulture, "${{{0}}}", parameterName);

        foreach (var entry in _entries)
        {
            if (entry.ScriptLine.Contains(literalValue, StringComparison.Ordinal))
            {
                entry.ScriptLine = entry.ScriptLine.Replace(literalValue, paramPlaceholder, StringComparison.Ordinal);
                entry.Parameters[parameterName] = literalValue;
            }
        }
    }

    /// <summary>
    /// Saves the recorded macro to a .pfmacro JSON file.
    /// </summary>
    public void SaveToFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var json = JsonSerializer.Serialize(_entries, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    /// <summary>
    /// Loads macro entries from a .pfmacro JSON file.
    /// </summary>
    public void LoadFromFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath)) throw new FileNotFoundException("Macro file not found", filePath);

        string json = File.ReadAllText(filePath);
        var entries = JsonSerializer.Deserialize<List<MacroEntry>>(json, JsonOptions);
        if (entries != null)
        {
            _entries.Clear();
            _entries.AddRange(entries);
        }
    }

    /// <summary>
    /// Replays the macro on the specified session using ScriptEngine.
    /// </summary>
    public ScriptExecutionResult Replay(PlotforgeSession targetSession, IDictionary<string, string>? parameters = null)
    {
        ArgumentNullException.ThrowIfNull(targetSession);

        var engine = new ScriptEngine();
        string scriptCode = GenerateScript(includeHeader: false);
        return engine.Run(scriptCode, targetSession, parameters);
    }
}
