using System;
using System.Data;
using System.Globalization;
using Pf.Api;
using Pf.Data;
using Pf.IO;
using Xunit;

namespace Pf.UnitTests;

public sealed class DatabaseImportTests
{
    [Fact]
    public void ReadSnapshot_PreservesTypesNullsAndPrecisionAndCanBeUndone()
    {
        using var data = new DataTable { Locale = CultureInfo.InvariantCulture };
        data.Columns.Add("ID", typeof(long));
        data.Columns.Add("Value", typeof(double));
        data.Columns.Add("Exact", typeof(decimal));
        data.Columns.Add("Notes", typeof(string));
        data.Rows.Add(9007199254740993L, 1.5, 1.234567890123456789m, "First");
        data.Rows.Add(DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value);
        data.Rows.Add(3L, 3.0, 3m, "Beyond limit");
        using var reader = data.CreateDataReader();

        var snapshot = DatabaseImporter.ReadSnapshot(reader, "dbo/Table", 2);
        var sheet = snapshot.Worksheet;
        Assert.True(snapshot.IsTruncated);
        Assert.Equal(2, sheet.RowCount);
        Assert.Equal("dbo_Table", sheet.Name);
        var ids = Assert.IsType<NativeColumn<long>>(sheet[0]);
        Assert.Equal(9007199254740993L, ids[0]);
        Assert.True(ids.Mask.IsMasked(1));
        var values = Assert.IsType<NativeColumn<double>>(sheet[1]);
        Assert.Equal(1.5, values[0]);
        Assert.True(double.IsNaN(values[1]));
        Assert.Equal("1.234567890123456789", Assert.IsType<TextColumn>(sheet[2])[0]);
        Assert.True(sheet[3].Mask.IsMasked(1));

        var session = PlotforgeSession.Create();
        Assert.Same(sheet, session.AddDatabaseSnapshot(snapshot));
        var workbook = Assert.IsType<Workbook>(sheet.Parent);
        session.Commands.Undo();
        Assert.DoesNotContain(workbook, session.Project.RootFolder.Items);
        session.Commands.Redo();
        Assert.Contains(workbook, session.Project.RootFolder.Items);
    }

    [Fact]
    public void ReadSnapshot_ExactLimitDoesNotReportTruncation()
    {
        using var data = new DataTable { Locale = CultureInfo.InvariantCulture };
        data.Columns.Add("Name");
        data.Rows.Add("Only row");
        using var reader = data.CreateDataReader();
        var snapshot = DatabaseImporter.ReadSnapshot(reader, "Example", 1);
        Assert.False(snapshot.IsTruncated);
        Assert.Equal("Only row", Assert.IsType<TextColumn>(snapshot.Worksheet[0])[0]);
    }
}
