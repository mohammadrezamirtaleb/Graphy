using Pf.Api;
using Pf.Data;
using Pf.Scripting;

namespace Pf.UnitTests;

public sealed class WorkflowContractTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"graphy-workflow-{Guid.NewGuid():N}");

    public WorkflowContractTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void Cleaning_CreatesFiniteAlignedOutputAndPreservesRawInput()
    {
        string file = Path.Combine(_directory, "raw.csv");
        File.WriteAllText(file, "X,Y\n1,2\n2,NaN\n3,6\n4,8");
        var pipeline = new WorkflowPipeline();
        pipeline.Steps.Add(new(WorkflowStepType.Import, "Import"));
        pipeline.Steps.Add(new(WorkflowStepType.CleanData, "Clean"));
        var session = PlotforgeSession.Create();
        var result = pipeline.Execute(session, file, _directory);
        Assert.True(result.Success, result.ErrorMessage);
        var books = session.Project.RootFolder.Items.OfType<Workbook>().ToArray();
        Assert.Equal(2, books.Length);
        var raw = books[0].Sheets.Single(sheet => sheet.ColumnCount > 0);
        var cleaned = books[1][0];
        Assert.Equal(4, raw.RowCount);
        Assert.True(double.IsNaN(Assert.IsType<NativeColumn<double>>(raw["Y"])[1]));
        Assert.Equal(new[] { 1.0, 3, 4 }, Assert.IsType<NativeColumn<double>>(cleaned["X"]).AsReadOnlySpan().ToArray());
        Assert.Equal(new[] { 2.0, 6, 8 }, Assert.IsType<NativeColumn<double>>(cleaned["Y"]).AsReadOnlySpan().ToArray());
        session.Undo();
        Assert.Single(session.Project.RootFolder.Items.OfType<Workbook>());
        session.Redo();
        Assert.Equal(2, session.Project.RootFolder.Items.OfType<Workbook>().Count());
        Assert.Equal("ExtractFiniteRows", session.Audit.Entries.First(entry => entry.ActionDescription == "ExtractFiniteRows").ActionDescription);
    }

    [Theory]
    [InlineData(WorkflowStepType.CleanData)]
    [InlineData(WorkflowStepType.CreatePlot)]
    [InlineData(WorkflowStepType.ExportReport)]
    [InlineData((WorkflowStepType)999)]
    public void MissingPrerequisitesAndUnknownSteps_FailWithoutProjectChanges(WorkflowStepType type)
    {
        var pipeline = new WorkflowPipeline();
        pipeline.Steps.Add(new(type, "Invalid step"));
        var session = PlotforgeSession.Create();
        var result = pipeline.Execute(session, "unused.csv", _directory);
        Assert.False(result.Success);
        Assert.NotEmpty(result.ErrorMessage!);
        Assert.Empty(session.Project.RootFolder.Items);
        Assert.False(session.Commands.CanUndo);
    }

    [Theory]
    [InlineData(WorkflowStepType.CreatePlot)]
    [InlineData(WorkflowStepType.FitModel)]
    public void PairedDataSteps_RejectSingleColumnInput(WorkflowStepType type)
    {
        string file = Path.Combine(_directory, "single.csv");
        File.WriteAllText(file, "Y\n1\n2\n3");
        var pipeline = new WorkflowPipeline();
        pipeline.Steps.Add(new(WorkflowStepType.Import, "Import"));
        pipeline.Steps.Add(new(type, "Requires pairs"));
        var result = pipeline.Execute(PlotforgeSession.Create(), file, _directory);
        Assert.False(result.Success);
        Assert.NotEmpty(result.ErrorMessage!);
    }

    [Theory]
    [InlineData(WorkflowStepType.FitModel, "Model", "Gaussian")]
    [InlineData(WorkflowStepType.CleanData, "Method", "InventedMethod")]
    [InlineData(WorkflowStepType.CleanData, "ReplaceMissing", "0")]
    [InlineData(WorkflowStepType.FitModel, "InitialValues", "1,2")]
    public void UnsupportedSettings_AreRejectedBeforeImport(WorkflowStepType type, string key, string value)
    {
        string file = Path.Combine(_directory, "data.csv");
        File.WriteAllText(file, "X,Y\n1,2\n2,4\n3,6");
        var pipeline = new WorkflowPipeline();
        pipeline.Steps.Add(new(WorkflowStepType.Import, "Import"));
        pipeline.Steps.Add(new(type, "Unsupported") { Options = { [key] = value } });
        var session = PlotforgeSession.Create();
        var result = pipeline.Execute(session, file, _directory);
        Assert.False(result.Success);
        Assert.Empty(session.Project.RootFolder.Items);
        Assert.False(session.Commands.CanUndo);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
