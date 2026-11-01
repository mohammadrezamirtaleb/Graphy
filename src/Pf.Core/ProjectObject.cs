using System;
using System.Text.RegularExpressions;

namespace Pf.Core;

/// <summary>
/// Base class for all entities in the Plotforge object model.
/// Provides stable GUID identity, hierarchical naming, timestamps, and metadata.
/// </summary>
public abstract partial class ProjectObject
{
    private static readonly Regex InvalidNameRegex = CreateInvalidNameRegex();

    private string _name;

    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set
        {
            ValidateName(value);
            _name = value;
            Touch();
        }
    }

    public string LongName { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; init; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;

    public ProjectObject? Parent { get; private set; }

    public void SetParent(ProjectObject? parent)
    {
        Parent = parent;
        Touch();
    }

    protected ProjectObject(string name)
    {
        ValidateName(name);
        _name = name;
    }

    public void Touch()
    {
        ModifiedUtc = DateTime.UtcNow;
    }

    public static void ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (InvalidNameRegex.IsMatch(name))
        {
            throw new ArgumentException($"Name '{name}' contains forbidden characters (\\, /, :, *, ?, \", <, >, |).", nameof(name));
        }
    }

    [GeneratedRegex(@"[\\/:*?""<>|]")]
    private static partial Regex CreateInvalidNameRegex();
}
