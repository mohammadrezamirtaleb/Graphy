using System;
using System.IO;
using System.Linq;
using Pf.Api;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class FontStrategyTests
{
    [Fact]
    public void StandardFonts_ContainsRequiredPublicationFamilies()
    {
        var fonts = PublicationFonts.StandardFonts;
        Assert.NotNull(fonts);
        Assert.True(fonts.Count >= 4);

        var libSans = fonts.FirstOrDefault(f => f.FamilyName == PublicationFonts.LiberationSans);
        Assert.NotNull(libSans);
        Assert.Equal(FontCategory.SansSerif, libSans.Category);
        Assert.Contains("Arial", libSans.Aliases);
        Assert.Contains("Helvetica", libSans.Aliases);

        var libSerif = fonts.FirstOrDefault(f => f.FamilyName == PublicationFonts.LiberationSerif);
        Assert.NotNull(libSerif);
        Assert.Equal(FontCategory.Serif, libSerif.Category);
        Assert.Contains("Times New Roman", libSerif.Aliases);

        var inter = fonts.FirstOrDefault(f => f.FamilyName == PublicationFonts.Inter);
        Assert.NotNull(inter);
        Assert.Equal(FontCategory.SansSerif, inter.Category);

        var stix = fonts.FirstOrDefault(f => f.FamilyName == PublicationFonts.StixTwoMath);
        Assert.NotNull(stix);
        Assert.Equal(FontCategory.Math, stix.Category);
        Assert.Contains("STIX", stix.Aliases);
    }

    [Fact]
    public void ResolveTypeface_AliasesAndFallbacks()
    {
        var arialResolved = PublicationFonts.ResolveTypeface("Arial");
        Assert.NotNull(arialResolved);

        var timesResolved = PublicationFonts.ResolveTypeface("Times New Roman");
        Assert.NotNull(timesResolved);

        var stixResolved = PublicationFonts.ResolveTypeface("STIX Math");
        Assert.NotNull(stixResolved);

        var emptyResolved = PublicationFonts.ResolveTypeface("");
        Assert.NotNull(emptyResolved);
    }

    [Fact]
    public void RichTextLayout_GenerateOutlinePath_ProducesVectorGeometry()
    {
        using var layout = new RichTextLayout("y = x_1^2 + \\alpha", fontSize: 16f);
        using var outlinePath = layout.GenerateOutlinePath();

        Assert.NotNull(outlinePath);
        Assert.False(outlinePath.IsEmpty);
        Assert.True(outlinePath.PointCount > 10);
        var bounds = outlinePath.Bounds;
        Assert.True(bounds.Width > 0);
        Assert.True(bounds.Height > 0);
    }

    [Fact]
    public void RenderToSvg_WithOutlineEmbedding_ConvertsTextToPaths()
    {
        var scene = new Scene { Width = 300, Height = 200 };
        using var textNode = new TextNode
        {
            Text = "Publication Label",
            FontFamily = "Arial",
            TextSize = 14f,
            Position = new SKPoint(20, 50)
        };
        scene.Root.AddChild(textNode);

        using var standardMs = new MemoryStream();
        SkiaRenderer.RenderToSvg(scene, standardMs, embedFontsAsOutlines: false);
        string standardSvg = System.Text.Encoding.UTF8.GetString(standardMs.ToArray());

        using var outlineMs = new MemoryStream();
        SkiaRenderer.RenderToSvg(scene, outlineMs, embedFontsAsOutlines: true);
        string outlineSvg = System.Text.Encoding.UTF8.GetString(outlineMs.ToArray());

        // Standard SVG uses <text> elements
        Assert.Contains("<text", standardSvg, StringComparison.OrdinalIgnoreCase);

        // Outline-embedded SVG converts text to vector <path> elements and contains no <text> tags
        Assert.DoesNotContain("<text", outlineSvg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<path", outlineSvg, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RenderToPdf_WithOutlineEmbedding_Succeeds()
    {
        var graph = new GraphModel("PdfOutlineTest");
        graph.Title = "Zero Font Substitution Test";
        var scene = graph.BuildScene(400, 300);

        using var ms = new MemoryStream();
        SkiaRenderer.RenderToPdf(scene, ms, embedFontsAsOutlines: true);
        var pdfBytes = ms.ToArray();

        Assert.NotNull(pdfBytes);
        Assert.True(pdfBytes.Length > 100);
        // Standard PDF magic number: %PDF
        Assert.Equal((byte)'%', pdfBytes[0]);
        Assert.Equal((byte)'P', pdfBytes[1]);
        Assert.Equal((byte)'D', pdfBytes[2]);
        Assert.Equal((byte)'F', pdfBytes[3]);
    }

    [Fact]
    public void Api_ExportGraphWithOutlines_And_AvailableFonts_Audited()
    {
        var session = new PlotforgeSession();
        var graph = session.CreateGraph("ApiExportTest");

        var fonts = PlotforgeSession.AvailablePublicationFonts;
        Assert.NotNull(fonts);
        Assert.True(fonts.Count >= 4);

        string tempSvg = Path.Combine(Path.GetTempPath(), $"pf_test_{Guid.NewGuid():N}.svg");
        try
        {
            session.ExportGraph(graph, tempSvg, 400, 300, embedFontsAsOutlines: true);
            Assert.True(File.Exists(tempSvg));
            string content = File.ReadAllText(tempSvg);
            Assert.DoesNotContain("<text", content, StringComparison.OrdinalIgnoreCase);

            var verify = session.VerifyAuditLog();
            Assert.True(verify.IsValid);
            Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "ExportGraph");
        }
        finally
        {
            if (File.Exists(tempSvg))
            {
                File.Delete(tempSvg);
            }
        }
    }
}
