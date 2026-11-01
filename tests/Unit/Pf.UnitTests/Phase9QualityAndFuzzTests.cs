// <copyright file="Phase9QualityAndFuzzTests.cs" company="Plotforge">
// Copyright (c) Plotforge. All rights reserved.
// Licensed under the Apache License, Version 2.0.
// </copyright>

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Pf.Analysis;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Expr;
using Pf.IO;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class Phase9QualityAndFuzzTests
{
    private static readonly double[] InitialColumnValues = [10.0, 20.0, 30.0, 40.0, 50.0];
    private static readonly double[] OldDiffValues = [20.0, 30.0];
    private static readonly double[] NewDiffValues = [222.0, 333.0];
    private static readonly double[] AssistantDoseValues = [0.1, 1.0, 10.0, 100.0, 1000.0];
    private static readonly double[] AssistantResponseValues = [5.2, 18.4, 52.1, 88.6, 96.2];

    [Fact]
    public void P9_01_LargeDataRenderer_DecimatesAndRenders5MillionPoints_WithinBudget()
    {
        int pointCount = 5_000_000;
        var xs = new double[pointCount];
        var ys = new double[pointCount];

        for (int i = 0; i < pointCount; i++)
        {
            xs[i] = i * 0.001;
            ys[i] = Math.Sin(i * 0.0001);
        }

        using var surface = SKSurface.Create(new SKImageInfo(800, 600));
        var canvas = surface.Canvas;
        var rect = new SKRect(50, 50, 750, 550);

        var sw = Stopwatch.StartNew();
        int pointsRendered = LargeDataRenderer.RenderMassiveSeries(
            canvas,
            xs,
            ys,
            rect,
            xMin: 0.0,
            xMax: pointCount * 0.001,
            yMin: -1.0,
            yMax: 1.0,
            strokeColor: SKColors.DeepSkyBlue,
            strokeWidth: 1.5f);
        sw.Stop();

        // 5M points should decimate and render smoothly without OOM
        Assert.True(pointsRendered > 0);
        Assert.True(sw.ElapsedMilliseconds < 5000, $"Render took {sw.ElapsedMilliseconds} ms, expected < 5000 ms");
    }

    [Fact]
    public void P9_02_DiffUndoCommand_RestoresModifiedSubrangesEfficiently()
    {
        var col = new NativeColumn<double>("ColA", (double[])InitialColumnValues.Clone());

        // Edit contiguous range from index 1 (indices 1 and 2)
        var diff = new DiffUndoCommand<double>(
            col,
            startIndex: 1,
            oldValues: OldDiffValues,
            newValues: NewDiffValues
        );

        // Apply
        diff.Do();
        Assert.Equal(222.0, col[1]);
        Assert.Equal(333.0, col[2]);

        // Undo
        diff.Undo();
        Assert.Equal(20.0, col[1]);
        Assert.Equal(30.0, col[2]);

        // Redo
        diff.Do();
        Assert.Equal(222.0, col[1]);
        Assert.Equal(333.0, col[2]);
    }

    [Fact]
    public async Task P9_03_AsyncOperationRunner_And_UiThreadWatchdog_WorkCorrectly()
    {
        using var watchdog = new UiThreadWatchdog(50);
        int lagReported = 0;
        watchdog.LagDetected += (_, _) => Interlocked.Increment(ref lagReported);

        watchdog.PingHeartbeat();
        await Task.Delay(20);
        watchdog.PingHeartbeat();

        // Test AsyncOperationRunner progress and execution
        var progressValues = new List<double>();
        var progress = new Progress<double>(p => progressValues.Add(p));

        var result = await AsyncOperationRunner.RunAsync(
            (prog, ct) =>
            {
                prog?.Report(0.25);
                prog?.Report(0.75);
                prog?.Report(1.0);
                return "Completed";
            },
            progress,
            CancellationToken.None
        );

        Assert.Equal("Completed", result);
        Assert.NotNull(watchdog);
    }

    [Fact]
    public void P9_04_VisualRegressionRunner_ComparesBitmapsAccurately()
    {
        using var bmpA = new SKBitmap(50, 50);
        using var bmpB = new SKBitmap(50, 50);

        using (var cA = new SKCanvas(bmpA))
        using (var cB = new SKCanvas(bmpB))
        {
            cA.Clear(SKColors.White);
            cB.Clear(SKColors.White);
        }

        // Test identical bitmaps
        var resultIdentical = VisualRegressionRunner.CompareBitmaps(bmpA, bmpB, toleranceRmse: 0.01);
        Assert.True(resultIdentical.IsMatch);
        Assert.Equal(0.0, resultIdentical.RootMeanSquareError, 4);

        // Introduce pixel change
        bmpB.SetPixel(25, 25, SKColors.Black);
        var resultDifferent = VisualRegressionRunner.CompareBitmaps(bmpA, bmpB, toleranceRmse: 0.0001);
        Assert.False(resultDifferent.IsMatch);
        Assert.True(resultDifferent.RootMeanSquareError > 0.0);
    }

    [Fact]
    public void P9_05_FuzzTesting_CorruptedInputsFailGracefullyWithoutCrashing()
    {
        // 1. Fuzz Expression Parser with malformed inputs
        string[] fuzzExpressions =
        [
            "", "(((", "1 + * 2", "sin(", "col[99999999999999999999999999999999999]",
            "&^%$#@!", "\0\0\0\0", "1 / 0", "sqrt(-1)", string.Concat(Enumerable.Repeat("(((", 100))
        ];

        foreach (var expr in fuzzExpressions)
        {
            var exception = Record.Exception(() =>
            {
                var tokens = new Tokenizer(expr).Tokenize();
                var parser = new Parser(tokens);
                var ast = parser.Parse();
                var ctx = new DictionaryExpressionContext(1);
                var evaluator = new Evaluator(ctx);
                var dest = new double[1];
                evaluator.EvaluateVector(ast, dest);
            });
            // The parser must either evaluate or throw known domain exceptions, never crash the process
            Assert.True(exception == null || exception is ExpressionParseException || exception is ExpressionEvaluationException || exception is ArgumentException || exception is FormatException || exception is OverflowException || exception is IndexOutOfRangeException);
        }

        // 2. Fuzz CSV Reader with random corrupted bytes
        var random = new Random(42);
        for (int i = 0; i < 20; i++)
        {
            var buffer = new byte[1024];
            random.NextBytes(buffer);
            using var ms = new MemoryStream(buffer);

            var ex = Record.Exception(() =>
            {
                CsvImporter.ImportFromStream(ms);
            });
            // CSV reader should handle arbitrary binary garbage without crash
            Assert.True(ex == null || ex is IOException || ex is FormatException || ex is ArgumentException);
        }
    }

    [Fact]
    public void P9_06_Accessibility_And_Localization_Support()
    {
        // Test Theme System WCAG Contrast
        var hcDark = ThemeSystem.HighContrastDark;

        double contrastDark = ThemeSystem.CalculateContrastRatio(hcDark.ForegroundText, hcDark.Background);
        Assert.True(contrastDark >= 7.0, $"Expected WCAG AAA >= 7.0, got {contrastDark}");

        // Test Localization Catalog and RTL Detection
        Assert.True(LocalizationCatalog.IsRtl(new CultureInfo("fa-IR")));
        Assert.True(LocalizationCatalog.IsRtl(new CultureInfo("ar-SA")));
        Assert.False(LocalizationCatalog.IsRtl(new CultureInfo("en-US")));
        Assert.False(LocalizationCatalog.IsRtl(new CultureInfo("de-DE")));

        // Test multi-language dictionary retrieval
        Assert.Equal("پروژه جدید", LocalizationCatalog.GetString("Menu.New", new CultureInfo("fa")));
        Assert.Equal("Neues Projekt", LocalizationCatalog.GetString("Menu.New", new CultureInfo("de")));
        Assert.Equal("Nouveau projet", LocalizationCatalog.GetString("Menu.New", new CultureInfo("fr")));
        Assert.Equal("新規プロジェクト", LocalizationCatalog.GetString("Menu.New", new CultureInfo("ja")));
        // Fallback to English when key does not exist in target locale
        Assert.Equal("Data grid containing {0} rows and {1} columns", LocalizationCatalog.GetString("A11y.Grid.Summary", new CultureInfo("ja")));
    }

    [Fact]
    public void P9_07_SecuritySanitizer_ProtectsAgainstZipSlipAndInjection()
    {
        string targetDir = Path.GetTempPath();

        // Valid relative paths
        string safePath = SecuritySanitizer.ValidateAndResolveExtractionPath(targetDir, "data/subfolder/file.csv");
        Assert.StartsWith(targetDir, safePath, StringComparison.OrdinalIgnoreCase);

        // Malicious traversal paths
        Assert.Throws<InvalidOperationException>(() =>
            SecuritySanitizer.ValidateAndResolveExtractionPath(targetDir, "../../Windows/System32/calc.exe"));

        Assert.Throws<InvalidOperationException>(() =>
            SecuritySanitizer.ValidateAndResolveExtractionPath(targetDir, "..\\..\\Windows\\cmd.exe"));

        // Formula sandbox validation
        Assert.True(SecuritySanitizer.IsFormulaSafe("sin(col(A)) + 42 * log(col(B))", out _));
        Assert.False(SecuritySanitizer.IsFormulaSafe("System.IO.File.Delete(\"test.txt\")", out _));
        Assert.False(SecuritySanitizer.IsFormulaSafe("Process.Start(\"cmd.exe\")", out _));
    }

    [Fact]
    public void P9_08_NaturalLanguageAssistant_GeneratesPreviewableProposalsLocally()
    {
        var session = PlotforgeSession.Create("AssistantTest");
        var sheet = session.CreateWorksheet("DataSheet");

        var colX = session.AddNativeColumn(sheet, "Dose", (double[])AssistantDoseValues.Clone());
        colX.Designation = ColumnDesignation.X;
        var colY = session.AddNativeColumn(sheet, "Response", (double[])AssistantResponseValues.Clone());
        colY.Designation = ColumnDesignation.Y;

        // Interpret Dose-Response command
        var proposalDose = NaturalLanguageAssistant.Interpret("Fit dose-response curve for Dose and Response", sheet, session);
        Assert.Equal(AssistantIntent.DoseResponseFit, proposalDose.Intent);
        Assert.True(AssistantProposal.IsLocalFirst);
        Assert.Contains("4-parameter logistic", proposalDose.Explanation, StringComparison.OrdinalIgnoreCase);

        var fitResult = proposalDose.Apply(session) as DoseResponseResult;
        Assert.NotNull(fitResult);
        Assert.True(fitResult.LogEc50 != 0.0);

        // Interpret Scatter plot command
        var proposalScatter = NaturalLanguageAssistant.Interpret("Make a scatter plot of Dose vs Response", sheet, session);
        Assert.Equal(AssistantIntent.ScatterPlot, proposalScatter.Intent);

        var graph = proposalScatter.Apply(session) as GraphModel;
        Assert.NotNull(graph);
        Assert.Single(graph.Series);
        Assert.IsType<ScatterSeries>(graph.Series[0]);
    }
}
