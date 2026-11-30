using System.Runtime.CompilerServices;
using SkiaSharp;

namespace Pf.Render;

internal static class TextBatchCache
{
    // Weak keys keep cached native blobs within the lifetime of their scene groups.
    private static readonly ConditionalWeakTable<GroupNode, SKTextBlob> Batches = new();

    internal static void Invalidate(GroupNode group)
    {
        if (Batches.TryGetValue(group, out var batch))
        {
            Batches.Remove(group);
            batch.Dispose();
        }
    }

    internal static bool TryRender(GroupNode group, SKCanvas canvas)
    {
        if (group.Children.Count < 128 || group.Children[0] is not TextNode first) return false;
        bool visible = false;
        foreach (var child in group.Children)
        {
            if (child is not TextNode node || node.GetType() != typeof(TextNode) || node.Parent != group ||
                node.Transform.HasValue || node.ClipBounds.HasValue || node.Opacity != 1f ||
                node.RotationDegrees != 0 || node.RenderAsOutlines || node.Color != first.Color ||
                node.Color.Alpha != 255 || node.TextSize != first.TextSize ||
                !string.Equals(node.FontFamily, first.FontFamily, StringComparison.OrdinalIgnoreCase))
                return false;
            if (node.Layout.BatchText == null) return false;
            visible |= node.IsVisible;
        }
        if (!visible) return false;

        var batch = Batches.GetValue(group, CreateBatch);
        first.Layout.RenderBatch(canvas, batch);
        foreach (var node in group.Children)
            if (node.IsVisible) node.MarkRendered();
        return true;
    }

    private static SKTextBlob CreateBatch(GroupNode group)
    {
        var first = (TextNode)group.Children[0];
        using var font = new SKFont(RichTextLayout.GetTypeface(first.FontFamily), first.TextSize);
        int glyphCount = 0;
        foreach (TextNode node in group.Children)
            if (node.IsVisible) glyphCount = checked(glyphCount + font.CountGlyphs(node.Layout.BatchText!));
        var glyphs = new ushort[glyphCount];
        var positions = new SKPoint[glyphCount];
        int offset = 0;
        foreach (TextNode node in group.Children)
        {
            if (!node.IsVisible) continue;
            string text = node.Layout.BatchText!;
            int length = font.CountGlyphs(text);
            var runGlyphs = glyphs.AsSpan(offset, length);
            var runPositions = positions.AsSpan(offset, length);
            font.GetGlyphs(text, runGlyphs);
            font.GetGlyphPositions(runGlyphs, runPositions);
            var origin = node.Layout.BatchOffset;
            for (int glyph = 0; glyph < length; glyph++)
            {
                runPositions[glyph].X += node.Position.X + origin.X;
                runPositions[glyph].Y += node.Position.Y + origin.Y;
            }
            offset += length;
        }
        using var builder = new SKTextBlobBuilder();
        builder.AddPositionedRun(glyphs, font, positions);
        return builder.Build();
    }
}
