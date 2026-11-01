using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using SkiaSharp;

namespace Pf.Render;

public static class SkiaRenderer
{
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Transfers ownership of SKBitmap to caller.")]
    public static SKBitmap RenderToBitmap(Scene scene, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(scene);
        int width = (int)MathF.Ceiling(scene.Width * scale);
        int height = (int)MathF.Ceiling(scene.Height * scale);

        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(scale);
        scene.Render(canvas);
        canvas.Flush();
        return bitmap;
    }

    public static byte[] RenderToPng(Scene scene, float scale = 1f)
    {
        using var bitmap = RenderToBitmap(scene, scale);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public static void RenderToPdf(Scene scene, Stream outputStream, bool embedFontsAsOutlines = false)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(outputStream);

        using var doc = SKDocument.CreatePdf(outputStream);
        using var canvas = doc.BeginPage(scene.Width, scene.Height);
        if (embedFontsAsOutlines)
        {
            SetOutlineMode(scene.Root, true);
        }
        try
        {
            scene.Render(canvas);
        }
        finally
        {
            if (embedFontsAsOutlines)
            {
                SetOutlineMode(scene.Root, false);
            }
        }
        doc.EndPage();
        doc.Close();
    }

    public static void RenderToSvg(Scene scene, Stream outputStream, bool embedFontsAsOutlines = false)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(outputStream);

        var bounds = new SKRect(0, 0, scene.Width, scene.Height);
        using var canvas = SKSvgCanvas.Create(bounds, outputStream);
        if (embedFontsAsOutlines)
        {
            SetOutlineMode(scene.Root, true);
        }
        try
        {
            scene.Render(canvas);
        }
        finally
        {
            if (embedFontsAsOutlines)
            {
                SetOutlineMode(scene.Root, false);
            }
        }
    }

    private static void SetOutlineMode(GroupNode group, bool enable)
    {
        foreach (var child in group.Children)
        {
            if (child is TextNode textNode)
            {
                textNode.RenderAsOutlines = enable;
            }
            else if (child is GroupNode childGroup)
            {
                SetOutlineMode(childGroup, enable);
            }
        }
    }
}
