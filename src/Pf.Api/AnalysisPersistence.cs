using System.Text.Json;
using System.Text.Json.Serialization;
using Pf.Analysis;
using Pf.Data;
using Pf.Expr;

namespace Pf.Api;

public sealed partial class PlotforgeSession
{
    partial void OnProjectAttached() => RestoreAnalysisState();
    private const string AnalysesSettingKey = "Plotforge.Analyses.v1";
    private static readonly JsonSerializerOptions AnalysisJsonOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    private void PersistAnalyses()
    {
        Project.Touch();
        if (_analyses.Count == 0) { Project.Settings.Remove(AnalysesSettingKey); return; }
        var stored = _analyses.Select(entry => new StoredAnalysis(entry.Id, entry.Snapshot.Report, entry.Snapshot.Provenance, entry.IsLocked)).ToArray();
        Project.Settings[AnalysesSettingKey] = JsonSerializer.Serialize(stored, AnalysisJsonOptions);
    }

    private void RestoreAnalysisState()
    {
        var sheets = EnumerateWorksheets(Project.RootFolder).ToDictionary(sheet => sheet.Id);
        if (Project.Settings.TryGetValue(AnalysesSettingKey, out string? text))
        {
            var stored = JsonSerializer.Deserialize<StoredAnalysis[]>(text, AnalysisJsonOptions)
                ?? throw new InvalidDataException("Invalid saved analysis state.");
            var ids = new HashSet<Guid>();
            foreach (var item in stored)
            {
                if (item.Id == Guid.Empty || !ids.Add(item.Id) || !sheets.TryGetValue(item.Provenance.SheetId, out var sheet))
                    throw new InvalidDataException("Saved analysis has an invalid identity or worksheet.");
                var y = sheet.Columns.SingleOrDefault(column => column.Id == item.Provenance.YColumnId)
                    ?? throw new InvalidDataException("Saved analysis Y column is missing.");
                var x = item.Provenance.XColumnId.HasValue ? sheet.Columns.SingleOrDefault(column => column.Id == item.Provenance.XColumnId.Value)
                    ?? throw new InvalidDataException("Saved analysis X column is missing.") : null;
                if (!Enum.IsDefined(item.Provenance.Operation)) throw new InvalidDataException("Unknown saved analysis operation.");
                _analyses.Add(new AnalysisEntry(new PreparedAnalysis(sheet, y, x, item.Report, item.Provenance), item.Id) { IsLocked = item.IsLocked });
            }
        }
        var columns = sheets.Values.SelectMany(sheet => sheet.Columns).OfType<TextColumn>().ToDictionary(column => column.Id);
        foreach (var target in columns.Values)
        {
            if (!target.UserParameters.TryGetValue(SmartRuleKey, out string? expression)) continue;
            if (!target.UserParameters.TryGetValue(SmartSourceKey, out string? sourceText) || !Guid.TryParse(sourceText, out var sourceId) ||
                !columns.TryGetValue(sourceId, out var source)) throw new InvalidDataException("Saved Smart Formula source is missing.");
            _textLinks[target] = new SmartTextLink(source, target, SmartTextRule.Parse(expression));
        }
        // Validate the whole graph before subscribing to any source events.
        foreach (var target in _textLinks.Keys)
        {
            var seen = new HashSet<TextColumn>(); var cursor = target;
            while (_textLinks.TryGetValue(cursor, out var link))
            {
                if (!seen.Add(cursor)) throw new InvalidDataException("Saved Smart Formulas contain a cycle.");
                cursor = link.Source;
            }
        }
        foreach (var link in _textLinks.Values) link.Attach(false);
    }

    private sealed record StoredAnalysis(Guid Id, AnalysisReport Report, AnalysisProvenance Provenance, bool IsLocked);
}
