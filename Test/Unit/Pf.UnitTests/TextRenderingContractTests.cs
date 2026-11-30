using Pf.Render;
using SkiaSharp;

namespace Pf.UnitTests;

public sealed class TextRenderingContractTests
{
    [Theory]
    [InlineData(0f, 1f, false, false, false)]
    [InlineData(25f, 1f, false, false, false)]
    [InlineData(0f, 1f, false, true, false)]
    [InlineData(0f, 1f, false, false, true)]
    [InlineData(0f, 0.5f, true, false, true)]
    public void TextNode_MatchesIsolatedReferenceAndPreservesCanvas(float rotation, float opacity, bool clipped, bool outlined, bool transformed)
    {
        using var actual = new SKBitmap(160, 100);
        using var expected = new SKBitmap(160, 100);
        using var node = new TextNode
        {
            Text = "H_2O x^2", Position = new SKPoint(12, 15), TextSize = 17,
            RotationDegrees = rotation, Opacity = opacity, Color = SKColors.DarkBlue,
            RenderAsOutlines = outlined, Transform = transformed ? SKMatrix.CreateTranslation(3, 4) : null
        };
        if (clipped) node.ClipBounds = new SKRect(0, 0, 50, 70);
        using (var canvas = new SKCanvas(actual))
        {
            canvas.Clear(SKColors.White);
            int count = canvas.SaveCount;
            var matrix = canvas.TotalMatrix;
            var clip = canvas.DeviceClipBounds;
            node.Render(canvas);
            Assert.Equal(count, canvas.SaveCount);
            Assert.Equal(matrix, canvas.TotalMatrix);
            Assert.Equal(clip, canvas.DeviceClipBounds);
        }
        using (var canvas = new SKCanvas(expected))
        {
            canvas.Clear(SKColors.White);
            canvas.Save();
            if (node.Transform is { } transform) canvas.Concat(ref transform);
            if (node.ClipBounds is { } clip) canvas.ClipRect(clip);
            using var paint = new SKPaint { Color = new SKColor(255, 255, 255, (byte)(opacity * 255)) };
            if (opacity < 1) canvas.SaveLayer(paint);
            if (outlined) node.Layout.RenderOutlines(canvas, node.Position);
            else node.Layout.Render(canvas, node.Position);
            canvas.RestoreToCount(1);
        }
        Assert.Equal(expected.Bytes, actual.Bytes);
    }

    [Fact]
    public void DerivedTextNode_RemainsIsolatedFromFollowingSiblings()
    {
        using var bitmap = new SKBitmap(40, 40);
        using var canvas = new SKCanvas(bitmap);
        using var node = new TranslatingTextNode();
        node.Render(canvas);
        Assert.Equal(SKMatrix.Identity, canvas.TotalMatrix);
        Assert.Equal(1, canvas.SaveCount);
    }

    private sealed class TranslatingTextNode : TextNode
    {
        protected override void RenderCore(SKCanvas canvas) => canvas.Translate(20, 20);
    }
}
