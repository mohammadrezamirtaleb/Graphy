using Pf.Api;
using Pf.Data;

namespace Pf.UnitTests;

public sealed class WorksheetCleaningTests
{
    [Fact]
    public void Extraction_PreservesMetadataAlignmentAndIndependentBuffers()
    {
        var session = PlotforgeSession.Create();
        var source = session.CreateWorksheet("Measurements");
        source.UserParameterRows.Add("Instrument");
        var x = session.AddNativeColumn(source, "X", new[] { 1.0, 2, 3, 4 });
        var y = session.AddNativeColumn(source, "Y", new[] { 10.0, 20, double.PositiveInfinity, 40 });
        x.Mask.SetMasked(1, true);
        x.Units = "s";
        x.LongName = "Time";
        x.Comments = "Original";
        x.Designation = ColumnDesignation.X;
        x.UserParameters.Add("Instrument", "Sensor");
        session.Commands.Clear();
        var cleaned = session.ExtractFiniteRows(source);
        var cleanedX = Assert.IsType<NativeColumn<double>>(cleaned["X"]);
        Assert.Equal(new[] { 1.0, 4 }, cleanedX.AsReadOnlySpan().ToArray());
        Assert.Equal(new[] { 10.0, 40 }, Assert.IsType<NativeColumn<double>>(cleaned["Y"]).AsReadOnlySpan().ToArray());
        Assert.Equal(x.Units, cleanedX.Units);
        Assert.Equal(x.LongName, cleanedX.LongName);
        Assert.Equal(x.Comments, cleanedX.Comments);
        Assert.Equal(x.Designation, cleanedX.Designation);
        Assert.Equal("Sensor", cleanedX.UserParameters["Instrument"]);
        Assert.Contains("Instrument", cleaned.UserParameterRows);
        Assert.Equal(0, cleanedX.Mask.MaskedCount);
        Assert.Single(session.Commands.UndoHistory);
        session.SetCellValue(cleanedX, 0, 99);
        Assert.Equal(1, x[0]);
        Assert.True(double.IsPositiveInfinity(y[2]));
        Assert.True(session.VerifyAuditLog().IsValid);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InvalidInputs_DoNotAttachPartialOutputs(bool nonFinite)
    {
        var session = PlotforgeSession.Create();
        var sheet = session.CreateWorksheet();
        session.AddNativeColumn(sheet, "Y", new[] { double.NaN, double.PositiveInfinity });
        if (!nonFinite) sheet.AddColumn(new TextColumn("Labels", ["a", "b"]));
        session.Commands.Clear();
        int audit = session.Audit.Count;
        Assert.Throws(nonFinite ? typeof(InvalidOperationException) : typeof(ArgumentException),
            () => session.ExtractFiniteRows(sheet));
        Assert.Single(session.Project.RootFolder.Items);
        Assert.False(session.Commands.CanUndo);
        Assert.Equal(audit, session.Audit.Count);
    }

    [Fact]
    public void EmptyAndUnequalColumns_AreRejectedWithoutChangingHistory()
    {
        var session = PlotforgeSession.Create();
        var sheet = session.CreateWorksheet();
        var x = session.AddNativeColumn(sheet, "X", new double[1]);
        var y = session.AddNativeColumn(sheet, "Y", new double[2]);
        session.Commands.Clear();
        Assert.Throws<ArgumentException>(() => session.ExtractFiniteRows(sheet));
        x.Resize(0);
        y.Resize(0);
        Assert.Throws<ArgumentException>(() => session.ExtractFiniteRows(sheet));
        Assert.False(session.Commands.CanUndo);
        Assert.Single(session.Project.RootFolder.Items);
    }

    [Fact]
    public void ForeignWorksheet_IsRejected()
    {
        var session = PlotforgeSession.Create();
        var other = PlotforgeSession.Create();
        var sheet = other.CreateWorksheet();
        other.AddNativeColumn(sheet, "Y", new double[2]);
        Assert.Throws<ArgumentException>(() => session.ExtractFiniteRows(sheet));
        Assert.Empty(session.Project.RootFolder.Items);
        Assert.False(session.Commands.CanUndo);
    }
}
