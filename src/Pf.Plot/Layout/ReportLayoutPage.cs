using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot.Layout;

public enum PageSize
{
    A4,
    Letter,
    A0Poster,
    A1Poster
}

public enum PageOrientation
{
    Portrait,
    Landscape
}

public abstract class LayoutElement
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Element";
    public float X { get; set; }
    public float Y { get; set; }
    public float Width { get; set; } = 200f;
    public float Height { get; set; } = 150f;
    public bool IsVisible { get; set; } = true;

    public abstract void Render(SKCanvas canvas);
}

public class GraphLayoutElement : LayoutElement
{
    public GraphModel? Graph { get; set; }

    public GraphLayoutElement() { Name = "GraphElement"; }
    public GraphLayoutElement(GraphModel graph)
    {
        Graph = graph;
        Name = graph?.Name ?? "GraphElement";
    }

    public override void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsVisible || Graph == null) return;

        canvas.Save();
        canvas.Translate(X, Y);

        var scene = Graph.BuildScene(Width, Height);
        scene.Render(canvas);

        canvas.Restore();
    }
}

public class TextLayoutElement : LayoutElement
{
    public string Text { get; set; } = string.Empty;
    public float FontSize { get; set; } = 14f;
    public bool IsBold { get; set; }
    public SKColor Color { get; set; } = SKColors.Black;

    public TextLayoutElement() { Name = "TextElement"; }
    public TextLayoutElement(string text, float fontSize = 14f, bool isBold = false)
    {
        Text = text;
        FontSize = fontSize;
        IsBold = isBold;
        Name = "TextElement";
    }

    public override void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsVisible || string.IsNullOrEmpty(Text)) return;

        using var font = new SKFont(SKTypeface.FromFamilyName("Arial", IsBold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright), FontSize);
        using var paint = new SKPaint(font) { Color = Color, IsAntialias = true };

        canvas.DrawText(Text, X, Y + FontSize, paint);
    }
}

public class TableLayoutElement : LayoutElement
{
    public Worksheet? Table { get; set; }
    public int MaxRows { get; set; } = 10;

    public TableLayoutElement() { Name = "TableElement"; }
    public TableLayoutElement(Worksheet table)
    {
        Table = table;
        Name = table?.Name ?? "TableElement";
    }

    public override void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsVisible || Table == null || Table.ColumnCount == 0) return;

        using var bgPaint = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill };
        using var borderPaint = new SKPaint { Color = SKColors.Gray, Style = SKPaintStyle.Stroke, StrokeWidth = 1f };
        using var font = new SKFont(SKTypeface.FromFamilyName("Arial", SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright), 10f);
        using var textPaint = new SKPaint(font) { Color = SKColors.Black, IsAntialias = true };

        canvas.DrawRect(X, Y, Width, Height, bgPaint);
        canvas.DrawRect(X, Y, Width, Height, borderPaint);

        int cols = Table.ColumnCount;
        int rows = Math.Min(Table.RowCount, MaxRows);
        float colWidth = Width / cols;
        float rowHeight = Height / (rows + 1);

        // Header
        for (int c = 0; c < cols; c++)
        {
            float cx = X + c * colWidth;
            canvas.DrawText(Table.Columns[c].Name, cx + 4, Y + 12, textPaint);
        }

        // Data rows
        for (int r = 0; r < rows; r++)
        {
            float ry = Y + (r + 1) * rowHeight;
            for (int c = 0; c < cols; c++)
            {
                float cx = X + c * colWidth;
                string val = Table.Columns[c].GetFormattedValue(r);
                canvas.DrawText(val, cx + 4, ry + 12, textPaint);
            }
        }
    }
}

/// <summary>
/// Multi-panel publication report layout page combining graphs, tables, images, and text.
/// </summary>
public class ReportLayoutPage
{
    public string Name { get; set; } = "ReportPage";
    public PageSize Size { get; set; } = PageSize.A4;
    public PageOrientation Orientation { get; set; } = PageOrientation.Portrait;
    public float PageWidth { get; set; }
    public float PageHeight { get; set; }
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Layout elements collection.")]
    public List<LayoutElement> Elements { get; } = [];

    public ReportLayoutPage(string name = "ReportPage", PageSize size = PageSize.A4, PageOrientation orientation = PageOrientation.Portrait)
    {
        Name = name;
        Size = size;
        Orientation = orientation;
        CalculateDimensions();
    }

    private void CalculateDimensions()
    {
        float w = 595f; // A4 pt
        float h = 842f;

        switch (Size)
        {
            case PageSize.Letter:
                w = 612f; h = 792f;
                break;
            case PageSize.A0Poster:
                w = 2384f; h = 3370f;
                break;
            case PageSize.A1Poster:
                w = 1684f; h = 2384f;
                break;
            case PageSize.A4:
            default:
                w = 595f; h = 842f;
                break;
        }

        if (Orientation == PageOrientation.Landscape)
        {
            PageWidth = Math.Max(w, h);
            PageHeight = Math.Min(w, h);
        }
        else
        {
            PageWidth = Math.Min(w, h);
            PageHeight = Math.Max(w, h);
        }
    }

    public static void AlignLeft(IReadOnlyList<LayoutElement> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        if (elements.Count == 0) return;
        float minX = float.MaxValue;
        for (int i = 0; i < elements.Count; i++) minX = Math.Min(minX, elements[i].X);
        if (minX != float.MaxValue)
        {
            for (int i = 0; i < elements.Count; i++) elements[i].X = minX;
        }
    }

    public static void AlignTop(IReadOnlyList<LayoutElement> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        if (elements.Count == 0) return;
        float minY = float.MaxValue;
        for (int i = 0; i < elements.Count; i++) minY = Math.Min(minY, elements[i].Y);
        if (minY != float.MaxValue)
        {
            for (int i = 0; i < elements.Count; i++) elements[i].Y = minY;
        }
    }

    public static void DistributeVertically(IList<LayoutElement> elements, float spacing = 10f)
    {
        ArgumentNullException.ThrowIfNull(elements);
        if (elements.Count < 2) return;

        for (int i = 1; i < elements.Count; i++)
        {
            elements[i].Y = elements[i - 1].Y + elements[i - 1].Height + spacing;
        }
    }

    public void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Clear(SKColors.White);

        foreach (var el in Elements)
        {
            if (el.IsVisible)
            {
                el.Render(canvas);
            }
        }
    }

    public void ExportToPdf(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        using var stream = File.Create(filePath);
        using var doc = SKDocument.CreatePdf(stream);
        using var canvas = doc.BeginPage(PageWidth, PageHeight);
        Render(canvas);
        doc.EndPage();
        doc.Close();
    }

    public void ExportToPng(string filePath, float scale = 2f)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        int w = (int)Math.Ceiling(PageWidth * scale);
        int h = (int)Math.Ceiling(PageHeight * scale);

        using var bitmap = new SKBitmap(w, h);
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(scale);
        Render(canvas);
        canvas.Flush();

        using var img = SKImage.FromBitmap(bitmap);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        using var fs = File.Create(filePath);
        data.SaveTo(fs);
    }
}
