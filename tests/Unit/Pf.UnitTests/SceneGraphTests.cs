using System;
using System.IO;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class SceneGraphTests
{
    [Fact]
    public void SceneGraph_DirtyTracking_PropagatesToParentAndScene()
    {
        var scene = new Scene();
        Assert.True(scene.IsDirty);

        using var bitmap = new SKBitmap(100, 100);
        using var canvas = new SKCanvas(bitmap);
        scene.Render(canvas);
        Assert.False(scene.IsDirty);

        var line = new LineNode { P1 = new SKPoint(0, 0), P2 = new SKPoint(50, 50) };
        scene.Root.AddChild(line);
        Assert.True(scene.IsDirty);

        scene.Render(canvas);
        Assert.False(scene.IsDirty);

        // Modifying child properties marks node and scene dirty
        line.P2 = new SKPoint(100, 100);
        Assert.True(line.IsDirty);
        Assert.True(scene.IsDirty);
    }

    [Fact]
    public void SceneGraph_BoundingBoxCalculation_ComputesAndCaches()
    {
        var group = new GroupNode();
        var rect = new RectNode
        {
            Rect = new SKRect(10, 10, 50, 50),
            StrokeWidth = 2f
        };
        var line = new LineNode
        {
            P1 = new SKPoint(0, 0),
            P2 = new SKPoint(20, 20),
            StrokeWidth = 1f
        };

        group.AddChild(rect);
        group.AddChild(line);

        var bounds = group.GetBounds();
        Assert.True(bounds.Left <= 0);
        Assert.True(bounds.Top <= 0);
        Assert.True(bounds.Right >= 50);
        Assert.True(bounds.Bottom >= 50);

        // Cache verification: getting bounds again without mutation returns cached instance
        var bounds2 = group.GetBounds();
        Assert.Equal(bounds, bounds2);

        // Mutating rect marks dirty and updates bounds
        rect.Rect = new SKRect(10, 10, 200, 200);
        var updatedBounds = group.GetBounds();
        Assert.True(updatedBounds.Right >= 200);
        Assert.True(updatedBounds.Bottom >= 200);
    }

    [Fact]
    public void SceneGraph_PathAndImageNodes_RenderWithoutError()
    {
        var scene = new Scene();

        using var path = new SKPath();
        path.MoveTo(10, 10);
        path.LineTo(50, 50);
        path.LineTo(10, 50);
        path.Close();

        var pathNode = new PathNode
        {
            Path = path,
            FillColor = SKColors.Red,
            StrokeColor = SKColors.DarkRed,
            StrokeWidth = 2f
        };
        scene.Root.AddChild(pathNode);

        using var bmp = new SKBitmap(32, 32);
        using var img = SKImage.FromBitmap(bmp);
        var imgNode = new ImageNode
        {
            Image = img,
            DestRect = new SKRect(60, 60, 100, 100)
        };
        scene.Root.AddChild(imgNode);

        var pngBytes = SkiaRenderer.RenderToPng(scene);
        Assert.NotEmpty(pngBytes);
    }

    [Theory]
    [InlineData(MarkerShape.Circle)]
    [InlineData(MarkerShape.Square)]
    [InlineData(MarkerShape.Triangle)]
    [InlineData(MarkerShape.Diamond)]
    [InlineData(MarkerShape.Cross)]
    [InlineData(MarkerShape.Plus)]
    [InlineData(MarkerShape.Star)]
    public void MarkerNode_AllShapes_RenderAndComputeBounds(MarkerShape shape)
    {
        var marker = new MarkerNode
        {
            Center = new SKPoint(50, 50),
            Size = 10f,
            Shape = shape,
            FillColor = SKColors.Blue,
            StrokeColor = SKColors.Black,
            StrokeWidth = 1f
        };

        var bounds = marker.GetBounds();
        Assert.Equal(44.5f, bounds.Left);
        Assert.Equal(44.5f, bounds.Top);
        Assert.Equal(55.5f, bounds.Right);
        Assert.Equal(55.5f, bounds.Bottom);

        using var bmp = new SKBitmap(100, 100);
        using var canvas = new SKCanvas(bmp);
        marker.Render(canvas);
    }

    [Fact]
    public void MarkerNode_BatchPoints_RendersSuccessfully()
    {
        var points = new SKPoint[]
        {
            new(10, 10),
            new(20, 30),
            new(50, 80),
            new(90, 40)
        };

        var marker = new MarkerNode
        {
            Points = points,
            Shape = MarkerShape.Diamond,
            Size = 8f,
            FillColor = SKColors.Purple
        };

        var bounds = marker.GetBounds();
        Assert.True(bounds.Left <= 10f);
        Assert.True(bounds.Top <= 10f);
        Assert.True(bounds.Right >= 90f);
        Assert.True(bounds.Bottom >= 80f);

        using var bmp = new SKBitmap(100, 100);
        using var canvas = new SKCanvas(bmp);
        marker.Render(canvas);
    }

    [Fact]
    public void RichTextParser_GreekAndMathSymbols_ReplacesCorrectly()
    {
        string input = @"\alpha + \beta = \gamma, \Delta T \approx 5 \degree C, \pm 0.1 \times 10^3, \infty";
        string replaced = RichTextParser.ReplaceLatexSymbols(input);

        Assert.Contains("\u03B1", replaced, StringComparison.Ordinal); // α
        Assert.Contains("\u03B2", replaced, StringComparison.Ordinal); // β
        Assert.Contains("\u03B3", replaced, StringComparison.Ordinal); // γ
        Assert.Contains("\u0394", replaced, StringComparison.Ordinal); // Δ
        Assert.Contains("\u00B0", replaced, StringComparison.Ordinal); // °
        Assert.Contains("\u00B1", replaced, StringComparison.Ordinal); // ±
        Assert.Contains("\u00D7", replaced, StringComparison.Ordinal); // ×
        Assert.Contains("\u2248", replaced, StringComparison.Ordinal); // ≈
        Assert.Contains("\u221E", replaced, StringComparison.Ordinal); // ∞
    }

    [Fact]
    public void RichTextParser_SubscriptsAndSuperscripts_ParsesRuns()
    {
        string formula = "H_{2}O and x^2 + y^{n+1}";
        var lines = RichTextParser.Parse(formula);

        Assert.Single(lines);
        var runs = lines[0].Runs;

        Assert.True(runs.Count >= 4);

        // Find subscript '2'
        var subRun = Assert.Single(runs, r => r.Text == "2" && r.Script == ScriptMode.Subscript);
        Assert.True(subRun.SizeScale < 1f);
        Assert.True(subRun.BaselineOffsetScale > 0f);

        // Find superscript '2'
        var supRun = Assert.Single(runs, r => r.Text == "2" && r.Script == ScriptMode.Superscript);
        Assert.True(supRun.SizeScale < 1f);
        Assert.True(supRun.BaselineOffsetScale < 0f);

        // Find superscript 'n+1'
        var supGroup = Assert.Single(runs, r => r.Text == "n+1" && r.Script == ScriptMode.Superscript);
        Assert.Equal("n+1", supGroup.Text);
    }

    [Fact]
    public void RichTextLayout_MultiLineAndRotation_MeasuresAndRenders()
    {
        string multiLineText = "Line 1: \\alpha = 1.0\nLine 2: \\beta = 2.0\nLine 3: V_{max}";
        using var layout = new RichTextLayout(multiLineText, fontSize: 14f, rotationDegrees: 90f, alignment: SKTextAlign.Center);

        Assert.Equal(3, layout.Lines.Count);
        Assert.True(layout.TotalWidth > 0);
        Assert.True(layout.TotalHeight >= 14f * 3);

        using var bmp = new SKBitmap(200, 200);
        using var canvas = new SKCanvas(bmp);
        layout.Render(canvas, new SKPoint(100, 100));
    }

    [Fact]
    public void SkiaRenderer_VectorExport_PdfAndSvg()
    {
        var scene = new Scene { Width = 400, Height = 300 };
        scene.Root.AddChild(new LineNode { P1 = new SKPoint(10, 10), P2 = new SKPoint(390, 290), StrokeWidth = 2f });
        using var textNode = new TextNode { Text = "Plotforge \\sigma_x^2", Position = new SKPoint(50, 50), TextSize = 16f };
        scene.Root.AddChild(textNode);

        // PDF export
        using var pdfStream = new MemoryStream();
        SkiaRenderer.RenderToPdf(scene, pdfStream);
        Assert.True(pdfStream.Length > 0);

        // SVG export
        using var svgStream = new MemoryStream();
        SkiaRenderer.RenderToSvg(scene, svgStream);
        Assert.True(svgStream.Length > 0);
    }
}
