using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Pf.Core;
using Pf.Data;
using Pf.Plot;

namespace Pf.App.ViewModels;

public class ProjectNodeViewModel : INotifyPropertyChanged
{
    private string _name;
    private bool _isExpanded = true;
    private bool _isSelected;

    public string Name
    {
        get => _name;
        set
        {
            if (_name != value)
            {
                _name = value;
                OnPropertyChanged();
            }
        }
    }

    public string NodeType { get; }
    public ProjectObject Model { get; }
    public ObservableCollection<ProjectNodeViewModel> Children { get; } = [];

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded != value)
            {
                _isExpanded = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public ProjectNodeViewModel(ProjectObject model, string nodeType)
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        _name = model.Name;
        NodeType = nodeType;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class ProjectNodeEventArgs : EventArgs
{
    public ProjectNodeViewModel? Node { get; }
    public ProjectNodeEventArgs(ProjectNodeViewModel? node) => Node = node;
}

public class ProjectExplorerViewModel : INotifyPropertyChanged
{
    private Project? _currentProject;
    private ProjectNodeViewModel? _selectedNode;

    public ObservableCollection<ProjectNodeViewModel> RootNodes { get; } = [];

    public ProjectNodeViewModel? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (_selectedNode != value)
            {
                _selectedNode = value;
                OnPropertyChanged();
                NodeSelected?.Invoke(this, new ProjectNodeEventArgs(value));
            }
        }
    }

    public event EventHandler<ProjectNodeEventArgs>? NodeSelected;

    public void LoadProject(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        _currentProject = project;
        RootNodes.Clear();

        var projectNode = new ProjectNodeViewModel(project, "Project");
        PopulateFolder(projectNode, project.RootFolder);
        RootNodes.Add(projectNode);
    }

    private static void PopulateFolder(ProjectNodeViewModel parentNode, Folder folder)
    {
        foreach (var subfolder in folder.Subfolders)
        {
            var folderNode = new ProjectNodeViewModel(subfolder, "Folder");
            PopulateFolder(folderNode, subfolder);
            parentNode.Children.Add(folderNode);
        }

        foreach (var item in folder.Items)
        {
            if (item is Workbook wb)
            {
                var wbNode = new ProjectNodeViewModel(wb, "Workbook");
                foreach (var sheet in wb.Sheets)
                {
                    var sheetNode = new ProjectNodeViewModel(sheet, "Worksheet");
                    foreach (var col in sheet.Columns)
                    {
                        sheetNode.Children.Add(new ProjectNodeViewModel(col, $"Column ({col.DataType})"));
                    }
                    wbNode.Children.Add(sheetNode);
                }
                parentNode.Children.Add(wbNode);
            }
            else if (item is GraphModel graph)
                parentNode.Children.Add(new ProjectNodeViewModel(graph, "Graph"));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
