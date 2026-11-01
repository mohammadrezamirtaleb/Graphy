using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Pf.Core;

public class Folder : ProjectObject
{
    private readonly List<Folder> _subfolders = [];
    private readonly List<ProjectObject> _items = [];

    public IReadOnlyList<Folder> Subfolders => _subfolders;
    public IReadOnlyList<ProjectObject> Items => _items;

    public Folder(string name) : base(name) { }

    public Folder AddFolder(string name)
    {
        if (_subfolders.Any(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"A subfolder named '{name}' already exists in folder '{Name}'.");
        }

        var folder = new Folder(name);
        folder.SetParent(this);
        _subfolders.Add(folder);
        Touch();
        return folder;
    }

    public void AddItem(ProjectObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (_items.Any(i => string.Equals(i.Name, item.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"An item named '{item.Name}' already exists in folder '{Name}'.");
        }

        item.SetParent(this);
        _items.Add(item);
        Touch();
    }

    public bool RemoveItem(ProjectObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        bool removed = _items.Remove(item);
        if (removed)
        {
            item.SetParent(null);
            Touch();
        }
        return removed;
    }
}

public class Project : ProjectObject
{
    public Folder RootFolder { get; }
    public Dictionary<string, string> Variables { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> Settings { get; } = new(StringComparer.Ordinal);

    public Project(string name = "Untitled") : base(name)
    {
        RootFolder = new Folder("Root");
        RootFolder.SetParent(this);
    }

    public Folder FindOrCreatePath(string folderPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);

        string[] parts = folderPath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        var current = RootFolder;
        foreach (var part in parts)
        {
            var next = current.Subfolders.FirstOrDefault(f => string.Equals(f.Name, part, StringComparison.OrdinalIgnoreCase));
            current = next ?? current.AddFolder(part);
        }
        return current;
    }
}
