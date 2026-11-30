using System;
using System.IO;
using System.Linq;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class Phase3ExitGateTests
{
    [Fact]
    public void Phase3_ExitGate_RecreateFourPanelJournalFigure_GoldenTest()
    {
        // =========================================================================
        // Phase 3 Exit Gate Scenario:
        // 4-panel publication journal figure (dual axis, inset, error bars,
        // area fills, annotations, panel letters) passes Figure Checker and
        // renders to vector PDF/SVG with 100% outline embedding (no font substitution).
        // =========================================================================

        var session = new PlotforgeSession();
        var wb = new Workbook("PublicationData");
        session.Project.RootFolder.AddItem(wb);
        var sheet = wb.Sheets[0];

        // 1. Create Data Columns
        int ptCount = 30;
        double[] xVals = new double[ptCount];
        double[] y1Vals = new double[ptCount];
        double[] y2Vals = new double[ptCount];
        double[] errVals = new double[ptCount];

        for (int i = 0; i < ptCount; i++)
        {
            xVals[i] = i * 10.0;
            y1Vals[i] = Math.Sin(i * 0.25) * 10.0 + 15.0;
            y2Vals[i] = (i * 1.5) + 20.0;
            errVals[i] = 1.2;
        }

        var colX = new NativeColumn<double>("Wavelength", xVals) { Designation = ColumnDesignation.X };
        var colY1 = new NativeColumn<double>("Absorbance", y1Vals) { Designation = ColumnDesignation.Y };
        var colY2 = new NativeColumn<double>("Temperature", y2Vals) { Designation = ColumnDesignation.Y };
        var colErr = new NativeColumn<double>("Error", errVals) { Designation = ColumnDesignation.YError };

        sheet.AddColumn(colX);
        sheet.AddColumn(colY1);
        sheet.AddColumn(colY2);
        sheet.AddColumn(colErr);

        // 2. Create Figure Graph & Apply Nature Publication Theme & Dimensions
        var figure = session.CreateGraph("Figure1_MultiPanel");
        session.ApplyTheme(figure, "Nature");
        session.SetJournalSize(figure, JournalPreset.Nature, JournalColumnWidth.TwoColumn); // 180 x 120 mm

        Assert.Equal(180.0, figure.PhysicalWidthMm);
        Assert.Equal(120.0, figure.PhysicalHeightMm);

        // 3. Configure 4-Panel Grid (2x2 with Lower Parens: (a), (b), (c), (d))
        var gridConfig = new MultiPanelGridConfig
        {
            Rows = 2,
            Columns = 2,
            LetteringFormat = PanelLetteringFormat.LowerParens,
            HorizontalGap = 0.08f,
            VerticalGap = 0.08f
        };
        session.ArrangeMultiPanel(figure, gridConfig);
        Assert.Equal(4, figure.Layers.Count);

        // -------------------------------------------------------------------------
        // Panel (a): Dual Axis (Absorbance on Left, Temperature on Right)
        // -------------------------------------------------------------------------
        var panelA = figure.Layers[0];
        panelA.BottomAxis.Title = "Wavelength (nm)";
        panelA.LeftAxis.Title = "Absorbance (a.u.)";

        var s1 = new LineSeries { Name = "Signal A", XColumn = colX, YColumn = colY1, Color = SKColors.SteelBlue };
        panelA.AddSeries(s1);

        // Create secondary dual axis layer occupying same grid cell bounds
        var dualLayer = figure.CreateDualYLayer("DualRightAxis");
        dualLayer.NormalizedBounds = panelA.NormalizedBounds;
        if (dualLayer.RightAxis != null)
        {
            dualLayer.RightAxis.Title = "Temperature (\u00B0C)";
        }
        var sDual = new LineSeries { Name = "Temp", XColumn = colX, YColumn = colY2, Color = SKColors.OrangeRed };
        dualLayer.AddSeries(sDual);

        // -------------------------------------------------------------------------
        // Panel (b): Main Spectrum with Inset Graph
        // -------------------------------------------------------------------------
        var panelB = figure.Layers[1];
        panelB.BottomAxis.Title = "Wavelength (nm)";
        panelB.LeftAxis.Title = "Intensity";
        var sMain = new LineSeries { Name = "FullSpectrum", XColumn = colX, YColumn = colY1, Color = SKColors.DarkSlateBlue };
        panelB.AddSeries(sMain);

        // Inset layer located inside Panel B bounds
        var insetBounds = new SKRect(
            panelB.NormalizedBounds.Left + (panelB.NormalizedBounds.Width * 0.45f),
            panelB.NormalizedBounds.Top + (panelB.NormalizedBounds.Height * 0.08f),
            panelB.NormalizedBounds.Right - (panelB.NormalizedBounds.Width * 0.05f),
            panelB.NormalizedBounds.Top + (panelB.NormalizedBounds.Height * 0.55f));
        var insetLayer = figure.CreateInsetLayer(insetBounds, "Zoom Inset");
        insetLayer.BottomAxis.TickLabelFontSize = 6.0f;
        insetLayer.LeftAxis.TickLabelFontSize = 6.0f;
        insetLayer.AddSeries(new LineSeries { Name = "ZoomedPeak", XColumn = colX, YColumn = colY1, Color = SKColors.Crimson });

        // -------------------------------------------------------------------------
        // Panel (c): Error Bars & Translucent Confidence Band (Area Fill)
        // -------------------------------------------------------------------------
        var panelC = figure.Layers[2];
        panelC.BottomAxis.Title = "Wavelength (nm)";
        panelC.LeftAxis.Title = "Kinetics (s^{-1})";

        var sKinetics = new LineSeries
        {
            Name = "Kinetics",
            XColumn = colX,
            YColumn = colY1,
            Color = new SKColor(0, 158, 115), // Okabe-Ito bluish-green
            ErrorBars = new ErrorBarConfig
            {
                Direction = ErrorBarDirection.Y,
                Type = ErrorBarType.Column,
                UpperYErrorColumn = colErr,
                IsSymmetric = true,
                CapSize = 4f,
                ShowCaps = true,
                Color = new SKColor(0, 158, 115)
            },
            AreaFill = new AreaFillConfig
            {
                Mode = FillMode.ToZeroBaseline,
                FillColor = new SKColor(0, 158, 115, 45) // Translucent fill
            }
        };
        panelC.AddSeries(sKinetics);

        // -------------------------------------------------------------------------
        // Panel (d): Rich Text Math, Curly Brace, Scale Bar & Arrow Annotations
        // -------------------------------------------------------------------------
        var panelD = figure.Layers[3];
        panelD.BottomAxis.Title = "Time (ms)";
        panelD.LeftAxis.Title = "Decay y(t) = y_0 + A e^{-\\lambda t}";

        var sDecay = new LineSeries { Name = "Decay", XColumn = colX, YColumn = colY1, Color = SKColors.MidnightBlue };
        panelD.AddSeries(sDecay);

        // Add Curly Brace Annotation spanning feature
        var brace = new CurlyBraceAnnotation
        {
            X1 = 50.0,
            Y1 = 20.0,
            X2 = 150.0,
            Y2 = 20.0,
            TipOffset = 12f,
            Label = "\\Delta t = 100 ms",
            Color = SKColors.Black,
            TargetLayerIndex = 3
        };
        figure.Annotations.Add(brace);

        // Add Scale Bar Annotation
        var scaleBar = new ScaleBarAnnotation
        {
            X = 200.0,
            Y = 5.0,
            DataLength = 50.0,
            UnitLabel = "ms",
            TargetLayerIndex = 3
        };
        figure.Annotations.Add(scaleBar);

        // Add Arrow Annotation pointing to feature
        var arrow = new ArrowAnnotation
        {
            X1 = 180.0,
            Y1 = 22.0,
            X2 = 150.0,
            Y2 = 18.0,
            Color = SKColors.DarkRed,
            TargetLayerIndex = 3
        };
        figure.Annotations.Add(arrow);

        // 4. Figure Checker Audit
        var checkReport = session.CheckFigure(figure);
        if (!checkReport.IsPassing)
        {
            session.AutoFixFigure(figure);
            checkReport = session.CheckFigure(figure);
        }
        Assert.False(checkReport.HasErrors);
        Assert.False(checkReport.HasWarnings);
        Assert.True(checkReport.IsPassing);

        // 5. Golden Test: Build Scene at Nature 2-column publication pixels
        var (wPx, hPx) = JournalDimension.Get(JournalPreset.Nature, JournalColumnWidth.TwoColumn).ToPixels(300f);
        Assert.Equal(2126f, wPx, 2f);
        Assert.Equal(1417f, hPx, 2f);

        var scene = figure.BuildScene(wPx, hPx);
        Assert.NotNull(scene);
        Assert.True(scene.Root.Children.Count >= 4);

        // 6. Vector Outline Export (SVG Golden Test - Zero Font Substitution)
        string svg = PlotforgeSession.RenderGraphToSvg(figure, wPx, hPx, embedFontsAsOutlines: true);
        Assert.NotNull(svg);
        Assert.Contains("<svg", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<path", svg, StringComparison.OrdinalIgnoreCase);
        // Guarantee no font substitution at publisher
        Assert.DoesNotContain("<text", svg, StringComparison.OrdinalIgnoreCase);

        // 7. Vector PDF Export Test
        byte[] pdf = PlotforgeSession.RenderGraphToPdf(figure, wPx, hPx, embedFontsAsOutlines: true);
        Assert.NotNull(pdf);
        Assert.True(pdf.Length > 1000);
        Assert.Equal((byte)'%', pdf[0]);
        Assert.Equal((byte)'P', pdf[1]);
        Assert.Equal((byte)'D', pdf[2]);
        Assert.Equal((byte)'F', pdf[3]);

        // 8. Cryptographic Audit Chain Verification
        var auditVerification = session.VerifyAuditLog();
        Assert.True(auditVerification.IsValid, $"Audit verification failure: {auditVerification.Message}");
        Assert.True(session.Audit.Count >= 4);
    }
}
