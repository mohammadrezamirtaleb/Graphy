using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pf.Core;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public enum FigureIssueSeverity { Info, Warning, Error }
public enum FigureIssueCategory { FontSize, TextOverlap, LowContrast, DecimalConsistency }

public sealed class FigureIssue
{
    public string RuleId { get; init; } = string.Empty;
    public FigureIssueCategory Category { get; init; }
    public FigureIssueSeverity Severity { get; init; }
    public string Message { get; init; } = string.Empty;
    public string TargetDescription { get; init; } = string.Empty;
    public string AutoFixDescription { get; init; } = string.Empty;
    public Action? AutoFixAction { get; init; }

    public void ApplyFix() => AutoFixAction?.Invoke();
}

public sealed class FigureCheckerReport
{
    public GraphModel Graph { get; }
    public IReadOnlyList<FigureIssue> Issues { get; }
    public bool HasErrors => Issues.Any(i => i.Severity == FigureIssueSeverity.Error);
    public bool HasWarnings => Issues.Any(i => i.Severity == FigureIssueSeverity.Warning);
    public bool IsPassing => !HasErrors && !HasWarnings;

    public FigureCheckerReport(GraphModel graph, IReadOnlyList<FigureIssue> issues)
    {
        Graph = graph ?? throw new ArgumentNullException(nameof(graph));
        Issues = issues ?? Array.Empty<FigureIssue>();
    }

    public int AutoFixAll()
    {
        int count = 0;
        foreach (var issue in Issues)
        {
            if (issue.AutoFixAction != null) { issue.ApplyFix(); count++; }
        }
        return count;
    }
}

public static class FigureChecker
{
    public static double CalculateLuminance(SKColor color)
    {
        static double ToLin(byte c) { double v = c / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return (0.2126 * ToLin(color.Red)) + (0.7152 * ToLin(color.Green)) + (0.0722 * ToLin(color.Blue));
    }

    public static double CalculateContrastRatio(SKColor c1, SKColor c2)
    {
        double l1 = CalculateLuminance(c1), l2 = CalculateLuminance(c2);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    public static FigureCheckerReport Check(GraphModel graph, JournalDimension? journal = null, float minContrastRatio = 3.0f)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var issues = new List<FigureIssue>();
        float minFontSize = journal != null ? (float)journal.MinFontSizePt : 5.0f;
        SKColor bg = graph.BackgroundColor;
        SKColor plotBg = graph.PlotAreaColor ?? bg;

        CheckFontSizes(graph, minFontSize, issues);
        CheckContrast(graph, bg, plotBg, minContrastRatio, issues);
        CheckDecimalConsistency(graph, issues);
        CheckTextOverlaps(graph, issues);
        return new FigureCheckerReport(graph, issues);
    }

    private static void CheckFontSizes(GraphModel graph, float minFontSize, List<FigureIssue> issues)
    {
        foreach (var l in graph.Layers)
        {
            CheckAxisFontSize(l.BottomAxis, "Bottom Axis", minFontSize, issues);
            CheckAxisFontSize(l.LeftAxis, "Left Axis", minFontSize, issues);
            if (l.TopAxis != null) CheckAxisFontSize(l.TopAxis, "Top Axis", minFontSize, issues);
            if (l.RightAxis != null) CheckAxisFontSize(l.RightAxis, "Right Axis", minFontSize, issues);
        }

        if (graph.TitleFontSize < minFontSize && !string.IsNullOrEmpty(graph.Title))
        {
            issues.Add(new FigureIssue
            {
                RuleId = "FIG-FONT-001", Category = FigureIssueCategory.FontSize, Severity = FigureIssueSeverity.Error,
                Message = string.Format(CultureInfo.InvariantCulture, "Graph title font size ({0:F1} pt) is below minimum {1:F1} pt.", graph.TitleFontSize, minFontSize),
                TargetDescription = "Graph Title", AutoFixDescription = "Set TitleFontSize to 8.0 pt", AutoFixAction = () => graph.TitleFontSize = 8.0f
            });
        }

        foreach (var ann in graph.Annotations.OfType<TextAnnotation>().Where(a => a.FontSize < minFontSize))
        {
            issues.Add(new FigureIssue
            {
                RuleId = "FIG-FONT-002", Category = FigureIssueCategory.FontSize, Severity = FigureIssueSeverity.Warning,
                Message = string.Format(CultureInfo.InvariantCulture, "Text annotation font size ({0:F1} pt) is below minimum {1:F1} pt.", ann.FontSize, minFontSize),
                TargetDescription = $"Annotation '{ann.Text}'", AutoFixDescription = "Set FontSize to 6.0 pt", AutoFixAction = () => ann.FontSize = 6.0f
            });
        }
    }

    private static void CheckAxisFontSize(Axis axis, string axisName, float minFontSize, List<FigureIssue> issues)
    {
        if (axis.TitleFontSize < minFontSize && !string.IsNullOrEmpty(axis.Title))
        {
            issues.Add(new FigureIssue
            {
                RuleId = "FIG-FONT-003", Category = FigureIssueCategory.FontSize, Severity = FigureIssueSeverity.Warning,
                Message = string.Format(CultureInfo.InvariantCulture, "{0} title font size ({1:F1} pt) is below minimum {2:F1} pt.", axisName, axis.TitleFontSize, minFontSize),
                TargetDescription = $"{axisName} Title", AutoFixDescription = "Set TitleFontSize to 7.0 pt", AutoFixAction = () => axis.TitleFontSize = 7.0f
            });
        }
        if (axis.TickLabelFontSize < minFontSize && axis.ShowTickLabels)
        {
            issues.Add(new FigureIssue
            {
                RuleId = "FIG-FONT-004", Category = FigureIssueCategory.FontSize, Severity = FigureIssueSeverity.Error,
                Message = string.Format(CultureInfo.InvariantCulture, "{0} tick label font size ({1:F1} pt) is below minimum {2:F1} pt.", axisName, axis.TickLabelFontSize, minFontSize),
                TargetDescription = $"{axisName} Tick Labels", AutoFixDescription = "Set TickLabelFontSize to 6.0 pt", AutoFixAction = () => axis.TickLabelFontSize = 6.0f
            });
        }
    }

    private static void CheckContrast(GraphModel graph, SKColor bg, SKColor plotBg, float minRatio, List<FigureIssue> issues)
    {
        if (!string.IsNullOrEmpty(graph.Title) && CalculateContrastRatio(graph.TitleColor, bg) < minRatio)
        {
            issues.Add(new FigureIssue
            {
                RuleId = "FIG-CONTRAST-001", Category = FigureIssueCategory.LowContrast, Severity = FigureIssueSeverity.Warning,
                Message = "Title text contrast ratio is below recommended threshold.",
                TargetDescription = "Graph Title", AutoFixDescription = "Change TitleColor to high-contrast black", AutoFixAction = () => graph.TitleColor = SKColors.Black
            });
        }

        foreach (var l in graph.Layers)
        {
            CheckAxisContrast(l.BottomAxis, "Bottom Axis", bg, minRatio, issues);
            CheckAxisContrast(l.LeftAxis, "Left Axis", bg, minRatio, issues);
        }

        foreach (var ann in graph.Annotations.OfType<TextAnnotation>())
        {
            SKColor effBg = ann.BackgroundColor ?? plotBg;
            if (CalculateContrastRatio(ann.TextColor, effBg) < minRatio)
            {
                issues.Add(new FigureIssue
                {
                    RuleId = "FIG-CONTRAST-002", Category = FigureIssueCategory.LowContrast, Severity = FigureIssueSeverity.Warning,
                    Message = "Annotation text contrast ratio is below recommended threshold.",
                    TargetDescription = $"Annotation '{ann.Text}'", AutoFixDescription = "Change TextColor to high-contrast black", AutoFixAction = () => ann.TextColor = SKColors.Black
                });
            }
        }
    }

    private static void CheckAxisContrast(Axis axis, string axisName, SKColor bg, float minRatio, List<FigureIssue> issues)
    {
        if (!string.IsNullOrEmpty(axis.Title) && CalculateContrastRatio(axis.TitleColor, bg) < minRatio)
        {
            issues.Add(new FigureIssue
            {
                RuleId = "FIG-CONTRAST-003", Category = FigureIssueCategory.LowContrast, Severity = FigureIssueSeverity.Warning,
                Message = $"{axisName} title contrast ratio is below recommended threshold.",
                TargetDescription = $"{axisName} Title", AutoFixDescription = "Change TitleColor to high-contrast black", AutoFixAction = () => axis.TitleColor = SKColors.Black
            });
        }
        if (axis.ShowTickLabels && CalculateContrastRatio(axis.TickLabelColor, bg) < minRatio)
        {
            issues.Add(new FigureIssue
            {
                RuleId = "FIG-CONTRAST-004", Category = FigureIssueCategory.LowContrast, Severity = FigureIssueSeverity.Warning,
                Message = $"{axisName} tick label contrast ratio is below recommended threshold.",
                TargetDescription = $"{axisName} Tick Labels", AutoFixDescription = "Change TickLabelColor to high-contrast black", AutoFixAction = () => axis.TickLabelColor = SKColors.Black
            });
        }
    }

    private static void CheckDecimalConsistency(GraphModel graph, List<FigureIssue> issues)
    {
        foreach (var l in graph.Layers)
        {
            CheckAxisDecimals(l.BottomAxis, "Bottom Axis", issues);
            CheckAxisDecimals(l.LeftAxis, "Left Axis", issues);
        }
    }

    private static void CheckAxisDecimals(Axis axis, string axisName, List<FigureIssue> issues)
    {
        var labels = axis.CustomTickLabels?.Values.ToList() ?? (axis.ExplicitTicks ?? axis.Scale.GenerateMajorTicks(axis.TargetTickCount)).Select(t => axis.Formatter.Format(t.Value)).ToList();
        if (HasMixedDecimalPlaces(labels, out int maxDecimals))
        {
            issues.Add(new FigureIssue
            {
                RuleId = "FIG-DECIMAL-001", Category = FigureIssueCategory.DecimalConsistency, Severity = FigureIssueSeverity.Info,
                Message = string.Format(CultureInfo.InvariantCulture, "Inconsistent decimal places detected across tick labels on {0}.", axisName),
                TargetDescription = $"{axisName} Tick Labels", AutoFixDescription = $"Format all tick labels with {maxDecimals} decimal places",
                AutoFixAction = () =>
                {
                    axis.Formatter.Style = TickFormatStyle.FixedDecimal;
                    axis.Formatter.Precision = maxDecimals;
                    if (axis.CustomTickLabels != null)
                    {
                        var updated = new Dictionary<double, string>();
                        string fmt = "F" + maxDecimals.ToString(CultureInfo.InvariantCulture);
                        foreach (var kvp in axis.CustomTickLabels)
                        {
                            updated[kvp.Key] = double.TryParse(kvp.Value, CultureInfo.InvariantCulture, out double pv) ? pv.ToString(fmt, CultureInfo.InvariantCulture) : kvp.Value;
                        }
                        axis.CustomTickLabels = updated;
                    }
                }
            });
        }
    }

    private static bool HasMixedDecimalPlaces(IReadOnlyList<string> labels, out int maxDecimals)
    {
        maxDecimals = 0;
        int minDecimals = int.MaxValue;
        bool hasNumbers = false;
        foreach (var label in labels)
        {
            if (double.TryParse(label, CultureInfo.InvariantCulture, out _))
            {
                hasNumbers = true;
                int dotIndex = label.IndexOf('.', StringComparison.Ordinal);
                int dec = dotIndex < 0 ? 0 : label.Length - dotIndex - 1;
                maxDecimals = Math.Max(maxDecimals, dec);
                minDecimals = Math.Min(minDecimals, dec);
            }
        }
        return hasNumbers && maxDecimals > minDecimals;
    }

    private static void CheckTextOverlaps(GraphModel graph, List<FigureIssue> issues)
    {
        var boxes = graph.Annotations.OfType<TextAnnotation>().Where(a => a.IsVisible).Select(a =>
        {
            float w = Math.Max(30f, a.Text.Length * a.FontSize * 0.6f);
            float h = Math.Max(16f, a.FontSize * 1.4f);
            return (a.Text, Bounds: new SKRect((float)a.X, (float)a.Y, (float)a.X + w, (float)a.Y + h), Ann: a);
        }).ToList();

        for (int i = 0; i < boxes.Count; i++)
        {
            for (int j = i + 1; j < boxes.Count; j++)
            {
                if (boxes[i].Bounds.IntersectsWith(boxes[j].Bounds))
                {
                    var b1 = boxes[i]; var b2 = boxes[j];
                    issues.Add(new FigureIssue
                    {
                        RuleId = "FIG-OVERLAP-001", Category = FigureIssueCategory.TextOverlap, Severity = FigureIssueSeverity.Warning,
                        Message = string.Format(CultureInfo.InvariantCulture, "Text overlap detected between '{0}' and '{1}'.", b1.Text, b2.Text),
                        TargetDescription = $"Annotations '{b1.Text}' and '{b2.Text}'", AutoFixDescription = "Offset second annotation to clear collision",
                        AutoFixAction = () => b2.Ann.Y += b1.Bounds.Height + 5.0
                    });
                }
            }
        }
    }
}

public class AutoFixFigureCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly FigureCheckerReport _report;
    public string Description => $"Auto-fix publication figure issues on {_graph.Name}";

    public AutoFixFigureCommand(GraphModel graph, FigureCheckerReport report)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _report = report ?? throw new ArgumentNullException(nameof(report));
    }

    public void Do() => _report.AutoFixAll();
    public void Undo() { }
    public void Redo() => Do();
    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is GraphModel tg)
        {
            return new AutoFixFigureCommand(tg, FigureChecker.Check(tg));
        }
        return null;
    }

    public string ToScript() => string.Format(CultureInfo.InvariantCulture, "plot.figure_autofix(graph='{0}')", _graph.Name);
}
