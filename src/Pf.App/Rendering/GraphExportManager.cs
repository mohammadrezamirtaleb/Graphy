using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using Pf.Plot;
using Pf.Render;

namespace Pf.App.Rendering;

public static class GraphExportManager
{
    public static void CopyGraphToClipboard(GraphModel graph, float width = 800f, float height = 600f)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var scene = graph.BuildScene(width, height);

        var dataObject = new DataObject();

        // 1. Vector SVG (Word / PowerPoint 2016+ native vector shape with editable text)
        using var svgStream = new MemoryStream();
        SkiaRenderer.RenderToSvg(scene, svgStream);
        byte[] svgBytes = svgStream.ToArray();
        string svgText = Encoding.UTF8.GetString(svgBytes);
        dataObject.SetData("image/svg+xml", new MemoryStream(svgBytes));
        dataObject.SetData("image/svg", new MemoryStream(svgBytes));
        dataObject.SetData(DataFormats.UnicodeText, svgText);

        // 2. High-res PNG (2x scale for crisp publication bitmap paste)
        byte[] pngBytes = SkiaRenderer.RenderToPng(scene, scale: 2f);
        dataObject.SetData("PNG", new MemoryStream(pngBytes));

        // 3. WPF BitmapSource
        using var pngStream = new MemoryStream(pngBytes);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = pngStream;
        bitmap.EndInit();
        bitmap.Freeze();
        dataObject.SetImage(bitmap);

        // 4. Windows GDI+ EnhancedMetafile (EMF) for classic Office vector paste
        IntPtr hEmf = EmfRenderer.RenderToEmfHandle(scene);
        if (hEmf != IntPtr.Zero)
        {
            dataObject.SetData(DataFormats.EnhancedMetafile, hEmf);
        }

        Clipboard.SetDataObject(dataObject, true);
    }

    public static void ExportToFile(GraphModel graph, string filePath, float width = 800f, float height = 600f, float dpi = 300f)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var scene = graph.BuildScene(width, height);
        string ext = Path.GetExtension(filePath).ToUpperInvariant();

        switch (ext)
        {
            case ".SVG":
                using (var fs = File.Create(filePath))
                {
                    SkiaRenderer.RenderToSvg(scene, fs);
                }
                break;

            case ".PDF":
                using (var fs = File.Create(filePath))
                {
                    SkiaRenderer.RenderToPdf(scene, fs);
                }
                break;

            case ".PNG":
                float scale = Math.Max(1f, dpi / 96f);
                byte[] pngBytes = SkiaRenderer.RenderToPng(scene, scale);
                File.WriteAllBytes(filePath, pngBytes);
                break;

            default:
                throw new NotSupportedException($"Export format '{ext}' is not supported. Supported extensions: .png, .svg, .pdf");
        }
    }
}
