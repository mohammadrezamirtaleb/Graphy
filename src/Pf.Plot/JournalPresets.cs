using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pf.Core;

namespace Pf.Plot;

public enum JournalPreset
{
    Nature,
    Science,
    IEEE,
    Cell,
    ACS,
    APS,
    A4,
    Letter,
    Slide16x9
}

public enum JournalColumnWidth
{
    OneColumn,
    OneAndHalfColumn,
    TwoColumn
}

public class JournalDimension
{
    public string JournalName { get; }
    public double WidthMm { get; }
    public double HeightMm { get; }
    public double MinFontSizePt { get; }
    public double MaxFontSizePt { get; }
    public string RecommendedFont { get; }

    public double WidthPt => WidthMm / 25.4 * 72.0;
    public double HeightPt => HeightMm / 25.4 * 72.0;

    public JournalDimension(string journalName, double widthMm, double heightMm, double minFontPt = 5.0, double maxFontPt = 9.0, string recommendedFont = "Arial")
    {
        JournalName = journalName ?? throw new ArgumentNullException(nameof(journalName));
        WidthMm = widthMm;
        HeightMm = heightMm;
        MinFontSizePt = minFontPt;
        MaxFontSizePt = maxFontPt;
        RecommendedFont = recommendedFont;
    }

    public (float WidthPx, float HeightPx) ToPixels(float dpi = 300f)
    {
        float wPx = (float)(WidthMm / 25.4 * dpi);
        float hPx = (float)(HeightMm / 25.4 * dpi);
        return (wPx, hPx);
    }

    public static JournalDimension Get(JournalPreset preset, JournalColumnWidth columns = JournalColumnWidth.OneColumn)
    {
        return preset switch
        {
            JournalPreset.Nature => columns switch
            {
                JournalColumnWidth.OneAndHalfColumn => new JournalDimension("Nature (1.5-col)", 120.0, 100.0, 5.0, 8.0, "Arial"),
                JournalColumnWidth.TwoColumn => new JournalDimension("Nature (2-col)", 180.0, 120.0, 5.0, 8.0, "Arial"),
                _ => new JournalDimension("Nature (1-col)", 89.0, 75.0, 5.0, 8.0, "Arial")
            },

            JournalPreset.Science => columns switch
            {
                JournalColumnWidth.OneAndHalfColumn => new JournalDimension("Science (2-col)", 120.0, 100.0, 6.0, 9.0, "Arial"),
                JournalColumnWidth.TwoColumn => new JournalDimension("Science (full-page)", 175.0, 120.0, 6.0, 9.0, "Arial"),
                _ => new JournalDimension("Science (1-col)", 55.0, 60.0, 6.0, 9.0, "Arial")
            },

            JournalPreset.IEEE => columns switch
            {
                JournalColumnWidth.TwoColumn => new JournalDimension("IEEE (2-col)", 181.0, 120.0, 6.0, 10.0, "Times New Roman"),
                _ => new JournalDimension("IEEE (1-col)", 88.9, 75.0, 6.0, 10.0, "Times New Roman")
            },

            JournalPreset.Cell => columns switch
            {
                JournalColumnWidth.OneAndHalfColumn => new JournalDimension("Cell (1.5-col)", 114.0, 95.0, 5.0, 8.0, "Arial"),
                JournalColumnWidth.TwoColumn => new JournalDimension("Cell (2-col)", 174.0, 120.0, 5.0, 8.0, "Arial"),
                _ => new JournalDimension("Cell (1-col)", 85.0, 75.0, 5.0, 8.0, "Arial")
            },

            JournalPreset.ACS => columns switch
            {
                JournalColumnWidth.TwoColumn => new JournalDimension("ACS (2-col)", 177.0, 120.0, 6.0, 9.0, "Helvetica"),
                _ => new JournalDimension("ACS (1-col)", 84.0, 75.0, 6.0, 9.0, "Helvetica")
            },

            JournalPreset.APS => columns switch
            {
                JournalColumnWidth.TwoColumn => new JournalDimension("APS (2-col)", 178.0, 120.0, 6.0, 9.5, "Times New Roman"),
                _ => new JournalDimension("APS (1-col)", 86.0, 75.0, 6.0, 9.5, "Times New Roman")
            },

            JournalPreset.A4 => new JournalDimension("A4 Landscape", 297.0, 210.0, 8.0, 14.0, "Arial"),
            JournalPreset.Letter => new JournalDimension("US Letter Landscape", 279.4, 215.9, 8.0, 14.0, "Arial"),
            JournalPreset.Slide16x9 => new JournalDimension("Widescreen 16:9", 338.7, 190.5, 12.0, 24.0, "Arial"),
            _ => new JournalDimension("Standard", 89.0, 75.0, 5.0, 8.0, "Arial")
        };
    }
}

public class FontSizeLintWarning
{
    public string ElementName { get; }
    public double ActualSizePt { get; }
    public double AllowedMinPt { get; }
    public double AllowedMaxPt { get; }
    public string Message { get; }

    public FontSizeLintWarning(string elementName, double actualSizePt, double allowedMinPt, double allowedMaxPt, string message)
    {
        ElementName = elementName ?? throw new ArgumentNullException(nameof(elementName));
        ActualSizePt = actualSizePt;
        AllowedMinPt = allowedMinPt;
        AllowedMaxPt = allowedMaxPt;
        Message = message ?? throw new ArgumentNullException(nameof(message));
    }
}

public static class FontSizeLinter
{
    public static IReadOnlyList<FontSizeLintWarning> Lint(GraphModel graph, JournalDimension dimension)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(dimension);

        var warnings = new List<FontSizeLintWarning>();

        // Check axis titles & tick labels across all layers
        foreach (var layer in graph.Layers)
        {
            CheckAxis(layer.BottomAxis, "Bottom Axis", dimension, warnings);
            CheckAxis(layer.LeftAxis, "Left Axis", dimension, warnings);
            if (layer.TopAxis != null) CheckAxis(layer.TopAxis, "Top Axis", dimension, warnings);
            if (layer.RightAxis != null) CheckAxis(layer.RightAxis, "Right Axis", dimension, warnings);
        }

        // Check text annotations
        foreach (var ann in graph.Annotations.OfType<TextAnnotation>())
        {
            if (ann.FontSize < dimension.MinFontSizePt)
            {
                warnings.Add(new FontSizeLintWarning(
                    $"Annotation '{ann.Name}'", ann.FontSize, dimension.MinFontSizePt, dimension.MaxFontSizePt,
                    string.Format(CultureInfo.InvariantCulture, "Font size {0:F1} pt is below {1} minimum {2:F1} pt.", ann.FontSize, dimension.JournalName, dimension.MinFontSizePt)));
            }
        }

        return warnings;
    }

    private static void CheckAxis(Axis axis, string axisName, JournalDimension dimension, List<FontSizeLintWarning> warnings)
    {
        if (axis.TitleFontSize < dimension.MinFontSizePt)
        {
            warnings.Add(new FontSizeLintWarning(
                $"{axisName} Title", axis.TitleFontSize, dimension.MinFontSizePt, dimension.MaxFontSizePt,
                string.Format(CultureInfo.InvariantCulture, "{0} title font size {1:F1} pt is below {2} minimum {3:F1} pt.", axisName, axis.TitleFontSize, dimension.JournalName, dimension.MinFontSizePt)));
        }

        if (axis.TickLabelFontSize < dimension.MinFontSizePt)
        {
            warnings.Add(new FontSizeLintWarning(
                $"{axisName} Tick Labels", axis.TickLabelFontSize, dimension.MinFontSizePt, dimension.MaxFontSizePt,
                string.Format(CultureInfo.InvariantCulture, "{0} tick label font size {1:F1} pt is below {2} minimum {3:F1} pt.", axisName, axis.TickLabelFontSize, dimension.JournalName, dimension.MinFontSizePt)));
        }
    }
}

public class ApplyJournalPresetCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly JournalDimension _dimension;
    private readonly double _oldWidthMm;
    private readonly double _oldHeightMm;

    public string Description => $"Apply journal size {_dimension.JournalName} to {_graph.Name}";

    public ApplyJournalPresetCommand(GraphModel graph, JournalDimension dimension)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _dimension = dimension ?? throw new ArgumentNullException(nameof(dimension));

        _oldWidthMm = graph.PhysicalWidthMm;
        _oldHeightMm = graph.PhysicalHeightMm;
    }

    public void Do()
    {
        _graph.PhysicalWidthMm = _dimension.WidthMm;
        _graph.PhysicalHeightMm = _dimension.HeightMm;
    }

    public void Undo()
    {
        _graph.PhysicalWidthMm = _oldWidthMm;
        _graph.PhysicalHeightMm = _oldHeightMm;
    }

    public void Redo() => Do();

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is GraphModel targetGraph)
        {
            return new ApplyJournalPresetCommand(targetGraph, _dimension);
        }
        return null;
    }

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.journal_size(graph='{0}', preset='{1}', w_mm={2:F1}, h_mm={3:F1})",
            _graph.Name,
            _dimension.JournalName,
            _dimension.WidthMm,
            _dimension.HeightMm);
    }
}
