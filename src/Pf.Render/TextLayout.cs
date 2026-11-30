using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace Pf.Render;

public enum ScriptMode
{
    Normal,
    Subscript,
    Superscript
}

public sealed class TextRun
{
    public string Text { get; init; } = string.Empty;
    public ScriptMode Script { get; init; } = ScriptMode.Normal;
    public float SizeScale { get; init; } = 1f;
    public float BaselineOffsetScale { get; init; }
    public float Width { get; set; }
    public float Height { get; set; }
}

public sealed class TextLine
{
    public Collection<TextRun> Runs { get; } = [];
    public float Width { get; set; }
    public float Height { get; set; }
}

public static class RichTextParser
{
    private static readonly Dictionary<string, string> LatexSymbols = new(StringComparer.Ordinal)
    {
        ["\\alpha"] = "\u03B1",
        ["\\beta"] = "\u03B2",
        ["\\gamma"] = "\u03B3",
        ["\\delta"] = "\u03B4",
        ["\\epsilon"] = "\u03B5",
        ["\\zeta"] = "\u03B6",
        ["\\eta"] = "\u03B7",
        ["\\theta"] = "\u03B8",
        ["\\iota"] = "\u03B9",
        ["\\kappa"] = "\u03BA",
        ["\\lambda"] = "\u03BB",
        ["\\mu"] = "\u03BC",
        ["\\nu"] = "\u03BD",
        ["\\xi"] = "\u03BE",
        ["\\pi"] = "\u03C0",
        ["\\rho"] = "\u03C1",
        ["\\sigma"] = "\u03C3",
        ["\\tau"] = "\u03C4",
        ["\\upsilon"] = "\u03C5",
        ["\\phi"] = "\u03C6",
        ["\\chi"] = "\u03C7",
        ["\\psi"] = "\u03C8",
        ["\\omega"] = "\u03C9",

        ["\\Gamma"] = "\u0393",
        ["\\Delta"] = "\u0394",
        ["\\Theta"] = "\u0398",
        ["\\Lambda"] = "\u039B",
        ["\\Xi"] = "\u039E",
        ["\\Pi"] = "\u03A0",
        ["\\Sigma"] = "\u03A3",
        ["\\Upsilon"] = "\u03A5",
        ["\\Phi"] = "\u03A6",
        ["\\Psi"] = "\u03A8",
        ["\\Omega"] = "\u03A9",

        ["\\pm"] = "\u00B1",
        ["\\mp"] = "\u2213",
        ["\\times"] = "\u00D7",
        ["\\div"] = "\u00F7",
        ["\\cdot"] = "\u00B7",
        ["\\leq"] = "\u2264",
        ["\\le"] = "\u2264",
        ["\\geq"] = "\u2265",
        ["\\ge"] = "\u2265",
        ["\\neq"] = "\u2260",
        ["\\ne"] = "\u2260",
        ["\\approx"] = "\u2248",
        ["\\equiv"] = "\u2261",
        ["\\infty"] = "\u221E",
        ["\\partial"] = "\u2202",
        ["\\nabla"] = "\u2207",
        ["\\int"] = "\u222B",
        ["\\sum"] = "\u2211",
        ["\\prod"] = "\u220F",
        ["\\sqrt"] = "\u221A",
        ["\\degree"] = "\u00B0",
        ["\\deg"] = "\u00B0",
        ["\\circ"] = "\u00B0",
        ["\\hbar"] = "\u210F",
        ["\\AA"] = "\u00C5",
        ["\\angstrom"] = "\u00C5",
        ["\\micro"] = "\u00B5",
        ["\\to"] = "\u2192",
        ["\\rightarrow"] = "\u2192",
        ["\\leftarrow"] = "\u2190",
        ["\\leftrightarrow"] = "\u2194"
    };

    public static string ReplaceLatexSymbols(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        // Support LaTeX math enclosing '$' delimiters (e.g. "$T_{avg}$" -> "T_{avg}")
        if (input.StartsWith('$') && input.EndsWith('$') && input.Length >= 2)
        {
            input = input[1..^1];
        }

        // Support HTML-style <sub> and <sup>
        if (input.Contains("<sub", StringComparison.OrdinalIgnoreCase))
        {
            input = Regex.Replace(input, @"<sub\s*>", "_{", RegexOptions.IgnoreCase);
            input = Regex.Replace(input, @"</sub\s*>", "}", RegexOptions.IgnoreCase);
        }
        if (input.Contains("<sup", StringComparison.OrdinalIgnoreCase))
        {
            input = Regex.Replace(input, @"<sup\s*>", "^{", RegexOptions.IgnoreCase);
            input = Regex.Replace(input, @"</sup\s*>", "}", RegexOptions.IgnoreCase);
        }

        var fracRegex = new Regex(@"\\frac\{([^{}]+)\}\{([^{}]+)\}", RegexOptions.Compiled);
        string result = fracRegex.Replace(input, "$1/$2");

        var sqrtRegex = new Regex(@"\\sqrt\{([^{}]+)\}", RegexOptions.Compiled);
        result = sqrtRegex.Replace(result, "\u221A($1)");

        foreach (var (latex, symbol) in LatexSymbols)
        {
            if (result.Contains(latex, StringComparison.Ordinal))
            {
                result = result.Replace(latex, symbol, StringComparison.Ordinal);
            }
        }

        return result;
    }

    public static IReadOnlyList<TextLine> Parse(string rawText)
    {
        var lines = new List<TextLine>();
        if (string.IsNullOrEmpty(rawText))
        {
            lines.Add(new TextLine());
            return lines;
        }

        string processed = ReplaceLatexSymbols(rawText);
        string[] rawLines = processed.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);

        foreach (var rawLine in rawLines)
        {
            var line = new TextLine();
            ParseLineRuns(rawLine, line.Runs);
            lines.Add(line);
        }

        return lines;
    }

    private static void ParseLineRuns(string text, Collection<TextRun> runs)
    {
        if (string.IsNullOrEmpty(text))
        {
            runs.Add(new TextRun { Text = string.Empty });
            return;
        }

        int i = 0;
        var sb = new StringBuilder();

        void FlushCurrentRun(ScriptMode script)
        {
            if (sb.Length > 0)
            {
                runs.Add(new TextRun
                {
                    Text = sb.ToString(),
                    Script = script,
                    SizeScale = script == ScriptMode.Normal ? 1f : 0.7f,
                    BaselineOffsetScale = script switch
                    {
                        ScriptMode.Subscript => 0.35f,
                        ScriptMode.Superscript => -0.4f,
                        _ => 0f
                    }
                });
                sb.Clear();
            }
        }

        while (i < text.Length)
        {
            char c = text[i];
            if (c == '_' || c == '^')
            {
                FlushCurrentRun(ScriptMode.Normal);
                ScriptMode mode = (c == '_') ? ScriptMode.Subscript : ScriptMode.Superscript;
                i++;

                if (i < text.Length && text[i] == '{')
                {
                    i++;
                    int start = i;
                    int depth = 1;
                    while (i < text.Length && depth > 0)
                    {
                        if (text[i] == '{') depth++;
                        else if (text[i] == '}') depth--;
                        if (depth > 0) i++;
                    }

                    string group = text[start..i];
                    sb.Append(group);
                    FlushCurrentRun(mode);
                    if (i < text.Length && text[i] == '}') i++;
                }
                else if (i < text.Length)
                {
                    sb.Append(text[i]);
                    FlushCurrentRun(mode);
                    i++;
                }
            }
            else
            {
                sb.Append(c);
                i++;
            }
        }

        FlushCurrentRun(ScriptMode.Normal);
    }
}

public sealed class CachedRun : IDisposable
{
    public SKTextBlob Blob { get; }
    public float RelativeX { get; set; }
    public float RelativeY { get; set; }

    public CachedRun(SKTextBlob blob, float relX, float relY)
    {
        Blob = blob ?? throw new ArgumentNullException(nameof(blob));
        RelativeX = relX;
        RelativeY = relY;
    }

    public void Dispose()
    {
        Blob.Dispose();
    }
}

public sealed class RichTextLayout : IDisposable
{
    private static readonly ConcurrentDictionary<string, SKTypeface> TypefaceCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CachedRun> _cachedRuns = [];
    private readonly SKPaint _paint;
    private readonly string? _batchText;
    private bool _isDisposed;

    public string Text { get; }
    public string FontFamily { get; }
    public float FontSize { get; }
    public SKColor Color { get; }
    public SKTextAlign Alignment { get; }
    public float RotationDegrees { get; }
    public IReadOnlyList<TextLine> Lines { get; }
    public SKRect Bounds { get; }
    public float TotalWidth { get; }
    public float TotalHeight { get; }

    internal string? BatchText => _isDisposed ? null : _batchText;
    internal SKPoint BatchOffset => new(_cachedRuns[0].RelativeX, _cachedRuns[0].RelativeY);
    internal void RenderBatch(SKCanvas canvas, SKTextBlob batch) => canvas.DrawText(batch, 0, 0, _paint);

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "CachedRun takes ownership and disposes blobs in Dispose().")]
    public RichTextLayout(
        string text,
        string fontFamily = "Arial",
        float fontSize = 12f,
        SKColor? color = null,
        SKTextAlign alignment = SKTextAlign.Left,
        float rotationDegrees = 0f)
    {
        Text = text ?? string.Empty;
        FontFamily = fontFamily;
        FontSize = fontSize;
        Color = color ?? SKColors.Black;
        Alignment = alignment;
        RotationDegrees = rotationDegrees;

        var parsedLines = RichTextParser.Parse(Text);
        var typeface = GetTypeface(FontFamily);

        using var baseFont = new SKFont(typeface, FontSize);
        using var scriptFont = new SKFont(typeface, FontSize * 0.7f);

        using var basePaint = new SKPaint
        {
            Typeface = typeface,
            TextSize = FontSize,
            Color = Color,
            IsAntialias = true
        };
        using var scriptPaint = new SKPaint
        {
            Typeface = typeface,
            TextSize = FontSize * 0.7f,
            Color = Color,
            IsAntialias = true
        };

        _paint = new SKPaint
        {
            Color = Color,
            IsAntialias = true
        };

        float maxWidth = 0f;
        float totalHeight = 0f;
        float lineHeight = FontSize * 1.25f;

        // Measure passes
        foreach (var line in parsedLines)
        {
            float lineWidth = 0f;
            foreach (var run in line.Runs)
            {
                var paint = (run.Script == ScriptMode.Normal) ? basePaint : scriptPaint;
                float runWidth = paint.MeasureText(run.Text);
                run.Width = runWidth;
                run.Height = paint.TextSize;
                lineWidth += runWidth;
            }
            line.Width = lineWidth;
            line.Height = lineHeight;
            maxWidth = Math.Max(maxWidth, lineWidth);
            totalHeight += lineHeight;
        }

        Lines = parsedLines;
        if (parsedLines.Count == 1 && parsedLines[0].Runs.Count == 1 &&
            parsedLines[0].Runs[0] is { Script: ScriptMode.Normal, Text.Length: > 0 } simpleRun)
            _batchText = simpleRun.Text;
        TotalWidth = maxWidth;
        TotalHeight = Math.Max(totalHeight, FontSize);
        Bounds = new SKRect(0, 0, TotalWidth, TotalHeight);

        // Pre-build cached text blobs for instant rendering (< 15 ms for 10,000 labels)
        float yOffset = FontSize;
        foreach (var line in Lines)
        {
            float xOffset = Alignment switch
            {
                SKTextAlign.Center => -line.Width / 2f,
                SKTextAlign.Right => -line.Width,
                _ => 0f
            };

            foreach (var run in line.Runs)
            {
                if (string.IsNullOrEmpty(run.Text)) continue;

                var font = (run.Script == ScriptMode.Normal) ? baseFont : scriptFont;
                float runY = yOffset + (run.BaselineOffsetScale * FontSize);

                var blob = SKTextBlob.Create(run.Text, font);
                _cachedRuns.Add(new CachedRun(blob, xOffset, runY));

                xOffset += run.Width;
            }

            yOffset += line.Height;
        }
    }

    public static SKTypeface GetTypeface(string family)
    {
        return TypefaceCache.GetOrAdd(family, PublicationFonts.ResolveTypeface);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Transfers ownership of SKPath to caller.")]
    public SKPath GenerateOutlinePath(SKPoint origin = default)
    {
        var combinedPath = new SKPath();
        var typeface = GetTypeface(FontFamily);
        using var baseFont = new SKFont(typeface, FontSize);
        using var scriptFont = new SKFont(typeface, FontSize * 0.7f);

        float yOffset = FontSize;
        foreach (var line in Lines)
        {
            float xOffset = Alignment switch
            {
                SKTextAlign.Center => -line.Width / 2f,
                SKTextAlign.Right => -line.Width,
                _ => 0f
            };

            foreach (var run in line.Runs)
            {
                if (string.IsNullOrEmpty(run.Text)) continue;

                var font = (run.Script == ScriptMode.Normal) ? baseFont : scriptFont;
                float runY = yOffset + (run.BaselineOffsetScale * FontSize);

                ushort[] glyphs = new ushort[run.Text.Length];
                font.GetGlyphs(run.Text, glyphs);
                SKPoint[] positions = new SKPoint[run.Text.Length];
                font.GetGlyphPositions(glyphs, positions, new SKPoint(xOffset, runY));

                for (int i = 0; i < glyphs.Length; i++)
                {
                    using var glyphPath = font.GetGlyphPath(glyphs[i]);
                    if (glyphPath != null && !glyphPath.IsEmpty)
                    {
                        combinedPath.AddPath(glyphPath, positions[i].X, positions[i].Y);
                    }
                }

                xOffset += run.Width;
            }

            yOffset += line.Height;
        }

        if (RotationDegrees != 0f)
        {
            var rot = SKMatrix.CreateRotationDegrees(RotationDegrees, 0f, 0f);
            combinedPath.Transform(rot);
        }

        combinedPath.Offset(origin.X, origin.Y);
        return combinedPath;
    }

    public void RenderOutlines(SKCanvas canvas, SKPoint origin)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        using var path = GenerateOutlinePath(origin);
        if (!path.IsEmpty)
        {
            canvas.DrawPath(path, _paint);
        }
    }

    public void Render(SKCanvas canvas, SKPoint origin)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (_cachedRuns.Count == 0) return;

        if (RotationDegrees == 0f)
        {
            foreach (var run in _cachedRuns)
                canvas.DrawText(run.Blob, origin.X + run.RelativeX, origin.Y + run.RelativeY, _paint);
            return;
        }

        int saveCount = canvas.Save();
        canvas.Translate(origin.X, origin.Y);
        canvas.RotateDegrees(RotationDegrees);
        for (int i = 0; i < _cachedRuns.Count; i++)
        {
            var run = _cachedRuns[i];
            canvas.DrawText(run.Blob, run.RelativeX, run.RelativeY, _paint);
        }

        canvas.RestoreToCount(saveCount);
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            for (int i = 0; i < _cachedRuns.Count; i++)
            {
                _cachedRuns[i].Dispose();
            }
            _cachedRuns.Clear();
            _paint.Dispose();
            _isDisposed = true;
        }
    }
}
