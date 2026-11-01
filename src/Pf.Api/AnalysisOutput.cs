using Pf.Core;
using Pf.Data;

namespace Pf.Api;

public sealed partial class PlotforgeSession
{
    /// <summary>Publishes paired output to a new worksheet as one undoable operation, preserving filtered row alignment.</summary>
    public Worksheet PublishAnalysisData(AnalysisEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!_analyses.Contains(entry)) throw new ArgumentException("Analysis does not belong to this session.", nameof(entry));
        var report = entry.Snapshot.Report;
        if (report.Output.IsEmpty || report.X.Length != report.Output.Length) throw new InvalidOperationException("This result has no paired output vectors.");
        string name = "Analysis";
        int suffix = 1;
        while (Project.RootFolder.Items.Any(item => item.Name == name))
            name = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Analysis{suffix++}");
        var workbook = new Workbook(name);
        foreach (var initialSheet in workbook.Sheets.ToArray()) workbook.RemoveSheet(initialSheet);
        var sheet = new Worksheet("Results");
        sheet.AddColumn(new NativeColumn<double>("X", report.X.ToArray()) { Designation = ColumnDesignation.X });
        sheet.AddColumn(new NativeColumn<double>("Result", report.Output.ToArray()) { LongName = report.Title });
        workbook.AddSheet(sheet);
        var command = new AttachWorkbookCommand(Project.RootFolder, workbook);
        Commands.Execute(command);
        Audit.Append(Environment.UserName, "PublishAnalysisData", command.ToScript(), entry.Snapshot.Provenance.InputHash);
        return sheet;
    }

}
