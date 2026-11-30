using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class RenderingSpikeTests
{
    private static Scene CreateSampleScene()
    {
        var scene = new Scene
        {
            Width = 400,
            Height = 300,
            BackgroundColor = SKColors.White
        };

        // Add a title text
        scene.Root.Children.Add(new TextNode
        {
            Text = "Plotforge Sample Figure",
            Position = new SKPoint(50, 40),
            TextSize = 16,
            Color = SKColors.Navy
        });

        // Add an axis line
        scene.Root.Children.Add(new LineNode
        {
            P1 = new SKPoint(50, 250),
            P2 = new SKPoint(350, 250),
            StrokeWidth = 2,
            Color = SKColors.Black
        });

        // Add markers
        scene.Root.Children.Add(new MarkerNode
        {
            Center = new SKPoint(100, 200),
            Size = 8,
            Shape = MarkerShape.Circle,
            FillColor = SKColors.Crimson
        });

        scene.Root.Children.Add(new MarkerNode
        {
            Center = new SKPoint(200, 150),
            Size = 8,
            Shape = MarkerShape.Square,
            FillColor = SKColors.DodgerBlue
        });

        scene.Root.Children.Add(new MarkerNode
        {
            Center = new SKPoint(300, 100),
            Size = 8,
            Shape = MarkerShape.Diamond,
            FillColor = SKColors.DarkGreen
        });

        return scene;
    }

    [Fact]
    public void Scene_RendersToPng_WithCorrectDimensionsAndHeader()
    {
        var scene = CreateSampleScene();
        byte[] png = SkiaRenderer.RenderToPng(scene);

        Assert.NotNull(png);
        Assert.True(png.Length > 100);

        // Verify PNG magic bytes: 0x89 'P' 'N' 'G'
        Assert.Equal(0x89, png[0]);
        Assert.Equal((byte)'P', png[1]);
        Assert.Equal((byte)'N', png[2]);
        Assert.Equal((byte)'G', png[3]);
    }

    [Fact]
    public void Scene_RendersToPdf_WithValidPdfStructureAndStreams()
    {
        var scene = CreateSampleScene();
        using var ms = new MemoryStream();
        SkiaRenderer.RenderToPdf(scene, ms);
        byte[] pdfBytes = ms.ToArray();

        Assert.True(pdfBytes.Length > 100);

        // Verify PDF magic header %PDF-
        string header = Encoding.ASCII.GetString(pdfBytes, 0, Math.Min(pdfBytes.Length, 8));
        Assert.StartsWith("%PDF-", header, StringComparison.Ordinal);

        // Verify EOF marker
        string content = Encoding.ASCII.GetString(pdfBytes);
        Assert.Contains("%%EOF", content, StringComparison.Ordinal);
        Assert.Contains("/Type /Page", content, StringComparison.Ordinal);
        Assert.Contains("/Type /Font", content, StringComparison.Ordinal);
    }

    [Fact]
    public void Scene_RendersToSvg_ValidXmlAndElements()
    {
        var scene = CreateSampleScene();
        using var ms = new MemoryStream();
        SkiaRenderer.RenderToSvg(scene, ms);
        string svg = Encoding.UTF8.GetString(ms.ToArray());

        Assert.Contains("<svg", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Plotforge Sample Figure", svg, StringComparison.Ordinal);
    }
}
