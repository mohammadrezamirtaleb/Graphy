using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Pf.Core;
using Pf.Data;
using Pf.Expr;
using Pf.IO;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;

namespace Pf.Api;

public enum SampleProjectType
{
    Spectroscopy,
    SensorKinetics,
    DoseResponse
}

public sealed partial class PlotforgeSession
{
    partial void OnProjectAttached();
    public Project Project { get; private set; }
    public CommandManager Commands { get; } = new();
    public AuditLog Audit { get; } = new();

    public PlotforgeSession(string projectName = "Untitled")
    {
        Project = new Project(projectName);
        Audit.Append(Environment.UserName, "ProjectCreated", $"Session created for '{projectName}'", "GENESIS");
    }

    /// <summary>Creates a worksheet in a new workbook through the command stream.</summary>
    public Worksheet CreateWorksheet(string name = "Sheet1")
    {
        var sheet = new Worksheet(name);
        var wb = new Workbook(name);
        foreach (var initialSheet in wb.Sheets.ToArray()) wb.RemoveSheet(initialSheet);
        wb.AddSheet(sheet);
        Commands.Execute(new AttachWorkbookCommand(Project.RootFolder, wb));
        Audit.Append(Environment.UserName, "CreateWorksheet", $"CreateWorksheet('{name}')", "");
        return sheet;
    }

    /// <summary>Attaches to a project, optionally sharing the desktop command and audit streams.</summary>
    public PlotforgeSession(Project existingProject, CommandManager? commands = null, AuditLog? audit = null)
    {
        ArgumentNullException.ThrowIfNull(existingProject);
        Project = existingProject;
        Commands = commands ?? new CommandManager();
        Audit = audit ?? new AuditLog();
        OnProjectAttached();
        if (audit == null) Audit.Append(Environment.UserName, "ProjectLoaded", $"Session attached to '{existingProject.Name}'", "ATTACH");
    }

    public static PlotforgeSession Create(string projectName = "Untitled") => new(projectName);

    public static PlotforgeSession Open(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var project = ProjectStorage.Load(filePath);
        return new PlotforgeSession(project);
    }

    public void Save(string filePath, bool folderMode = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ProjectStorage.Save(Project, filePath, folderMode);
        Audit.Append(Environment.UserName, "ProjectSaved", $"Saved to '{filePath}' (folderMode={folderMode})", StateHasher.ComputeWorksheetHash(GetFirstSheetSafe()));
    }

    public Workbook AddWorkbook(string name, string? folderPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var folder = string.IsNullOrWhiteSpace(folderPath)
            ? Project.RootFolder
            : Project.FindOrCreatePath(folderPath);

        var wb = new Workbook(name);
        folder.AddItem(wb);
        Audit.Append(Environment.UserName, "AddWorkbook", $"Workbook '{name}' added to '{folder.Name}'", "");
        return wb;
    }

    public NativeColumn<T> AddNativeColumn<T>(Worksheet sheet, string name, T[] data) where T : struct
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(data);

        var col = new NativeColumn<T>(name, data);
        var cmd = new AddColumnCommand(sheet, col);
        Commands.Execute(cmd);

        Audit.Append(Environment.UserName, "AddColumn", cmd.ToScript(), StateHasher.ComputeWorksheetHash(sheet));
        return col;
    }

    public MirrorColumn<T> AddMirrorColumn<T>(Worksheet targetSheet, string name, NativeColumn<T> sourceColumn) where T : struct
    {
        ArgumentNullException.ThrowIfNull(targetSheet);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(sourceColumn);

        var mirror = new MirrorColumn<T>(name, sourceColumn);
        var cmd = new AddColumnCommand(targetSheet, mirror);
        Commands.Execute(cmd);

        Audit.Append(Environment.UserName, "AddMirrorColumn", cmd.ToScript(), StateHasher.ComputeWorksheetHash(targetSheet));
        return mirror;
    }

    public void SetCellValue<T>(NativeColumn<T> column, int row, T value) where T : struct, IEquatable<T>
    {
        ArgumentNullException.ThrowIfNull(column);
        if (column.Parent is not Worksheet owner || !EnumerateWorksheets(Project.RootFolder).Contains(owner))
            throw new ArgumentException("The edited column must belong to this project.", nameof(column));
        var cmd = new SetCellValueCommand<T>(column, row, value);
        Commands.Execute(cmd);

        string sheetHash = column.Parent is Worksheet sheet ? StateHasher.ComputeWorksheetHash(sheet) : "";
        Audit.Append(Environment.UserName, "EditCell", cmd.ToScript(), sheetHash);
    }

    public void SetRowMask(ColumnBase column, int row, bool masked)
    {
        ArgumentNullException.ThrowIfNull(column);
        var cmd = new SetColumnMaskCommand(column, row, masked);
        Commands.Execute(cmd);

        string sheetHash = column.Parent is Worksheet sheet ? StateHasher.ComputeWorksheetHash(sheet) : "";
        Audit.Append(Environment.UserName, "SetMask", cmd.ToScript(), sheetHash);
    }

    public bool Undo()
    {
        if (Commands.CanUndo)
        {
            Commands.Undo();
            Audit.Append(Environment.UserName, "Undo", "Undo()", "");
            return true;
        }
        return false;
    }

    public bool Redo()
    {
        if (Commands.CanRedo)
        {
            Commands.Redo();
            Audit.Append(Environment.UserName, "Redo", "Redo()", "");
            return true;
        }
        return false;
    }

    public void SelectRange(Worksheet sheet, int startRow, int startCol, int endRow, int endCol, bool addToExisting = false)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var range = new CellRange(startRow, startCol, endRow, endCol);
        if (addToExisting)
        {
            sheet.Selection.AddRange(range);
        }
        else
        {
            sheet.Selection.SetRange(range);
        }
        Audit.Append(Environment.UserName, "SelectRange", $"R{startRow}C{startCol}:R{endRow}C{endCol}", "");
    }

    public void ClearSelection(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        sheet.Selection.Clear();
        Audit.Append(Environment.UserName, "ClearSelection", sheet.Name, "");
    }

    public void SetColumnDesignation(ColumnBase column, ColumnDesignation designation)
    {
        ArgumentNullException.ThrowIfNull(column);
        var cmd = new SetColumnDesignationCommand(column, designation);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetDesignation", cmd.ToScript(), "");
    }

    public void MaskRows(Worksheet sheet, IEnumerable<int> rows, bool mask)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var cmd = new MaskRowsCommand(sheet, rows, mask);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "MaskRows", cmd.ToScript(), StateHasher.ComputeWorksheetHash(sheet));
    }

    public void FillSeries(NativeColumn<double> column, int startRow, int endRow, double startVal, double step)
    {
        ArgumentNullException.ThrowIfNull(column);
        var cmd = new FillSeriesCommand(column, startRow, endRow, startVal, step);
        Commands.Execute(cmd);
        string sheetHash = column.Parent is Worksheet sheet ? StateHasher.ComputeWorksheetHash(sheet) : "";
        Audit.Append(Environment.UserName, "FillSeries", cmd.ToScript(), sheetHash);
    }

    public void SortWorksheet(Worksheet sheet, IReadOnlyList<(int ColumnIndex, bool Ascending)> sortKeys)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var cmd = new SortWorksheetCommand(sheet, sortKeys);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SortWorksheet", cmd.ToScript(), StateHasher.ComputeWorksheetHash(sheet));
    }

    public void Transpose(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var cmd = new TransposeWorksheetCommand(sheet);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "Transpose", cmd.ToScript(), StateHasher.ComputeWorksheetHash(sheet));
    }

    public void PasteData(Worksheet sheet, int startRow, int startCol, string tsvText)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        if (!OwnsObject(sheet)) throw new ArgumentException("Select a worksheet in this project.", nameof(sheet));
        if (string.IsNullOrEmpty(tsvText)) return;
        var cmd = new PasteClipboardCommand(sheet, startRow, startCol, tsvText);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "PasteData", cmd.ToScript(), StateHasher.ComputeWorksheetHash(sheet));
    }

    public static SelectionSummaryStats GetSelectionStats(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return WorksheetStatistics.ComputeStats(sheet, sheet.Selection);
    }

    /// <summary>Imports a text file or Excel workbook as one undoable workbook addition.</summary>
    public Workbook ImportDataFile(string filePath, Folder? destination = null)
    {
        destination ??= Project.RootFolder;
        if (!OwnsObject(destination)) throw new ArgumentException("Select a folder in this project.", nameof(destination));

        var workbook = TabularFileImporter.Import(filePath);
        string baseName = workbook.Name;
        for (int suffix = 2; destination.Items.Any(item => string.Equals(item.Name, workbook.Name, StringComparison.OrdinalIgnoreCase)); suffix++)
            workbook.Name = baseName + " (" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";

        string script = "ImportDataFile(" + System.Text.Json.JsonSerializer.Serialize(filePath) + ")";
        Commands.Execute(new AttachWorkbookCommand(destination, workbook, "Import " + workbook.Name, script));
        Audit.Append(Environment.UserName, "ImportDataFile", script, workbook.Id.ToString("N"));
        return workbook;
    }

    public Worksheet ImportCsv(string filePath, ImportProfile? profile = null, Workbook? targetWorkbook = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var sheet = CsvImporter.Import(filePath, profile);
        var wb = targetWorkbook ?? (Project.RootFolder.Items.OfType<Workbook>().FirstOrDefault() ?? AddWorkbook("DataBook"));
        wb.AddSheet(sheet);
        Audit.Append(Environment.UserName, "ImportCsv", $"Imported '{Path.GetFileName(filePath)}' ({sheet.ColumnCount} cols, {sheet.RowCount} rows)", StateHasher.ComputeWorksheetHash(sheet));
        return sheet;
    }

    public FileWatcherImporter WatchCsvFile(Worksheet sheet, string filePath, ImportProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var watcher = new FileWatcherImporter(filePath, sheet, profile);
        Audit.Append(Environment.UserName, "WatchCsv", $"Started watching '{filePath}' for sheet '{sheet.Name}'", "");
        return watcher;
    }

    public Worksheet ImportExcel(string filePath, string? sheetName = null, string? rangePicker = null, Workbook? targetWorkbook = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var sheet = ExcelImporter.ImportSheet(filePath, sheetName, rangePicker);
        var wb = targetWorkbook ?? (Project.RootFolder.Items.OfType<Workbook>().FirstOrDefault() ?? AddWorkbook("ExcelBook"));
        wb.AddSheet(sheet);
        Audit.Append(Environment.UserName, "ImportExcel", $"Imported '{Path.GetFileName(filePath)}' [{sheet.Name}] ({sheet.ColumnCount} cols, {sheet.RowCount} rows)", StateHasher.ComputeWorksheetHash(sheet));
        return sheet;
    }

    public static IReadOnlyList<string> GetExcelSheetNames(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return ExcelImporter.GetSheetNames(filePath);
    }

    public GraphModel CreateGraph(string name, string? title = null, string? folderPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var graph = new GraphModel(name)
        {
            Title = title ?? name
        };
        var folder = string.IsNullOrWhiteSpace(folderPath)
            ? Project.RootFolder
            : Project.FindOrCreatePath(folderPath);
        folder.AddItem(graph);
        Audit.Append(Environment.UserName, "CreateGraph", $"Created graph '{name}' with title '{graph.Title}'", $"{graph.Id}");
        return graph;
    }

    public LineSeries AddLinePlot(GraphModel graph, IColumn yCol, IColumn? xCol = null, string? name = null, SKColor? color = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(yCol);

        var series = new LineSeries
        {
            Name = name ?? (!string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name),
            XColumn = xCol,
            YColumn = yCol,
            Color = color ?? SKColors.SteelBlue
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddLinePlot", $"Added line plot '{series.Name}' to graph '{graph.Name}'", $"{series.XColumn?.Id}:{series.YColumn?.Id}");
        return series;
    }

    public ScatterSeries AddScatterPlot(GraphModel graph, IColumn yCol, IColumn? xCol = null, string? name = null, MarkerShape shape = MarkerShape.Circle, SKColor? color = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(yCol);

        var series = new ScatterSeries
        {
            Name = name ?? (!string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name),
            XColumn = xCol,
            YColumn = yCol,
            Shape = shape,
            FillColor = color ?? SKColors.SteelBlue
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddScatterPlot", $"Added scatter plot '{series.Name}' to graph '{graph.Name}'", $"{series.XColumn?.Id}:{series.YColumn?.Id}");
        return series;
    }

    public BarSeries AddBarPlot(GraphModel graph, IColumn yCol, IColumn? xCol = null, string? name = null, BarOrientation orientation = BarOrientation.Vertical)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(yCol);

        var series = new BarSeries
        {
            Name = name ?? (!string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name),
            XColumn = xCol,
            YColumn = yCol,
            Orientation = orientation
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddBarPlot", $"Added bar plot '{series.Name}' to graph '{graph.Name}'", $"{series.XColumn?.Id}:{series.YColumn?.Id}");
        return series;
    }

    /// <summary>Adds a statistical histogram plot series to the graph.</summary>
    public HistogramPlotSeries AddHistogramPlot(GraphModel graph, IColumn yCol, int binCount = 20, bool isCumulative = false)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(yCol);

        var series = new HistogramPlotSeries
        {
            Name = !string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name,
            YColumn = yCol,
            BinCount = binCount,
            IsCumulative = isCumulative
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddHistogramPlot", $"Added histogram '{series.Name}' (bins={binCount}) to graph '{graph.Name}'", $"{yCol.Id}");
        return series;
    }

    /// <summary>Adds a box-and-whisker plot series to the graph.</summary>
    public BoxPlotSeries AddBoxPlot(GraphModel graph, IColumn yCol, double positionX = 1.0, bool showOutliers = true)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(yCol);

        var series = new BoxPlotSeries
        {
            Name = !string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name,
            YColumn = yCol,
            PositionX = positionX,
            ShowOutliers = showOutliers
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddBoxPlot", $"Added box plot '{series.Name}' (pos={positionX}) to graph '{graph.Name}'", $"{yCol.Id}");
        return series;
    }

    /// <summary>Adds a kernel-density violin plot series to the graph.</summary>
    public ViolinPlotSeries AddViolinPlot(GraphModel graph, IColumn yCol, double positionX = 1.0)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(yCol);

        var series = new ViolinPlotSeries
        {
            Name = !string.IsNullOrEmpty(yCol.LongName) ? yCol.LongName : yCol.Name,
            YColumn = yCol,
            PositionX = positionX
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddViolinPlot", $"Added violin plot '{series.Name}' to graph '{graph.Name}'", $"{yCol.Id}");
        return series;
    }

    /// <summary>Adds a 2D matrix heatmap plot series to the graph.</summary>
    public HeatmapPlotSeries AddHeatmapPlot(GraphModel graph, MatrixData matrix, Colormap? colormap = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(matrix);

        var series = new HeatmapPlotSeries
        {
            Name = matrix.Name,
            Matrix = matrix,
            Colormap = colormap ?? Colormap.Viridis,
            ShowColorScaleBar = true
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddHeatmapPlot", $"Added heatmap '{matrix.Name}' to graph '{graph.Name}'", $"{matrix.Name}");
        return series;
    }

    /// <summary>Adds a 2D contour isoline plot series from matrix data to the graph.</summary>
    public ContourPlotSeries AddContourPlot(GraphModel graph, MatrixData matrix, int levelCount = 10)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(matrix);

        var series = new ContourPlotSeries
        {
            Name = matrix.Name + "_Contour",
            Matrix = matrix,
            LevelCount = levelCount
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddContourPlot", $"Added contour plot '{series.Name}' to graph '{graph.Name}'", $"{matrix.Name}");
        return series;
    }

    /// <summary>Adds a polar plot series to the graph.</summary>
    public PolarPlotSeries AddPolarPlot(GraphModel graph, IColumn thetaCol, IColumn rCol, bool anglesInDegrees = true)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(thetaCol);
        ArgumentNullException.ThrowIfNull(rCol);

        var series = new PolarPlotSeries
        {
            Name = rCol.Name,
            XColumn = thetaCol,
            YColumn = rCol,
            AnglesInDegrees = anglesInDegrees
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddPolarPlot", $"Added polar plot to graph '{graph.Name}'", $"{thetaCol.Id}:{rCol.Id}");
        return series;
    }

    /// <summary>Adds a 3D scatter plot series to the graph.</summary>
    public Scatter3DSeries AddScatter3DPlot(GraphModel graph, IColumn xCol, IColumn yCol, IColumn zCol)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(xCol);
        ArgumentNullException.ThrowIfNull(yCol);
        ArgumentNullException.ThrowIfNull(zCol);

        var series = new Scatter3DSeries
        {
            Name = $"{zCol.Name}_3D",
            XColumn = xCol,
            YColumn = yCol,
            ZColumn = zCol
        };
        graph.AddSeries(series);
        Audit.Append(Environment.UserName, "AddScatter3DPlot", $"Added 3D scatter plot to graph '{graph.Name}'", $"{xCol.Id}:{yCol.Id}:{zCol.Id}");
        return series;
    }

    /// <summary>Adds a 3D surface plot series to the graph.</summary>
    public Surface3DSeries AddSurface3DPlot(GraphModel graph, MatrixData matrix)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(matrix);

        var series = new Surface3DSeries
        {
            Name = $"{matrix.Name}_Surface",
            Matrix = matrix
        };
        graph.AddSeries(series);
        Audit.Append(Environment.UserName, "AddSurface3DPlot", $"Added 3D surface plot to graph '{graph.Name}'", $"{matrix.Name}");
        return series;
    }

    public static byte[] RenderGraphToPng(GraphModel graph, float width, float height, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var scene = graph.BuildScene(width, height);
        return SkiaRenderer.RenderToPng(scene, scale);
    }

    public static string RenderGraphToSvg(GraphModel graph, float width, float height, bool embedFontsAsOutlines = false)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var scene = graph.BuildScene(width, height);
        using var ms = new MemoryStream();
        SkiaRenderer.RenderToSvg(scene, ms, embedFontsAsOutlines);
        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    public static byte[] RenderGraphToPdf(GraphModel graph, float width, float height, bool embedFontsAsOutlines = false)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var scene = graph.BuildScene(width, height);
        using var ms = new MemoryStream();
        SkiaRenderer.RenderToPdf(scene, ms, embedFontsAsOutlines);
        return ms.ToArray();
    }

    public static void ExportGraphToFile(GraphModel graph, string filePath, float width, float height, float dpi = 300f, bool embedFontsAsOutlines = false)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var scene = graph.BuildScene(width, height);
        string ext = Path.GetExtension(filePath).ToUpperInvariant();

        switch (ext)
        {
            case ".SVG":
                using (var fs = File.Create(filePath))
                {
                    SkiaRenderer.RenderToSvg(scene, fs, embedFontsAsOutlines);
                }
                break;

            case ".PDF":
                using (var fs = File.Create(filePath))
                {
                    SkiaRenderer.RenderToPdf(scene, fs, embedFontsAsOutlines);
                }
                break;

            case ".PNG":
                float scale = Math.Max(1f, dpi / 96f);
                byte[] pngBytes = SkiaRenderer.RenderToPng(scene, scale);
                File.WriteAllBytes(filePath, pngBytes);
                break;

            default:
                throw new NotSupportedException($"Export format '{ext}' is not supported. Supported extensions: .png, .svg, .pdf");
        }
    }

    public void ZoomGraph(GraphModel graph, double minX, double maxX, double minY, double maxY)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var cmd = new ZoomAxesRangeCommand(
            graph,
            graph.BottomAxis.Scale.Min, graph.BottomAxis.Scale.Max,
            graph.LeftAxis.Scale.Min, graph.LeftAxis.Scale.Max,
            minX, maxX, minY, maxY);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "ZoomGraph", cmd.ToScript(), "");
    }

    public void PanGraph(GraphModel graph, double deltaX, double deltaY)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var cmd = new ZoomAxesRangeCommand(
            graph,
            graph.BottomAxis.Scale.Min, graph.BottomAxis.Scale.Max,
            graph.LeftAxis.Scale.Min, graph.LeftAxis.Scale.Max,
            graph.BottomAxis.Scale.Min + deltaX, graph.BottomAxis.Scale.Max + deltaX,
            graph.LeftAxis.Scale.Min + deltaY, graph.LeftAxis.Scale.Max + deltaY);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "PanGraph", cmd.ToScript(), "");
    }

    public void ResetGraphZoom(GraphModel graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var controller = new GraphInteractionController(graph, Commands);
        controller.ResetZoom();
        Audit.Append(Environment.UserName, "ResetGraphZoom", $"graph(\"{graph.Name}\").ResetZoom();", "");
    }

    public static DataPointHitResult? FindNearestPoint(GraphModel graph, float screenX, float screenY, float maxDistancePixels = 35f)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var controller = new GraphInteractionController(graph);
        return controller.FindNearestPoint(screenX, screenY, maxDistancePixels);
    }

    public static IReadOnlyList<PlotSuggestion> SuggestPlots(IReadOnlyList<IColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        return SmartPlotEngine.Suggest(columns);
    }

    public GraphModel ApplyPlotSuggestion(PlotSuggestion suggestion, Folder? targetFolder = null, string? graphName = null)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        var graph = suggestion.CreateGraph(graphName);
        var folder = targetFolder ?? Project.RootFolder;
        folder.AddItem(graph);
        Audit.Append(Environment.UserName, "ApplyPlotSuggestion", $"Created graph '{graph.Name}' with type '{suggestion.PlotType}'", "");
        return graph;
    }

    public void AddColumnToPlot(GraphModel graph, IColumn column, ColumnDesignation role = ColumnDesignation.Y)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(column);

        IColumn? xCol = graph.Series.Count > 0 ? graph.Series[0].XColumn : null;
        IPlotSeries series = new LineSeries
        {
            Name = !string.IsNullOrEmpty(column.LongName) ? column.LongName : column.Name,
            XColumn = role == ColumnDesignation.X ? column : xCol,
            YColumn = role == ColumnDesignation.X ? (graph.Series.Count > 0 ? graph.Series[0].YColumn : column) : column
        };
        graph.AddSeries(series);
        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "AddColumnToPlot", $"Added column '{column.Name}' to graph '{graph.Name}'", "");
    }

    public ICommand? RepeatLastAction(object? currentTarget = null)
    {
        var cmd = Commands.RepeatLastAction(currentTarget);
        if (cmd != null)
        {
            Audit.Append(Environment.UserName, "RepeatLastAction", cmd.ToScript(), "");
        }
        return cmd;
    }

    public Project LoadSampleProject(SampleProjectType type)
    {
        Project sample = type switch
        {
            SampleProjectType.Spectroscopy => SampleProjects.CreateSpectroscopySample(),
            SampleProjectType.SensorKinetics => SampleProjects.CreateSensorKineticsSample(),
            SampleProjectType.DoseResponse => SampleProjects.CreateDoseResponseSample(),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        Project = sample;
        Audit.Append(Environment.UserName, "LoadSampleProject", $"SampleProjects.Load({type});", "");
        return sample;
    }

    public FormatPainter FormatPainter { get; } = new();

    public void CopyFormat(object source)
    {
        ArgumentNullException.ThrowIfNull(source);
        FormatPainter.CopyFormat(source);
        Audit.Append(Environment.UserName, "CopyFormat", $"FormatPainter.CopyFormat({source.GetType().Name});", "");
    }

    public void ApplyFormat(object target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var cmd = FormatPainter.CreateApplyCommand(target);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "ApplyFormat", cmd.ToScript(), "");
    }

    public void SetObjectProperty(object target, string propertyName, object? newValue)
    {
        ArgumentNullException.ThrowIfNull(target);
        var cmd = new SetObjectPropertyCommand(target, propertyName, newValue);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetObjectProperty", cmd.ToScript(), "");
    }

    public GraphLayer AddLayer(GraphModel graph, GraphLayer layer)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(layer);
        var cmd = new AddLayerCommand(graph, layer);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "AddLayer", cmd.ToScript(), "");
        return layer;
    }

    public void RemoveLayer(GraphModel graph, GraphLayer layer)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(layer);
        var cmd = new RemoveLayerCommand(graph, layer);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "RemoveLayer", cmd.ToScript(), "");
    }

    public GraphModel CreateDualYPlot(Worksheet sheet, IColumn xCol, IColumn y1Col, IColumn y2Col, string title = "Dual Y Plot")
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(xCol);
        ArgumentNullException.ThrowIfNull(y1Col);
        ArgumentNullException.ThrowIfNull(y2Col);

        var graph = new GraphModel(title) { Title = title };
        Project.RootFolder.AddItem(graph);

        // Layer 1 (Left Y)
        var s1 = new LineSeries
        {
            Name = !string.IsNullOrEmpty(y1Col.LongName) ? y1Col.LongName : y1Col.Name,
            XColumn = xCol,
            YColumn = y1Col,
            Color = SKColors.SteelBlue,
            StrokeWidth = 2f
        };
        graph.AddSeries(s1);

        // Layer 2 (Right Y)
        string y2Title = !string.IsNullOrEmpty(y2Col.LongName) ? y2Col.LongName : y2Col.Name;
        var layer2 = graph.CreateDualYLayer(y2Title);
        var s2 = new LineSeries
        {
            Name = y2Title,
            XColumn = xCol,
            YColumn = y2Col,
            Color = SKColors.Crimson,
            StrokeWidth = 2f
        };
        layer2.AddSeries(s2);

        graph.AutoFitBounds();
        Audit.Append(Environment.UserName, "CreateDualYPlot", $"CreateDualYPlot('{sheet.Name}', '{xCol.Name}', '{y1Col.Name}', '{y2Col.Name}');", "");
        return graph;
    }

    public GraphLayer CreateInset(GraphModel graph, float leftNorm, float topNorm, float widthNorm, float heightNorm, string name = "Inset")
    {
        ArgumentNullException.ThrowIfNull(graph);
        var bounds = new SKRect(leftNorm, topNorm, leftNorm + widthNorm, topNorm + heightNorm);
        var insetLayer = graph.CreateInsetLayer(bounds, name);
        Audit.Append(Environment.UserName, "CreateInset", $"CreateInset('{graph.Name}', [{leftNorm:F2}, {topNorm:F2}, {widthNorm:F2}, {heightNorm:F2}]);", "");
        return insetLayer;
    }

    public void LinkAxes(Axis slaveAxis, Axis masterAxis, AxisLinkMode mode, double offset = 0, Func<double, double>? forward = null, Func<double, double>? inverse = null)
    {
        ArgumentNullException.ThrowIfNull(slaveAxis);
        ArgumentNullException.ThrowIfNull(masterAxis);
        var linkage = mode switch
        {
            AxisLinkMode.Identical => AxisLinkage.CreateIdentical(masterAxis),
            AxisLinkMode.Offset => AxisLinkage.CreateOffset(masterAxis, offset),
            AxisLinkMode.Formula => AxisLinkage.CreateFormula(masterAxis, forward ?? (x => x), inverse),
            _ => null
        };
        var cmd = new LinkAxesCommand(slaveAxis, linkage);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "LinkAxes", cmd.ToScript(), "");
    }

    public void ArrangeMultiPanel(GraphModel graph, MultiPanelGridConfig config)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(config);
        var cmd = new ArrangeMultiPanelCommand(graph, config);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "ArrangeMultiPanel", cmd.ToScript(), "");
    }

    public void ArrangeStackedSharedX(GraphModel graph, PanelLetteringFormat lettering = PanelLetteringFormat.LowerParens, float verticalGap = 0.02f)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var config = new MultiPanelGridConfig
        {
            Rows = Math.Max(1, graph.Layers.Count),
            Columns = 1,
            VerticalGap = verticalGap,
            HorizontalGap = 0f,
            StackedSharedX = true,
            LetteringFormat = lettering,
            LabelPlacement = PanelLabelPlacement.InsideTopLeft
        };
        ArrangeMultiPanel(graph, config);
    }

    public void SetAutoLettering(GraphModel graph, PanelLetteringFormat format = PanelLetteringFormat.LowerParens, PanelLabelPlacement placement = PanelLabelPlacement.InsideTopLeft)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var cmd = new SetAutoLetteringCommand(graph, format, placement);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetAutoLettering", cmd.ToScript(), "");
    }

    public void AddAxisBreak(Axis axis, double start, double end, float breakPosition = 0.5f)
    {
        ArgumentNullException.ThrowIfNull(axis);
        var cmd = new AddAxisBreakCommand(axis, start, end, breakPosition);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "AddAxisBreak", cmd.ToScript(), "");
    }

    public void RemoveAxisBreak(Axis axis)
    {
        ArgumentNullException.ThrowIfNull(axis);
        var cmd = new RemoveAxisBreakCommand(axis);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "RemoveAxisBreak", cmd.ToScript(), "");
    }

    public void SetCustomTickLabels(Axis axis, Dictionary<double, string> labels)
    {
        ArgumentNullException.ThrowIfNull(axis);
        ArgumentNullException.ThrowIfNull(labels);
        var cmd = new ConfigureAxisCommand(axis, axis.TickLabelRotation, axis.AxisOffset, axis.ShowOppositeLine, axis.ShowOppositeTicks, labels);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetCustomTickLabels", cmd.ToScript(), "");
    }

    public void SetTickLabelRotation(Axis axis, float rotationDegrees)
    {
        ArgumentNullException.ThrowIfNull(axis);
        var cmd = new ConfigureAxisCommand(axis, rotationDegrees, axis.AxisOffset, axis.ShowOppositeLine, axis.ShowOppositeTicks, axis.CustomTickLabels);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetTickLabelRotation", cmd.ToScript(), "");
    }

    public void SetOppositeAxis(Axis axis, bool showOppositeLine, bool showOppositeTicks)
    {
        ArgumentNullException.ThrowIfNull(axis);
        var cmd = new ConfigureAxisCommand(axis, axis.TickLabelRotation, axis.AxisOffset, showOppositeLine, showOppositeTicks, axis.CustomTickLabels);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetOppositeAxis", cmd.ToScript(), "");
    }

    public void SetAxisOffset(Axis axis, float offsetPixels)
    {
        ArgumentNullException.ThrowIfNull(axis);
        var cmd = new ConfigureAxisCommand(axis, axis.TickLabelRotation, offsetPixels, axis.ShowOppositeLine, axis.ShowOppositeTicks, axis.CustomTickLabels);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetAxisOffset", cmd.ToScript(), "");
    }

    public void SetErrorBars(PlotSeriesBase series, ErrorBarConfig config)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(config);
        var cmd = new ConfigureErrorBarsCommand(series, config);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetErrorBars", cmd.ToScript(), "");
    }

    public void SetAreaFill(LineSeries series, AreaFillConfig config)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(config);
        var cmd = new ConfigureAreaFillCommand(series, config);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetAreaFill", cmd.ToScript(), "");
    }

    public void SetColormap(ScatterSeries series, Colormap? colormap, IColumn? colorColumn)
    {
        ArgumentNullException.ThrowIfNull(series);
        var cmd = new ConfigureColormapCommand(series, colormap, colorColumn);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetColormap", cmd.ToScript(), "");
    }

    public void SetCategoricalMapping(ScatterSeries series, CategoricalMapping? mapping)
    {
        ArgumentNullException.ThrowIfNull(series);
        var cmd = new ConfigureCategoricalMappingCommand(series, mapping);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetCategoricalMapping", cmd.ToScript(), "");
    }

    public void AddAnnotation(GraphModel graph, AnnotationBase annotation)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(annotation);
        var cmd = new AddAnnotationCommand(graph, annotation);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "AddAnnotation", cmd.ToScript(), "");
    }

    public void RemoveAnnotation(GraphModel graph, AnnotationBase annotation)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(annotation);
        var cmd = new RemoveAnnotationCommand(graph, annotation);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "RemoveAnnotation", cmd.ToScript(), "");
    }

    public TextAnnotation AddTextAnnotation(GraphModel graph, string text, double x, double y)
    {
        var ann = new TextAnnotation { Text = text, X = x, Y = y };
        AddAnnotation(graph, ann);
        return ann;
    }

    public ArrowAnnotation AddArrowAnnotation(GraphModel graph, double x1, double y1, double x2, double y2, bool doubleHeaded = false)
    {
        var ann = new ArrowAnnotation { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, IsDoubleHeaded = doubleHeaded };
        AddAnnotation(graph, ann);
        return ann;
    }

    public ShapeAnnotation AddShapeAnnotation(GraphModel graph, ShapeType type, double x1, double y1, double x2, double y2)
    {
        var ann = new ShapeAnnotation { Type = type, X1 = x1, Y1 = y1, X2 = x2, Y2 = y2 };
        AddAnnotation(graph, ann);
        return ann;
    }

    public CurlyBraceAnnotation AddCurlyBraceAnnotation(GraphModel graph, double x1, double y1, double x2, double y2, string label = "")
    {
        var ann = new CurlyBraceAnnotation { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Label = label };
        AddAnnotation(graph, ann);
        return ann;
    }

    public ScaleBarAnnotation AddScaleBarAnnotation(GraphModel graph, double x, double y, double length, string unit = "µm")
    {
        var ann = new ScaleBarAnnotation { X = x, Y = y, DataLength = length, UnitLabel = unit };
        AddAnnotation(graph, ann);
        return ann;
    }

    public CalloutAnnotation AddCalloutAnnotation(GraphModel graph, string text, double targetX, double targetY, double boxX, double boxY)
    {
        var ann = new CalloutAnnotation { Text = text, TargetX = targetX, TargetY = targetY, BoxX = boxX, BoxY = boxY };
        AddAnnotation(graph, ann);
        return ann;
    }

    public InkAnnotation AddInkAnnotation(GraphModel graph, IEnumerable<IEnumerable<SKPoint>> strokes, SKColor color)
    {
        ArgumentNullException.ThrowIfNull(strokes);
        var ann = new InkAnnotation { Color = color };
        foreach (var stroke in strokes)
        {
            ann.Strokes.Add(stroke.ToList());
        }
        AddAnnotation(graph, ann);
        return ann;
    }

    public void GroupAnnotations(IEnumerable<AnnotationBase> annotations, string groupId)
    {
        ArgumentNullException.ThrowIfNull(annotations);
        var cmd = new GroupAnnotationsCommand(annotations, groupId);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "GroupAnnotations", cmd.ToScript(), "");
    }

    public void AlignAnnotations(IReadOnlyList<AnnotationBase> annotations, AnnotationAlignment alignment, CoordinateTransform transform, SKRect canvasRect)
    {
        AnnotationAligner.Align(annotations, alignment, transform, canvasRect);
        Audit.Append(Environment.UserName, "AlignAnnotations", string.Format(CultureInfo.InvariantCulture, "plot.align_annotations(alignment='{0}')", alignment), "");
    }

    public void ApplyTheme(GraphModel graph, string themeName)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(themeName);
        var theme = GraphTheme.Get(themeName);
        var cmd = new ApplyThemeCommand(graph, theme);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "ApplyTheme", cmd.ToScript(), "");
    }

    public void ApplyThemeToAll(string themeName)
    {
        ArgumentNullException.ThrowIfNull(themeName);
        var graphs = Project.RootFolder.Items.OfType<GraphModel>().ToList();
        foreach (var graph in graphs)
        {
            ApplyTheme(graph, themeName);
        }
    }

    public GraphTemplate SaveTemplate(GraphModel graph, string name, string category = "General")
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(name);
        var theme = new GraphTheme(name)
        {
            BackgroundColor = graph.BackgroundColor,
            PlotAreaColor = graph.PlotAreaColor,
            PlotBorderColor = graph.PlotBorderColor,
            PlotBorderWidth = graph.PlotBorderWidth,
            FontFamily = graph.TitleFontFamily,
            TitleFontSize = graph.TitleFontSize
        };
        var template = new GraphTemplate(name, theme) { Category = category };
        Audit.Append(Environment.UserName, "SaveTemplate", string.Format(CultureInfo.InvariantCulture, "plot.save_template(name='{0}')", name), "");
        return template;
    }

    public void ApplyTemplate(GraphModel graph, GraphTemplate template)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(template);
        var cmd = new ApplyThemeCommand(graph, template.Theme);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "ApplyTemplate", string.Format(CultureInfo.InvariantCulture, "plot.apply_template(name='{0}')", template.Name), "");
    }

    public void SetJournalSize(GraphModel graph, JournalPreset preset, JournalColumnWidth columns = JournalColumnWidth.OneColumn)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var dim = JournalDimension.Get(preset, columns);
        var cmd = new ApplyJournalPresetCommand(graph, dim);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetJournalSize", cmd.ToScript(), "");
    }

    public void SetCustomPhysicalSize(GraphModel graph, double widthMm, double heightMm)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var dim = new JournalDimension("Custom", widthMm, heightMm);
        var cmd = new ApplyJournalPresetCommand(graph, dim);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetCustomPhysicalSize", cmd.ToScript(), "");
    }

    public IReadOnlyList<FontSizeLintWarning> RunFontSizeLint(GraphModel graph, JournalPreset preset, JournalColumnWidth columns = JournalColumnWidth.OneColumn)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var dim = JournalDimension.Get(preset, columns);
        var warnings = FontSizeLinter.Lint(graph, dim);
        Audit.Append(Environment.UserName, "RunFontSizeLint", string.Format(CultureInfo.InvariantCulture, "plot.lint_font_size(preset='{0}', warnings={1})", preset, warnings.Count), "");
        return warnings;
    }

    public void SetColorblindSimulation(GraphModel graph, ColorblindMode mode)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var cmd = new SetColorblindSimulationCommand(graph, mode);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetColorblindSimulation", cmd.ToScript(), "");
    }

    public Colormap CreateCustomColormap(string name, (float stop, SKColor color)[] stops)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(stops);
        var colormap = new Colormap(name, stops);
        Audit.Append(Environment.UserName, "CreateCustomColormap", string.Format(CultureInfo.InvariantCulture, "plot.create_colormap(name='{0}', stops={1})", name, stops.Length), "");
        return colormap;
    }

    public void ExportGraph(GraphModel graph, string filePath, float width, float height, float dpi = 300f, bool embedFontsAsOutlines = true)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ExportGraphToFile(graph, filePath, width, height, dpi, embedFontsAsOutlines);
        Audit.Append(Environment.UserName, "ExportGraph", string.Format(CultureInfo.InvariantCulture, "plot.export(graph='{0}', path='{1}', outlines={2})", graph.Name, filePath, embedFontsAsOutlines), "");
    }

    public static IReadOnlyList<PublicationFontInfo> AvailablePublicationFonts => PublicationFonts.StandardFonts;

    public void RegisterPublicationFont(string familyName, byte[] fontData)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(familyName);
        ArgumentNullException.ThrowIfNull(fontData);
        PublicationFonts.RegisterTypeface(familyName, fontData);
        Audit.Append(Environment.UserName, "RegisterPublicationFont", string.Format(CultureInfo.InvariantCulture, "font.register(family='{0}', bytes={1})", familyName, fontData.Length), "");
    }

    public FigureCheckerReport CheckFigure(GraphModel graph, JournalDimension? journal = null, float minContrastRatio = 3.0f)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var report = FigureChecker.Check(graph, journal, minContrastRatio);
        Audit.Append(Environment.UserName, "CheckFigure", string.Format(CultureInfo.InvariantCulture, "figure.check(graph='{0}', issues={1})", graph.Name, report.Issues.Count), "");
        return report;
    }

    public int AutoFixFigure(GraphModel graph, JournalDimension? journal = null, float minContrastRatio = 3.0f)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var report = FigureChecker.Check(graph, journal, minContrastRatio);
        var cmd = new AutoFixFigureCommand(graph, report);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "AutoFixFigure", cmd.ToScript(), "");
        return report.Issues.Count;
    }

    /// <summary>Calculates column values atomically, recording undo state and audit provenance.</summary>
    public void SetColumnFormula(Worksheet worksheet, ColumnBase column, string formula)
    {
        ArgumentNullException.ThrowIfNull(worksheet);
        ArgumentNullException.ThrowIfNull(column);
        ArgumentException.ThrowIfNullOrWhiteSpace(formula);
        if (!EnumerateWorksheets(Project.RootFolder).Contains(worksheet)) throw new ArgumentException("Worksheet does not belong to this project.", nameof(worksheet));
        var context = CreateExpressionContext(worksheet);
        var cmd = new SetColumnValuesCommand(worksheet, column, formula, context, CreateExpressionContext);
        Commands.Execute(cmd);
        Audit.Append(Environment.UserName, "SetColumnFormula", cmd.ToScript(), "");
    }

    /// <summary>Creates a worksheet expression context with project variables and unambiguous cross-sheet lookup.</summary>
    public IExpressionContext CreateExpressionContext(Worksheet worksheet)
    {
        ArgumentNullException.ThrowIfNull(worksheet);
        return new WorksheetExpressionContext(worksheet, name =>
        {
            var matches = EnumerateWorksheets(Project.RootFolder).Where(sheet => string.Equals(sheet.Name, name, StringComparison.OrdinalIgnoreCase)).ToArray();
            return matches.Length > 1 ? throw new InvalidOperationException("Worksheet name is ambiguous: " + name) : matches.SingleOrDefault();
        }, Project.Variables);
    }

    /// <summary>Evaluates a sandboxed formula into a caller-owned vector.</summary>
    public static void EvaluateFormula(string formula, IExpressionContext context, Span<double> destination)
    {
        ExpressionEngine.EvaluateVector(formula, context, destination);
    }

    /// <summary>Evaluates a sandboxed formula at a zero-based row position.</summary>
    public static double EvaluateScalarFormula(string formula, IExpressionContext context, int rowIndex = 0)
    {
        return ExpressionEngine.EvaluateScalar(formula, context, rowIndex);
    }

    /// <summary>Checks formula syntax and returns an inline-error source span.</summary>
    public static bool ValidateFormula(string formula, out string? errorMessage, out int errorPos, out int errorLen)
    {
        return ExpressionEngine.TryValidate(formula, out errorMessage, out errorPos, out errorLen);
    }

    /// <summary>Returns sandboxed function and keyword completions for the formula editor.</summary>
    public static IReadOnlyList<string> GetFormulaCompletions(string prefix) => ExpressionEngine.GetCompletions(prefix);

    /// <summary>Calculates a small, side-effect-free preview while preserving the full-sheet row count.</summary>
    public static IReadOnlyList<double> PreviewFormula(string formula, IExpressionContext context, int count = 5)
    {
        return ExpressionEngine.LivePreview(formula, context, count);
    }

    public AuditVerificationResult VerifyAuditLog() => Audit.Verify();

    // ==========================================
    // Phase 7: Interoperability, Formats, and Office
    // ==========================================

    /// <summary>Imports a MATLAB Level 4 binary or text matrix file into a new worksheet.</summary>
    public Worksheet ImportMatlab(string filePath, string worksheetName = "MatlabData")
    {
        var sheet = MatlabFileReader.ReadMatFile(filePath, worksheetName);
        var wb = EnsureDefaultWorkbook();
        wb.AddSheet(sheet);
        Audit.Append(Environment.UserName, "ImportMatlab", $"Imported '{Path.GetFileName(filePath)}'", StateHasher.ComputeWorksheetHash(sheet));
        return sheet;
    }

    /// <summary>Imports JSON or NDJSON newline-delimited records into a new worksheet.</summary>
    public Worksheet ImportJson(string filePath, string worksheetName = "JsonData")
    {
        var sheet = JsonLinesReader.ReadJson(filePath, worksheetName);
        var wb = EnsureDefaultWorkbook();
        wb.AddSheet(sheet);
        Audit.Append(Environment.UserName, "ImportJson", $"Imported '{Path.GetFileName(filePath)}'", StateHasher.ComputeWorksheetHash(sheet));
        return sheet;
    }

    /// <summary>Imports a WAV PCM audio waveform into a new worksheet with Time and Channel columns.</summary>
    public Worksheet ImportWav(string filePath, string worksheetName = "AudioSignal")
    {
        var sheet = WavAudioReader.ReadWav(filePath, worksheetName);
        var wb = EnsureDefaultWorkbook();
        wb.AddSheet(sheet);
        Audit.Append(Environment.UserName, "ImportWav", $"Imported audio '{Path.GetFileName(filePath)}'", StateHasher.ComputeWorksheetHash(sheet));
        return sheet;
    }

    /// <summary>Imports a scientific instrument file (JCAMP-DX, XRD) into a new worksheet.</summary>
    public Worksheet ImportInstrumentSpectra(string filePath, string worksheetName = "Spectra")
    {
        var sheet = ScientificInstrumentTextReader.ReadInstrumentFile(filePath, worksheetName);
        var wb = EnsureDefaultWorkbook();
        wb.AddSheet(sheet);
        Audit.Append(Environment.UserName, "ImportInstrumentSpectra", $"Imported spectra '{Path.GetFileName(filePath)}'", StateHasher.ComputeWorksheetHash(sheet));
        return sheet;
    }

    /// <summary>Imports an open folder exported from Origin using the Plotforge migration script.</summary>
    public IReadOnlyList<Worksheet> ImportOriginFolder(string folderPath)
    {
        var sheets = OriginFolderImporter.ImportFolder(folderPath, out string projName);
        var wb = AddWorkbook(projName);
        foreach (var sh in sheets)
        {
            wb.AddSheet(sh);
        }
        Audit.Append(Environment.UserName, "ImportOriginFolder", $"Imported Origin folder '{folderPath}' with {sheets.Count} sheets", "");
        return sheets;
    }

    /// <summary>Exports a worksheet to a LaTeX tabular snippet.</summary>
    public static string ExportTableToLatex(Worksheet worksheet, int maxRows = 1000) => TableDataExporter.ToLatex(worksheet, maxRows);

    /// <summary>Exports a worksheet to a Markdown table.</summary>
    public static string ExportTableToMarkdown(Worksheet worksheet, int maxRows = 1000) => TableDataExporter.ToMarkdown(worksheet, maxRows);

    /// <summary>Exports a worksheet to a styled HTML table.</summary>
    public static string ExportTableToHtml(Worksheet worksheet, int maxRows = 1000) => TableDataExporter.ToHtml(worksheet, maxRows);

    /// <summary>Exports a graph to an OpenXML PowerPoint (.pptx) presentation.</summary>
    public static void ExportToPowerPoint(GraphModel graph, string pptxPath, string presentationTitle, int width = 1000, int height = 750)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var scene = graph.BuildScene(width, height);
        byte[] png = SkiaRenderer.RenderToPng(scene);
        OfficeExporter.ExportToPowerPoint(pptxPath, presentationTitle, png);
    }

    /// <summary>Exports a graph and optional data table to an OpenXML Word (.docx) document.</summary>
    public static void ExportToWord(GraphModel? graph, Worksheet? table, string docxPath, string documentTitle, int width = 1000, int height = 750)
    {
        byte[]? png = null;
        if (graph != null)
        {
            var scene = graph.BuildScene(width, height);
            png = SkiaRenderer.RenderToPng(scene);
        }
        OfficeExporter.ExportToWord(docxPath, documentTitle, png, table);
    }

    /// <summary>Saves the project in git-friendly folder mode (.pfproj).</summary>
    public void SaveFolderProject(string folderPath)
    {
        FolderProjectStorage.SaveFolderProject(Project, folderPath);
        Audit.Append(Environment.UserName, "SaveFolderProject", $"Saved folder project to '{folderPath}'", "");
    }

    /// <summary>Loads a project from a git-friendly folder (.pfproj).</summary>
    public static PlotforgeSession OpenFolderProject(string folderPath)
    {
        var proj = FolderProjectStorage.LoadFolderProject(folderPath);
        return new PlotforgeSession(proj);
    }

    /// <summary>Searches for projects, worksheets, or columns across closed project archives in a directory.</summary>
    public static IReadOnlyList<ProjectSearchResult> SearchProjectFiles(string directoryPath, ProjectSearchQuery query)
    {
        return ProjectSearchEngine.SearchDirectory(directoryPath, query);
    }

    private Worksheet EnforceFirstSheet() => GetFirstSheetSafe();

    private Workbook EnsureDefaultWorkbook(string defaultName = "DataBook")
    {
        return Project.RootFolder.Items.OfType<Workbook>().FirstOrDefault() ?? AddWorkbook(defaultName);
    }

    private static IEnumerable<Worksheet> EnumerateWorksheets(Folder folder)
    {
        foreach (var workbook in folder.Items.OfType<Workbook>())
            foreach (var sheet in workbook.Sheets) yield return sheet;
        foreach (var child in folder.Subfolders)
            foreach (var sheet in EnumerateWorksheets(child)) yield return sheet;
    }

    private Worksheet GetFirstSheetSafe()
    {
        if (Project.RootFolder.Items.Count > 0 && Project.RootFolder.Items[0] is Workbook wb && wb.Sheets.Count > 0)
        {
            return wb.Sheets[0];
        }
        var dummy = new Worksheet("Empty");
        return dummy;
    }
}
