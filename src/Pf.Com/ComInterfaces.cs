using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Pf.Api;
using Pf.Data;
using Pf.Plot;
using Pf.Scripting;

namespace Pf.Com;

[ComVisible(true)]
[Guid("4A1B2C3D-E4F5-6A7B-8C9D-0E1F2A3B4C5D")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
public interface IPlotforgeApplication
{
    string Version { get; }
    bool Visible { get; set; }
    IPlotforgeComSession CreateSession(string projectName);
    IPlotforgeComSession OpenProject(string filePath);
    void Quit();
}

[ComVisible(true)]
[Guid("5B2C3D4E-F5A6-7B8C-9D0E-1F2A3B4C5D6E")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
public interface IPlotforgeComSession
{
    string ProjectName { get; }
    void Save(string filePath);
    IPlotforgeComWorksheet CreateWorksheet(string name);
    IPlotforgeComWorksheet ImportCsv(string filePath);
    IPlotforgeComGraph CreateGraph(string name);
    string RunScript(string scriptCode);
}

[ComVisible(true)]
[Guid("6C3D4E5F-A6B7-8C9D-0E1F-2A3B4C5D6E7F")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
public interface IPlotforgeComWorksheet
{
    string Name { get; set; }
    int RowCount { get; }
    int ColumnCount { get; }
    void SetCellValue(int row, int col, double value);
    double GetCellValue(int row, int col);
}

[ComVisible(true)]
[Guid("7D4E5F6A-B7C8-9D0E-1F2A-3B4C5D6E7F8A")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
public interface IPlotforgeComGraph
{
    string Name { get; set; }
    void ExportImage(string filePath, int width, int height);
}

[ComVisible(true)]
[Guid("A7B9C1D2-3E4F-5A6B-7C8D-9E0F1A2B3C4D")]
[ClassInterface(ClassInterfaceType.None)]
public class PlotforgeComApplication : IPlotforgeApplication
{
    public string Version => "0.1.0";
    public bool Visible { get; set; } = true;

    public IPlotforgeComSession CreateSession(string projectName)
    {
        var session = PlotforgeSession.Create(projectName ?? "Untitled");
        return new PlotforgeComSession(session);
    }

    public IPlotforgeComSession OpenProject(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var session = PlotforgeSession.Open(filePath);
        return new PlotforgeComSession(session);
    }

    public void Quit()
    {
        // COM server shutdown hook
    }
}

[ComVisible(true)]
[Guid("B8C0D2E3-4F5A-6B7C-8D9E-0F1A2B3C4D5E")]
[ClassInterface(ClassInterfaceType.None)]
public class PlotforgeComSession : IPlotforgeComSession
{
    private readonly PlotforgeSession _session;

    public PlotforgeSession InnerSession => _session;
    public string ProjectName => _session.Project.Name;

    public PlotforgeComSession(PlotforgeSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
    }

    public void Save(string filePath)
    {
        _session.Save(filePath);
    }

    public IPlotforgeComWorksheet CreateWorksheet(string name)
    {
        var ws = _session.CreateWorksheet(name ?? "Sheet1");
        return new PlotforgeComWorksheet(ws);
    }

    public IPlotforgeComWorksheet ImportCsv(string filePath)
    {
        var ws = _session.ImportCsv(filePath);
        return new PlotforgeComWorksheet(ws);
    }

    public IPlotforgeComGraph CreateGraph(string name)
    {
        var g = _session.CreateGraph(name ?? "Graph1");
        return new PlotforgeComGraph(g);
    }

    public string RunScript(string scriptCode)
    {
        var engine = new ScriptEngine();
        var result = engine.Run(scriptCode, _session);
        return result.Output;
    }
}

[ComVisible(true)]
[Guid("C9D1E3F4-5A6B-7C8D-9E0F-1A2B3C4D5E6F")]
[ClassInterface(ClassInterfaceType.None)]
public class PlotforgeComWorksheet : IPlotforgeComWorksheet
{
    private readonly Worksheet _worksheet;

    public Worksheet InnerWorksheet => _worksheet;
    public string Name
    {
        get => _worksheet.Name;
        set => _worksheet.Name = value;
    }

    public int RowCount => _worksheet.RowCount;
    public int ColumnCount => _worksheet.ColumnCount;

    public PlotforgeComWorksheet(Worksheet worksheet)
    {
        ArgumentNullException.ThrowIfNull(worksheet);
        _worksheet = worksheet;
    }

    public void SetCellValue(int row, int col, double value)
    {
        if (row < 0 || col < 0) return;
        while (_worksheet.ColumnCount <= col)
        {
            var newCol = new NativeColumn<double>(string.Format(CultureInfo.InvariantCulture, "Col{0}", _worksheet.ColumnCount + 1));
            _worksheet.AddColumn(newCol);
        }

        if (_worksheet.Columns[col] is NativeColumn<double> nc)
        {
            nc[row] = value;
        }
    }

    public double GetCellValue(int row, int col)
    {
        if (row < 0 || col < 0 || col >= _worksheet.ColumnCount) return double.NaN;
        if (_worksheet.Columns[col] is NativeColumn<double> nc)
        {
            if (row < nc.RowCount) return nc[row];
        }
        return double.NaN;
    }
}

[ComVisible(true)]
[Guid("D0E2F4A5-6B7C-8D9E-0F1A-2B3C4D5E6F7A")]
[ClassInterface(ClassInterfaceType.None)]
public class PlotforgeComGraph : IPlotforgeComGraph
{
    private readonly GraphModel _graph;

    public GraphModel InnerGraph => _graph;
    public string Name
    {
        get => _graph.Name;
        set => _graph.Name = value;
    }

    public PlotforgeComGraph(GraphModel graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        _graph = graph;
    }

    public void ExportImage(string filePath, int width, int height)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        PlotforgeSession.ExportGraphToFile(_graph, filePath, width > 0 ? width : 1000, height > 0 ? height : 750);
    }
}
