using Pf.Core;
using Pf.Data;
using Pf.Expr;

namespace Pf.Api;

public sealed partial class PlotforgeSession
{
    private const string SmartSourceKey = "Plotforge.SmartSource.v1";
    private const string SmartRuleKey = "Plotforge.SmartRule.v1";
    private readonly Dictionary<TextColumn, SmartTextLink> _textLinks = [];

    /// <summary>Sets an editable, live-updating text rule through the undo stream. Links are stored in versioned column metadata.</summary>
    public void SetSmartFormula(Worksheet sheet, TextColumn source, TextColumn target, string expression)
    {
        ArgumentNullException.ThrowIfNull(sheet); ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(target);
        if (!EnumerateWorksheets(Project.RootFolder).Contains(sheet)) throw new ArgumentException("Worksheet does not belong to this project.", nameof(sheet));
        if (!sheet.Columns.Contains(source) || !sheet.Columns.Contains(target)) throw new ArgumentException("Select source and target from the same worksheet.", nameof(sheet));
        var visited = new HashSet<TextColumn> { target };
        var cursor = source;
        while (true)
        {
            if (!visited.Add(cursor)) throw new InvalidOperationException("Smart Formula would create a dependency cycle.");
            if (!_textLinks.TryGetValue(cursor, out var upstream)) break;
            cursor = upstream.Source;
        }
        var rule = SmartTextRule.Parse(expression);
        var command = new SetSmartTextCommand(_textLinks, new SmartTextLink(source, target, rule));
        Commands.Execute(command);
        Audit.Append(Environment.UserName, "SetSmartFormula", command.ToScript(), "");
    }

    private sealed class SmartTextLink(TextColumn source, TextColumn target, SmartTextRule rule)
    {
        public TextColumn Source { get; } = source;
        public TextColumn Target { get; } = target;
        public SmartTextRule Rule { get; } = rule;
        public void Refresh()
        {
            var output = new string[Source.RowCount];
            for (int i = 0; i < output.Length; i++) output[i] = Rule.Apply(Source[i]);
            Target.ReplaceValues(output);
        }
        private void OnChanged(object? sender, EventArgs e) => Refresh();
        public void Attach(bool refresh = true) { Source.DataChanged += OnChanged; if (refresh) Refresh(); }
        public void Detach() => Source.DataChanged -= OnChanged;
    }

    private sealed class SetSmartTextCommand : ICommand
    {
        private readonly Dictionary<TextColumn, SmartTextLink> _links;
        private readonly SmartTextLink _next;
        private readonly SmartTextLink? _before;
        private readonly string[] _values;
        private readonly string? _oldSource;
        private readonly string? _oldRule;
        public SetSmartTextCommand(Dictionary<TextColumn, SmartTextLink> links, SmartTextLink next)
        {
            _links = links; _next = next; _before = links.GetValueOrDefault(next.Target);
            _values = Enumerable.Range(0, next.Target.RowCount).Select(i => next.Target[i]).ToArray();
            _oldSource = next.Target.UserParameters.GetValueOrDefault(SmartSourceKey);
            _oldRule = next.Target.UserParameters.GetValueOrDefault(SmartRuleKey);
        }
        public string Description => "Set live Smart Formula";
        public void Do()
        {
            _links.GetValueOrDefault(_next.Target)?.Detach(); _links[_next.Target] = _next;
            _next.Target.UserParameters[SmartSourceKey] = _next.Source.Id.ToString("D");
            _next.Target.UserParameters[SmartRuleKey] = _next.Rule.ToExpression(); _next.Attach();
        }
        public void Undo()
        {
            _next.Detach(); _links.Remove(_next.Target);
            if (_oldSource == null) _next.Target.UserParameters.Remove(SmartSourceKey); else _next.Target.UserParameters[SmartSourceKey] = _oldSource;
            if (_oldRule == null) _next.Target.UserParameters.Remove(SmartRuleKey); else _next.Target.UserParameters[SmartRuleKey] = _oldRule;
            if (_before != null) { _links[_next.Target] = _before; _before.Attach(); }
            else _next.Target.ReplaceValues(_values);
        }
        public bool TryMerge(ICommand nextCommand) => false;
        public string ToScript() => "SetSmartFormula(" + System.Text.Json.JsonSerializer.Serialize(_next.Rule.ToExpression()) + ")";
    }
}
