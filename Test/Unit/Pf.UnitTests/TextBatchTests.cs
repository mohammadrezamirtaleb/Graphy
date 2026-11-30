using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Pf.Render;
using SkiaSharp;

namespace Pf.UnitTests;

public sealed class TextBatchTests : IDisposable
{
    private readonly GroupNode _group = new();

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The fixture owns its child text nodes and disposes them in Dispose.")]
    public TextBatchTests()
    {
        for (int index = 0; index < 256; index++)
            _group.AddChild(new TextNode
            {
                Text = string.Create(CultureInfo.InvariantCulture, $"Label {index}"),
                TextSize = 11, Position = new SKPoint(index % 8 * 21, index / 8 * 4)
            });
    }

    [Theory]
    [InlineData("Text")]
    [InlineData("Position")]
    [InlineData("Color")]
    [InlineData("FontSize")]
    [InlineData("Alignment")]
    [InlineData("Rotation")]
    [InlineData("Opacity")]
    [InlineData("Clip")]
    [InlineData("Transform")]
    [InlineData("Outlines")]
    [InlineData("Visibility")]
    public void RepeatedAndEditedGroups_MatchIndividualVectorRendering(string property)
    {
        Assert.Equal(Render(false), Render(true));
        Assert.Equal(Render(false), Render(true));
        var node = (TextNode)_group.Children[0];
        switch (property)
        {
            case "Text": node.Text = "CO_2"; break;
            case "Position": node.Position = new SKPoint(13.25f, 16.5f); break;
            case "Color": node.Color = SKColors.Orange; break;
            case "FontSize": node.TextSize = 18; break;
            case "Alignment": node.Alignment = SKTextAlign.Center; break;
            case "Rotation": node.RotationDegrees = 25; break;
            case "Opacity": node.Opacity = 0.5f; break;
            case "Clip": node.ClipBounds = new SKRect(0, 0, 15, 20); break;
            case "Transform": node.Transform = SKMatrix.CreateTranslation(4, 5); break;
            case "Outlines": node.RenderAsOutlines = true; break;
            case "Visibility": node.IsVisible = false; break;
        }
        Assert.True(_group.IsDirty);
        Assert.Equal(Render(false), Render(true));
    }

    [Fact]
    public void UnicodeLabels_MatchIndividualRendering()
    {
        foreach (TextNode node in _group.Children) node.Text = "α ΔT فارسی 🌡";
        Assert.Equal(Render(false), Render(true));
        Assert.Equal(Render(false), Render(true));
    }

    [Fact]
    public void Batch_UsesTheSameLayoutSnapshotAsIndividualLabels()
    {
        Render(true);
        var node = (TextNode)_group.Children[0];
        node.Layout.Lines[0].Runs[0] = new TextRun { Text = "Completely changed" };
        node.Position = new SKPoint(5, 140);
        Assert.Equal(Render(false), Render(true));
    }

    [Fact]
    public void RemovingChildren_InvalidatesCachedGlyphs()
    {
        Render(true);
        var removed = (TextNode)_group.Children[0];
        _group.Children.RemoveAt(0);
        removed.Dispose();
        Assert.Equal(Render(false), Render(true));
        foreach (TextNode node in _group.Children) node.Dispose();
        _group.Clear();
        Assert.Equal(Render(false), Render(true));
    }

    [Fact]
    public void WarmedTextGroup_ExportsVectorContent()
    {
        Render(true);
        using var stream = new MemoryStream();
        using (var canvas = SKSvgCanvas.Create(new SKRect(0, 0, 220, 180), stream))
            _group.Render(canvas);
        string svg = Encoding.UTF8.GetString(stream.ToArray());
        Assert.DoesNotContain("<image", svg, StringComparison.OrdinalIgnoreCase);
        Assert.True(svg.Contains("<text", StringComparison.Ordinal) || svg.Contains("<path", StringComparison.Ordinal));
    }

    [Fact]
    public void CachedGroup_CanRenderOnDifferentViewportsAndUnderParentTransform()
    {
        Render(true, 60);
        _group.Transform = SKMatrix.CreateScale(1.25f, 1.25f);
        _group.ClipBounds = new SKRect(0, 0, 160, 100);
        _group.Opacity = 0.5f;
        using var actual = new SKBitmap(220, 180);
        using var expected = new SKBitmap(220, 180);
        using (var canvas = new SKCanvas(actual))
        {
            canvas.Clear(SKColors.White);
            _group.Render(canvas);
        }
        using (var canvas = new SKCanvas(expected))
        {
            canvas.Clear(SKColors.White);
            canvas.Save();
            var transform = _group.Transform!.Value;
            canvas.Concat(ref transform);
            canvas.ClipRect(_group.ClipBounds!.Value);
            using var paint = new SKPaint { Color = new SKColor(255, 255, 255, 127) };
            canvas.SaveLayer(paint);
            foreach (var node in _group.Children) node.Render(canvas);
            canvas.RestoreToCount(1);
        }
        Assert.Equal(expected.Bytes, actual.Bytes);
    }

    private byte[] Render(bool grouped, int width = 220)
    {
        using var bitmap = new SKBitmap(width, 180);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        if (grouped) _group.Render(canvas);
        else foreach (var node in _group.Children) node.Render(canvas);
        return bitmap.Bytes;
    }

    public void Dispose()
    {
        foreach (TextNode node in _group.Children) node.Dispose();
    }
}
