using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Pf.Core;
using Pf.Data;

namespace Pf.App.ViewModels;

public class PropertyItemViewModel : INotifyPropertyChanged
{
    public string Category { get; }
    public string Name { get; }
    public string Value { get; set; }
    public bool IsReadOnly { get; }

    public PropertyItemViewModel(string category, string name, string value, bool isReadOnly = false)
    {
        Category = category;
        Name = name;
        Value = value;
        IsReadOnly = isReadOnly;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class PropertiesViewModel : INotifyPropertyChanged
{
    private string _targetObjectName = "None";

    public string TargetObjectName
    {
        get => _targetObjectName;
        set
        {
            if (_targetObjectName != value)
            {
                _targetObjectName = value;
                OnPropertyChanged();
            }
        }
    }

    public ObservableCollection<PropertyItemViewModel> Properties { get; } = [];

    public void InspectObject(ProjectObject? obj)
    {
        Properties.Clear();

        if (obj == null)
        {
            TargetObjectName = "None";
            return;
        }

        TargetObjectName = $"{obj.GetType().Name}: {obj.Name}";

        Properties.Add(new PropertyItemViewModel("Identity", "Name", obj.Name));
        Properties.Add(new PropertyItemViewModel("Identity", "Id", obj.Id.ToString()));
        Properties.Add(new PropertyItemViewModel("Metadata", "Comments", obj.Comments));
        Properties.Add(new PropertyItemViewModel("Timestamps", "Created (UTC)", obj.CreatedUtc.ToString("u", System.Globalization.CultureInfo.InvariantCulture), isReadOnly: true));
        Properties.Add(new PropertyItemViewModel("Timestamps", "Modified (UTC)", obj.ModifiedUtc.ToString("u", System.Globalization.CultureInfo.InvariantCulture), isReadOnly: true));

        if (obj is ColumnBase col)
        {
            Properties.Add(new PropertyItemViewModel("Column", "Data Type", col.DataType.ToString(), isReadOnly: true));
            Properties.Add(new PropertyItemViewModel("Column", "Designation", col.Designation.ToString()));
            Properties.Add(new PropertyItemViewModel("Column", "Units", col.Units));
            Properties.Add(new PropertyItemViewModel("Column", "Long Name", col.LongName));
            Properties.Add(new PropertyItemViewModel("Column", "Row Count", col.RowCount.ToString(System.Globalization.CultureInfo.InvariantCulture), isReadOnly: true));
        }
        else if (obj is Worksheet sheet)
        {
            Properties.Add(new PropertyItemViewModel("Worksheet", "Columns", sheet.ColumnCount.ToString(System.Globalization.CultureInfo.InvariantCulture), isReadOnly: true));
            Properties.Add(new PropertyItemViewModel("Worksheet", "Rows", sheet.RowCount.ToString(System.Globalization.CultureInfo.InvariantCulture), isReadOnly: true));
        }
        else if (obj is Workbook wb)
        {
            Properties.Add(new PropertyItemViewModel("Workbook", "Sheets", wb.Sheets.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), isReadOnly: true));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
