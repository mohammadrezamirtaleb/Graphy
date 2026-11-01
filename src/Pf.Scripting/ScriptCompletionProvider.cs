using System;
using System.Collections.Generic;
using System.Linq;

namespace Pf.Scripting;

public enum CompletionItemKind
{
    Keyword,
    Method,
    Property,
    Class,
    Variable
}

public record CompletionItem(string Label, string InsertText, CompletionItemKind Kind, string Documentation);

/// <summary>
/// Provides code completion suggestions for Plotforge scripting console and editor.
/// </summary>
public static class ScriptCompletionProvider
{
    private static readonly List<CompletionItem> GlobalCompletions =
    [
        new("session", "session", CompletionItemKind.Variable, "The active PlotforgeSession instance."),
        new("var", "var ", CompletionItemKind.Keyword, "Declare an implicitly typed local variable."),
        new("new", "new ", CompletionItemKind.Keyword, "Create a new object instance."),
        new("if", "if ()", CompletionItemKind.Keyword, "Conditional branch."),
        new("for", "for (int i = 0; i < ; i++)", CompletionItemKind.Keyword, "For loop construct."),
        new("foreach", "foreach (var item in )", CompletionItemKind.Keyword, "Foreach loop construct."),
        new("Console.WriteLine", "Console.WriteLine()", CompletionItemKind.Method, "Write a line to standard output."),
    ];

    private static readonly List<CompletionItem> SessionCompletions =
    [
        new("CreateWorksheet", "CreateWorksheet(\"Sheet1\")", CompletionItemKind.Method, "Creates a worksheet in a new workbook through the command stream."),
        new("AddWorkbook", "AddWorkbook(\"Book1\")", CompletionItemKind.Method, "Adds a new workbook to the project."),
        new("AddNativeColumn", "AddNativeColumn(sheet, \"Name\", data)", CompletionItemKind.Method, "Adds a typed contiguous column to a worksheet."),
        new("ImportCsv", "ImportCsv(\"path.csv\")", CompletionItemKind.Method, "Imports a CSV or delimiter-separated file into a worksheet."),
        new("ImportExcel", "ImportExcel(\"path.xlsx\")", CompletionItemKind.Method, "Imports an Excel spreadsheet workbook."),
        new("CreateGraph", "CreateGraph(\"Graph1\")", CompletionItemKind.Method, "Creates a new graph window in the project."),
        new("AddLinePlot", "AddLinePlot(graph, yCol, xCol)", CompletionItemKind.Method, "Adds a 2D line plot to a graph."),
        new("AddScatterPlot", "AddScatterPlot(graph, yCol, xCol)", CompletionItemKind.Method, "Adds a 2D scatter plot to a graph."),
        new("AddBarPlot", "AddBarPlot(graph, yCol, xCol)", CompletionItemKind.Method, "Adds a bar chart to a graph."),
        new("AddHistogramPlot", "AddHistogramPlot(graph, yCol)", CompletionItemKind.Method, "Adds a statistical histogram to a graph."),
        new("AddBoxPlot", "AddBoxPlot(graph, yCol)", CompletionItemKind.Method, "Adds a box plot to a graph."),
        new("AddViolinPlot", "AddViolinPlot(graph, yCol)", CompletionItemKind.Method, "Adds a violin plot to a graph."),
        new("AddHeatmapPlot", "AddHeatmapPlot(graph, matrix)", CompletionItemKind.Method, "Adds a 2D heatmap plot to a graph."),
        new("AddContourPlot", "AddContourPlot(graph, matrix)", CompletionItemKind.Method, "Adds a 2D contour isoline plot to a graph."),
        new("AddPolarPlot", "AddPolarPlot(graph, thetaCol, rCol)", CompletionItemKind.Method, "Adds a polar coordinate plot to a graph."),
        new("AddScatter3DPlot", "AddScatter3DPlot(graph, xCol, yCol, zCol)", CompletionItemKind.Method, "Adds a 3D scatter plot to a graph."),
        new("AddSurface3DPlot", "AddSurface3DPlot(graph, matrix)", CompletionItemKind.Method, "Adds a 3D surface plot to a graph."),
        new("RenderGraphToPng", "RenderGraphToPng(graph, 800, 600)", CompletionItemKind.Method, "Renders graph to a PNG image byte array."),
        new("RenderGraphToPdf", "RenderGraphToPdf(graph, 800, 600)", CompletionItemKind.Method, "Renders graph to a PDF document byte array."),
        new("RenderGraphToSvg", "RenderGraphToSvg(graph, 800, 600)", CompletionItemKind.Method, "Renders graph to an SVG string."),
        new("ExportGraphToFile", "ExportGraphToFile(graph, \"path.png\", 800, 600)", CompletionItemKind.Method, "Exports graph to a file on disk (PNG, PDF, SVG)."),
        new("Save", "Save(\"project.pfp\")", CompletionItemKind.Method, "Saves project to disk."),
        new("Undo", "Undo()", CompletionItemKind.Method, "Reverts the last command."),
        new("Redo", "Redo()", CompletionItemKind.Method, "Re-applies the last undone command.")
    ];

    public static IReadOnlyList<CompletionItem> GetCompletions(string source, int cursorPosition)
    {
        if (string.IsNullOrEmpty(source) || cursorPosition < 0 || cursorPosition > source.Length)
        {
            return GlobalCompletions;
        }

        string textBefore = source[..cursorPosition];

        // If preceded by "session." or "api."
        if (textBefore.EndsWith("session.", StringComparison.OrdinalIgnoreCase) ||
            textBefore.EndsWith("api.", StringComparison.OrdinalIgnoreCase))
        {
            return SessionCompletions;
        }

        // Check if typing a member of session (e.g. "session.Add")
        int lastDot = textBefore.LastIndexOf('.');
        if (lastDot >= 0)
        {
            string targetObj = textBefore[..lastDot].Trim();
            if (targetObj.EndsWith("session", StringComparison.OrdinalIgnoreCase) ||
                targetObj.EndsWith("api", StringComparison.OrdinalIgnoreCase))
            {
                string memberPrefix = textBefore[(lastDot + 1)..];
                return SessionCompletions
                    .Where(c => c.Label.StartsWith(memberPrefix, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
        }

        // Global word prefix
        int wordStart = cursorPosition - 1;
        while (wordStart >= 0 && (char.IsLetterOrDigit(source[wordStart]) || source[wordStart] == '_'))
        {
            wordStart--;
        }
        string prefix = source[(wordStart + 1)..cursorPosition];

        if (string.IsNullOrWhiteSpace(prefix)) return GlobalCompletions;

        return GlobalCompletions
            .Concat(SessionCompletions)
            .Where(c => c.Label.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
