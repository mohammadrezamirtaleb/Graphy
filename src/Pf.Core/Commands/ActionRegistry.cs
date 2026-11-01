using System;
using System.Collections.Generic;
using System.Linq;

namespace Pf.Core;

public class PaletteAction
{
    public string Id { get; }
    public string Title { get; }
    public string Category { get; }
    public string Shortcut { get; }
    public IReadOnlyList<string> Keywords { get; }
    public Action ExecuteAction { get; }
    public Func<bool>? CanExecuteFunc { get; }

    public PaletteAction(
        string id,
        string title,
        string category,
        Action executeAction,
        string shortcut = "",
        IEnumerable<string>? keywords = null,
        Func<bool>? canExecuteFunc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(executeAction);

        Id = id;
        Title = title;
        Category = string.IsNullOrWhiteSpace(category) ? "General" : category;
        ExecuteAction = executeAction;
        Shortcut = shortcut;
        Keywords = keywords != null ? [.. keywords] : [];
        CanExecuteFunc = canExecuteFunc;
    }

    public bool CanExecute => CanExecuteFunc?.Invoke() ?? true;

    public void Execute()
    {
        if (CanExecute)
        {
            ExecuteAction();
        }
    }
}

public class ActionRegistry
{
    private readonly Dictionary<string, PaletteAction> _actions = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<PaletteAction> Actions => _actions.Values;

    public void Register(PaletteAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _actions[action.Id] = action;
    }

    public bool Unregister(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return _actions.Remove(id);
    }

    public PaletteAction? Find(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _actions.TryGetValue(id, out var action);
        return action;
    }

    public IReadOnlyList<PaletteAction> Search(string query, int maxResults = 20)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return _actions.Values.Where(a => a.CanExecute).Take(maxResults).ToList();
        }

        string trimmed = query.Trim();
        var scoredList = new List<(PaletteAction Action, int Score)>();

        foreach (var action in _actions.Values)
        {
            if (!action.CanExecute) continue;

            int score = CalculateScore(action, trimmed);
            if (score > 0)
            {
                scoredList.Add((action, score));
            }
        }

        return scoredList
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Action.Title, StringComparer.OrdinalIgnoreCase)
            .Take(maxResults)
            .Select(x => x.Action)
            .ToList();
    }

    private static int CalculateScore(PaletteAction action, string query)
    {
        int score = 0;

        // Exact match
        if (string.Equals(action.Title, query, StringComparison.OrdinalIgnoreCase))
        {
            return 1000;
        }

        // Title starts with query
        if (action.Title.StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            score += 500;
        }
        // Category + Title starts with query
        else if ($"{action.Category}: {action.Title}".StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            score += 400;
        }
        // Whole word match in Title
        if (ContainsWord(action.Title, query))
        {
            score += 400;
        }
        // Substring match in Title
        else if (action.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            score += 250;
        }
        // Substring match in Category
        else if (action.Category.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            score += 100;
        }

        // Keyword matches
        foreach (var keyword in action.Keywords)
        {
            if (string.Equals(keyword, query, StringComparison.OrdinalIgnoreCase))
            {
                score += 150;
            }
            else if (keyword.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                score += 50;
            }
        }

        return score;
    }

    private static bool ContainsWord(string text, string word)
    {
        var parts = text.Split([' ', ':', '-', '/', '(', ')', '_'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Any(p => string.Equals(p, word, StringComparison.OrdinalIgnoreCase));
    }
}
