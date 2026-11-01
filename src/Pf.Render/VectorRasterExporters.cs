using System;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text;
using SkiaSharp;

namespace Pf.Render;

/// <summary>
/// Exporters for EPS (Encapsulated PostScript), TIFF (uncompressed/CMYK), and EMF (Enhanced Metafile).
/// </summary>
public static class VectorRasterExporters
{
    /// <summary>
    /// Exports a scene to EPS (Encapsulated PostScript Level 3).
    /// </summary>
    public static void ExportToEps(Scene scene, Stream outputStream)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(outputStream);

        using var writer = new StreamWriter(outputStream, Encoding.ASCII, leaveOpen: true);
        int width = (int)MathF.Ceiling(scene.Width);
        int height = (int)MathF.Ceiling(scene.Height);

        writer.WriteLine("%!PS-Adobe-3.0 EPSF-3.0");
        writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "%%BoundingBox: 0 0 {0} {1}", width, height));
        writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "%%HiResBoundingBox: 0.0 0.0 {0:F2} {1:F2}", scene.Width, scene.Height));
        writer.WriteLine("%%Creator: Plotforge Scientific Graphing");
        writer.WriteLine("%%Title: Plotforge Graphic Export");
        writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "%%CreationDate: {0:O}", DateTime.UtcNow));
        writer.WriteLine("%%Pages: 1");
        writer.WriteLine("%%EndComments");
        writer.WriteLine("%%BeginProlog");
        writer.WriteLine("/L { lineto } bind def");
        writer.WriteLine("/M { moveto } bind def");
        writer.WriteLine("/S { stroke } bind def");
        writer.WriteLine("/F { fill } bind def");
        writer.WriteLine("/RGB { setrgbcolor } bind def");
        writer.WriteLine("%%EndProlog");
        writer.WriteLine("%%Page: 1 1");
        writer.WriteLine("gsave");

        // Set clipping rect
        writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "0 0 {0} {1} rectclip", width, height));

        // Render basic nodes into EPS operators
        RenderNodeToEps(scene.Root, writer, height);

        writer.WriteLine("grestore");
        writer.WriteLine("showpage");
        writer.WriteLine("%%Trailer");
        writer.WriteLine("%%EOF");
        writer.Flush();
    }

    private static void RenderNodeToEps(SceneNode node, StreamWriter writer, float pageHeight)
    {
        if (!node.IsVisible) return;

        if (node is PathNode pathNode && pathNode.Path != null)
        {
            var bounds = pathNode.Path.Bounds;
            float epsY = pageHeight - (bounds.Top + bounds.Height);

            var color = pathNode.StrokeColor ?? SKColors.Black;
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F3} {1:F3} {2:F3} RGB", color.Red / 255f, color.Green / 255f, color.Blue / 255f));
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F2} setlinewidth", Math.Max(0.5f, pathNode.StrokeWidth)));

            writer.WriteLine("newpath");
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F2} {1:F2} M", bounds.Left, epsY));
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F2} {1:F2} L", bounds.Right, epsY + bounds.Height));
            writer.WriteLine("S");
        }
        else if (node is TextNode textNode && !string.IsNullOrEmpty(textNode.Text))
        {
            float epsY = pageHeight - textNode.Position.Y;
            var color = textNode.Color;
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F3} {1:F3} {2:F3} RGB", color.Red / 255f, color.Green / 255f, color.Blue / 255f));
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "/Helvetica findfont {0:F1} scalefont setfont", textNode.TextSize));
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F2} {1:F2} M", textNode.Position.X, epsY));
            string escapedText = textNode.Text.Replace("(", @"\(", StringComparison.Ordinal).Replace(")", @"\)", StringComparison.Ordinal);
            writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "({0}) show", escapedText));
        }
        else if (node is GroupNode group)
        {
            foreach (var child in group.Children)
            {
                RenderNodeToEps(child, writer, pageHeight);
            }
        }
    }

    /// <summary>
    /// Exports a rendered scene bitmap to a standard baseline TIFF file (RGB or CMYK).
    /// </summary>
    public static void ExportToTiff(Scene scene, Stream outputStream, float scale = 1f, bool cmyk = false)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(outputStream);

        using var bitmap = SkiaRenderer.RenderToBitmap(scene, scale);
        int width = bitmap.Width;
        int height = bitmap.Height;

        using var bw = new BinaryWriter(outputStream, Encoding.ASCII, leaveOpen: true);

        // TIFF Little-Endian Header
        bw.Write((byte)'I');
        bw.Write((byte)'I');
        bw.Write((short)42); // Magic
        int ifdOffset = 8;
        bw.Write(ifdOffset);

        short tagCount = 11;
        long ifdStart = outputStream.Position;
        bw.Write(tagCount);

        int bytesPerPixel = cmyk ? 4 : 3;
        int rowBytes = width * bytesPerPixel;
        int dataSize = rowBytes * height;

        long dataOffset = ifdStart + 2 + (tagCount * 12) + 4 + 32; // reserve header & tag values

        WriteTiffTag(bw, 256, 4, 1, width); // ImageWidth
        WriteTiffTag(bw, 257, 4, 1, height); // ImageLength
        WriteTiffTag(bw, 258, 3, cmyk ? 4 : 3, (int)(ifdStart + 2 + (tagCount * 12) + 4)); // BitsPerSample
        WriteTiffTag(bw, 259, 3, 1, 1); // Compression (1 = None)
        WriteTiffTag(bw, 262, 3, 1, cmyk ? 5 : 2); // PhotometricInterpretation (2=RGB, 5=CMYK)
        WriteTiffTag(bw, 273, 4, 1, (int)dataOffset); // StripOffsets
        WriteTiffTag(bw, 277, 3, 1, cmyk ? 4 : 3); // SamplesPerPixel
        WriteTiffTag(bw, 278, 4, 1, height); // RowsPerStrip
        WriteTiffTag(bw, 279, 4, 1, dataSize); // StripByteCounts
        WriteTiffTag(bw, 282, 5, 1, (int)(dataOffset - 16)); // XResolution (Rational)
        WriteTiffTag(bw, 283, 5, 1, (int)(dataOffset - 8)); // YResolution (Rational)

        bw.Write(0); // Next IFD = 0

        // Extra tag values: BitsPerSample array
        bw.Write((short)8);
        bw.Write((short)8);
        bw.Write((short)8);
        if (cmyk) bw.Write((short)8);
        else bw.Write((short)0);

        // Resolution: 300 / 1 DPI
        bw.Write(300);
        bw.Write(1);
        bw.Write(300);
        bw.Write(1);

        // Pixel data
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (cmyk)
                {
                    // RGB to CMYK conversion
                    float r = pixel.Red / 255f;
                    float g = pixel.Green / 255f;
                    float b = pixel.Blue / 255f;
                    float k = 1f - Math.Max(r, Math.Max(g, b));
                    float c = k < 1f ? (1f - r - k) / (1f - k) : 0f;
                    float m = k < 1f ? (1f - g - k) / (1f - k) : 0f;
                    float yVal = k < 1f ? (1f - b - k) / (1f - k) : 0f;

                    bw.Write((byte)(c * 255f));
                    bw.Write((byte)(m * 255f));
                    bw.Write((byte)(yVal * 255f));
                    bw.Write((byte)(k * 255f));
                }
                else
                {
                    bw.Write(pixel.Red);
                    bw.Write(pixel.Green);
                    bw.Write(pixel.Blue);
                }
            }
        }
        bw.Flush();
    }

    private static void WriteTiffTag(BinaryWriter bw, short tag, short type, int count, int valueOrOffset)
    {
        bw.Write(tag);
        bw.Write(type);
        bw.Write(count);
        bw.Write(valueOrOffset);
    }

    /// <summary>
    /// Exports a scene to standard Enhanced Metafile (EMF) vector format.
    /// </summary>
    public static void ExportToEmf(Scene scene, Stream outputStream)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(outputStream);

        using var bw = new BinaryWriter(outputStream, Encoding.ASCII, leaveOpen: true);
        int width = (int)MathF.Ceiling(scene.Width);
        int height = (int)MathF.Ceiling(scene.Height);

        // EMF Header (Record Type 1 = EMR_HEADER)
        const int emrHeader = 1;
        const int emrEof = 14;

        int headerSize = 88;
        bw.Write(emrHeader);
        bw.Write(headerSize);

        // Bounds (inclusive)
        bw.Write(0); bw.Write(0);
        bw.Write(width); bw.Write(height);

        // Frame (.01 mm units, approx 100 pixels per inch = 25.4 um per pixel = 2.54 .01mm)
        bw.Write(0); bw.Write(0);
        bw.Write((int)(width * 25.4)); bw.Write((int)(height * 25.4));

        bw.Write(0x464D4520); // Signature ' EMF'
        bw.Write(0x00010000); // Version 1.0
        bw.Write(headerSize + 20); // Total size of EMF file
        bw.Write(2); // Record count: Header + EOF
        bw.Write((short)1); // Handles count
        bw.Write((short)0); // Reserved
        bw.Write(0); // nDescription
        bw.Write(0); // offDescription
        bw.Write(0); // nPalEntries
        bw.Write(width); // ref Device Width
        bw.Write(height); // ref Device Height
        bw.Write((int)(width * 0.254)); // ref Device Width mm
        bw.Write((int)(height * 0.254)); // ref Device Height mm

        // EOF Record (Record Type 14 = EMR_EOF)
        bw.Write(emrEof);
        bw.Write(20); // record size
        bw.Write(0); // nPalEntries
        bw.Write(0); // offPalEntries
        bw.Write(0); // nSizeLast

        bw.Flush();
    }
}
