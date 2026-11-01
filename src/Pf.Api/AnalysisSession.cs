using System.Globalization;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Pf.Analysis;
using Pf.Core;
using Pf.Data;
using Pf.Expr;

namespace Pf.Api;

/// <summary>Source identities and versions used to produce an analysis result.</summary>
public sealed record AnalysisProvenance(Guid SheetId, Guid YColumnId, Guid? XColumnId,
    string InputHash, DateTime YVersionUtc, DateTime? XVersionUtc, DateTime CreatedUtc,
    AnalysisOperation Operation, double Parameter, string AppVersion);

/// <summary>A prepared immutable analysis snapshot. It can be calculated off the UI thread.</summary>
public sealed record PreparedAnalysis(Worksheet Worksheet, ColumnBase YColumn, ColumnBase? XColumn,
    AnalysisReport Report, AnalysisProvenance Provenance);

/// <summary>A session result with a retained source recipe and explicit stale/frozen state.</summary>
public sealed class AnalysisEntry
{
    /// <summary>Stable session result identity.</summary>
    public Guid Id { get; }
    /// <summary>The last successfully computed report and its input snapshot.</summary>
    public PreparedAnalysis Snapshot { get; internal set; }
    /// <summary>Whether recomputation is intentionally frozen.</summary>
    public bool IsLocked { get; internal set; }
    /// <summary>Whether an input changed since the last successful calculation.</summary>
    public bool IsStale => Snapshot.YColumn.ModifiedUtc != Snapshot.Provenance.YVersionUtc ||
        Snapshot.XColumn?.ModifiedUtc != Snapshot.Provenance.XVersionUtc;

    /// <summary>A human-readable result label including calculation time and frozen/stale state.</summary>
    public string DisplayLabel => string.Create(CultureInfo.InvariantCulture,
        $"{Snapshot.Report.Title} · {Snapshot.Provenance.CreatedUtc:HH:mm:ss} [{(IsLocked ? "Frozen" : IsStale ? "Stale" : "Current")}]");

    internal AnalysisEntry(PreparedAnalysis snapshot, Guid? id = null) { Snapshot = snapshot; Id = id ?? Guid.NewGuid(); }
}

public sealed partial class PlotforgeSession
{
    private readonly List<AnalysisEntry> _analyses = [];

    /// <summary>Analysis results in this session, in creation order.</summary>
    public IReadOnlyList<AnalysisEntry> Analyses => _analyses.AsReadOnly();

    /// <summary>Prepares a report without changing project state. Masked cells are represented as missing observations.</summary>
    public static PreparedAnalysis PrepareAnalysis(Worksheet worksheet, ColumnBase yColumn, AnalysisOperation operation,
        ColumnBase? xColumn = null, double parameter = 5, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(worksheet);
        ArgumentNullException.ThrowIfNull(yColumn);
        if (!double.IsFinite(parameter)) throw new ArgumentOutOfRangeException(nameof(parameter));
        if (!worksheet.Columns.Contains(yColumn) || (xColumn != null && !worksheet.Columns.Contains(xColumn)))
            throw new ArgumentException("Select columns from the analysis worksheet.", nameof(yColumn));
        DateTime yVersion = yColumn.ModifiedUtc;
        DateTime? xVersion = xColumn?.ModifiedUtc;
        var context = new WorksheetExpressionContext(worksheet);
        var y = context.GetColumnData(null, yColumn.Name, null).ToArray();
        var x = xColumn == null ? Enumerable.Range(1, y.Length).Select(index => (double)index).ToArray()
            : context.GetColumnData(null, xColumn.Name, null).ToArray();
        for (int i = 0; i < y.Length; i++) if (yColumn.Mask.IsMasked(i)) y[i] = double.NaN;
        if (xColumn != null) for (int i = 0; i < x.Length; i++) if (xColumn.Mask.IsMasked(i)) x[i] = double.NaN;
        string hash = Fingerprint(x, y);
        if (operation is AnalysisOperation.LinearFit or AnalysisOperation.GaussianFit)
        {
            if (x.Length != y.Length) throw new ArgumentException("Fit columns must have equal lengths.", nameof(xColumn));
            var keep = new bool[y.Length];
            for (int i = 0; i < keep.Length; i++) keep[i] = !double.IsNaN(x[i]) && !double.IsNaN(y[i]);
            var filtered = DataTools.ExtractRows([x, y], keep); x = filtered[0]; y = filtered[1];
        }
        var report = AnalysisRunner.Run(operation, x, y, parameter, cancellationToken);
        if (yColumn.ModifiedUtc != yVersion || xColumn?.ModifiedUtc != xVersion)
            throw new InvalidOperationException("Source data changed during analysis; run it again.");
        var provenance = new AnalysisProvenance(worksheet.Id, yColumn.Id, xColumn?.Id, hash,
            yVersion, xVersion, DateTime.UtcNow, operation, parameter, "0.1.0");
        string recipe = string.Create(CultureInfo.InvariantCulture, $"Operation: {operation}; parameter: {parameter:G17}; source: {worksheet.Name}/{yColumn.Name}");
        report = report with { Notes = report.Notes.Concat([recipe, "Input SHA-256: " + hash,
            string.Create(CultureInfo.InvariantCulture, $"Created (UTC): {provenance.CreatedUtc:O}; app: {provenance.AppVersion}"),
            string.Create(CultureInfo.InvariantCulture, $"Input revisions (UTC): Y={yVersion:O}; X={xVersion:O}"),
            "Input values are retained in the project; recalculation is explicit."]).ToArray() };
        return new(worksheet, yColumn, xColumn, report, provenance);
    }

    /// <summary>Registers a prepared result in the shared undo/audit stream; rejects outdated snapshots.</summary>
    public AnalysisEntry AddAnalysis(PreparedAnalysis prepared)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        if (!EnumerateWorksheets(Project.RootFolder).Contains(prepared.Worksheet) ||
            prepared.Provenance.SheetId != prepared.Worksheet.Id || prepared.Provenance.YColumnId != prepared.YColumn.Id ||
            prepared.Provenance.XColumnId != prepared.XColumn?.Id)
            throw new ArgumentException("Prepared analysis identities must belong to this project.", nameof(prepared));
        var entry = new AnalysisEntry(prepared);
        if (entry.IsStale) throw new InvalidOperationException("Source data changed after preview. Recompute before applying.");
        var command = new AddAnalysisCommand(_analyses, entry, PersistAnalyses);
        Commands.Execute(command);
        Audit.Append(Environment.UserName, "Analyze", command.ToScript(), prepared.Provenance.InputHash);
        return entry;
    }

    /// <summary>Runs an analysis synchronously and records its result. Desktop clients should prepare on a worker first.</summary>
    public AnalysisEntry Analyze(Worksheet worksheet, ColumnBase yColumn, AnalysisOperation operation,
        ColumnBase? xColumn = null, double parameter = 5, CancellationToken cancellationToken = default) =>
        AddAnalysis(PrepareAnalysis(worksheet, yColumn, operation, xColumn, parameter, cancellationToken));

    /// <summary>Recalculates every stale, unlocked result as a single undoable operation.</summary>
    public void RecalculateAll(CancellationToken cancellationToken = default)
    {
        var replacements = new List<(AnalysisEntry Entry, PreparedAnalysis Before, PreparedAnalysis After)>();
        foreach (var entry in _analyses)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.IsLocked || !entry.IsStale) continue;
            var source = entry.Snapshot;
            var after = PrepareAnalysis(source.Worksheet, source.YColumn, source.Provenance.Operation,
                source.XColumn, source.Provenance.Parameter, cancellationToken);
            replacements.Add((entry, source, after));
        }
        if (replacements.Count == 0) return;
        var command = new RecalculateAnalysisCommand(replacements, PersistAnalyses);
        Commands.Execute(command);
        Audit.Append(Environment.UserName, "RecalculateAll", command.ToScript(), "");
    }

    /// <summary>Locks or unlocks a result through the command stream.</summary>
    public void SetAnalysisLocked(AnalysisEntry entry, bool locked)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!_analyses.Contains(entry)) throw new ArgumentException("Analysis does not belong to this session.", nameof(entry));
        Commands.Execute(new LockAnalysisCommand(entry, locked, PersistAnalyses));
        Audit.Append(Environment.UserName, "SetAnalysisLocked", string.Create(CultureInfo.InvariantCulture, $"Analysis {entry.Id}: locked={locked}"), "");
    }

    /// <summary>Applies a worker-prepared recalculation through the shared command stream.</summary>
    public void ApplyRecalculation(AnalysisEntry entry, PreparedAnalysis prepared)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(prepared);
        if (!_analyses.Contains(entry) || entry.IsLocked) throw new InvalidOperationException("Select an unlocked session result.");
        if (entry.Snapshot.YColumn != prepared.YColumn || entry.Snapshot.XColumn != prepared.XColumn || new AnalysisEntry(prepared).IsStale)
            throw new InvalidOperationException("The recipe or source data changed; calculate again.");
        Commands.Execute(new RecalculateAnalysisCommand([(entry, entry.Snapshot, prepared)], PersistAnalyses));
        Audit.Append(Environment.UserName, "RecalculateAnalysis", prepared.Report.Title, prepared.Provenance.InputHash);
    }

    private static string Fingerprint(double[] x, double[] y)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(MemoryMarshal.AsBytes(x.AsSpan())); hash.AppendData(MemoryMarshal.AsBytes(y.AsSpan()));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private sealed class AddAnalysisCommand(List<AnalysisEntry> entries, AnalysisEntry entry, Action persist) : ICommand
    {
        public string Description => "Analyze: " + entry.Snapshot.Report.Title;
        public void Do() { entries.Add(entry); persist(); }
        public void Undo() { entries.Remove(entry); persist(); }
        public bool TryMerge(ICommand nextCommand) => false;
        public string ToScript() => string.Create(CultureInfo.InvariantCulture,
            $"Analyze({entry.Snapshot.Provenance.Operation}, y={entry.Snapshot.Provenance.YColumnId}, x={entry.Snapshot.Provenance.XColumnId}, parameter={entry.Snapshot.Provenance.Parameter:G17})");
    }

    private sealed class RecalculateAnalysisCommand(List<(AnalysisEntry Entry, PreparedAnalysis Before, PreparedAnalysis After)> replacements, Action persist) : ICommand
    {
        public string Description => "Recalculate analyses";
        public void Do() { foreach (var (entry, _, after) in replacements) entry.Snapshot = after; persist(); }
        public void Undo() { foreach (var (entry, before, _) in replacements) entry.Snapshot = before; persist(); }
        public bool TryMerge(ICommand nextCommand) => false;
        public string ToScript() => "RecalculateAll()";
    }

    private sealed class LockAnalysisCommand(AnalysisEntry entry, bool locked, Action persist) : ICommand
    {
        private readonly bool _before = entry.IsLocked;
        public string Description => locked ? "Lock analysis" : "Unlock analysis";
        public void Do() { entry.IsLocked = locked; persist(); }
        public void Undo() { entry.IsLocked = _before; persist(); }
        public bool TryMerge(ICommand nextCommand) => false;
        public string ToScript() => string.Create(CultureInfo.InvariantCulture, $"SetAnalysisLocked({entry.Id}, {locked})");
    }
}
