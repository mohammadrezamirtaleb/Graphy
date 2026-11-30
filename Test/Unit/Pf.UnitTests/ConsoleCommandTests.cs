using Pf.Api;
using Pf.Data;

namespace Pf.UnitTests;

public sealed class ConsoleCommandTests
{
    [Fact]
    public void ReadOnlyExpressionsAndRejectedEdits_PreserveHistoryAndAudit()
    {
        var session = PlotforgeSession.Create();
        var sheet = session.CreateWorksheet();
        var column = session.AddNativeColumn(sheet, "Y", new double[2]);
        int history = session.Commands.UndoHistory.Count;
        int audit = session.Audit.Count;
        Assert.Equal("3.75", session.ExecuteConsoleCommand("1.25 + 2.5", sheet).Output);
        Assert.False(session.ExecuteConsoleCommand("set Y 1 missing_variable", sheet).Success);
        Assert.False(session.ExecuteConsoleCommand("set Y 2147483648 2", sheet).Success);
        Assert.False(session.ExecuteConsoleCommand("set Y 1 1\nset Y 2 2", sheet).Success);
        Assert.False(session.ExecuteConsoleCommand(new string('1', 4097), sheet).Success);
        Assert.Equal(0, column[0]);
        Assert.Equal(history, session.Commands.UndoHistory.Count);
        Assert.Equal(audit, session.Audit.Count);
    }

    [Fact]
    public void CellExpressions_UseRequestedRowAndRecordOneApiMutation()
    {
        var session = PlotforgeSession.Create();
        var sheet = session.CreateWorksheet();
        var x = session.AddNativeColumn(sheet, "X", new[] { 2.0, 5 });
        var y = session.AddNativeColumn(sheet, "Y", new double[2]);
        session.Commands.Clear();
        int audit = session.Audit.Count;
        var result = session.ExecuteConsoleCommand("set Y 2 X * 3", sheet);
        Assert.True(result.Success, result.Output);
        Assert.True(result.StateChanged);
        Assert.Equal(15, y[1]);
        Assert.Equal(5, x[1]);
        Assert.Single(session.Commands.UndoHistory);
        Assert.Equal(audit + 1, session.Audit.Count);
        Assert.Equal("EditCell", session.Audit.Entries[^1].ActionDescription);
        Assert.True(session.ExecuteConsoleCommand("undo", sheet).Success);
        Assert.Equal(0, y[1]);
        Assert.True(session.ExecuteConsoleCommand("redo", sheet).Success);
        Assert.Equal(15, y[1]);
        Assert.True(session.VerifyAuditLog().IsValid);
    }

    [Fact]
    public void ForeignAndReadOnlyColumns_AreRejected()
    {
        var session = PlotforgeSession.Create();
        var other = PlotforgeSession.Create();
        var foreign = other.CreateWorksheet();
        var native = other.AddNativeColumn(foreign, "Y", new double[2]);
        var sheet = session.CreateWorksheet();
        session.AddMirrorColumn(sheet, "Mirror", native);
        Assert.False(session.ExecuteConsoleCommand("set Y 1 5", foreign).Success);
        Assert.False(session.ExecuteConsoleCommand("set Mirror 1 5", sheet).Success);
        Assert.False(session.ExecuteConsoleCommand("set Y 1 5").Success);
        Assert.Equal(0, native[0]);
    }
}
