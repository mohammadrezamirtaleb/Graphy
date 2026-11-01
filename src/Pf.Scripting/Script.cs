using System;
using System.Collections.Generic;

namespace Pf.Scripting;

public enum ScriptDiagnosticSeverity
{
    Info,
    Warning,
    Error
}

/// <summary>
/// Represents a compiler or linter diagnostic within a script.
/// </summary>
public record ScriptDiagnostic(
    ScriptDiagnosticSeverity Severity,
    string Message,
    int Line,
    int Column,
    int Length);

/// <summary>
/// Storable and reusable script object with metadata, code, parameters, and history.
/// </summary>
public class Script
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "UntitledScript";
    public string Description { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastExecutedAt { get; set; }
    public Dictionary<string, string> Parameters { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Script() { }

    public Script(string name, string code, string description = "")
    {
        Name = name;
        Code = code;
        Description = description;
    }
}
