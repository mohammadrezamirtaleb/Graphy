using System.Globalization;
using Pf.Data;
using Pf.IO;

namespace Pf.Api;

public sealed partial class PlotforgeSession
{
    /// <summary>Lists tables from a Windows ODBC data source without changing the project.</summary>
    public static IReadOnlyList<DatabaseTable> ListDatabaseTables(string dsn, string? user = null, string? password = null) =>
        DatabaseImporter.ListTables(dsn, user, password);

    /// <summary>Reads a database snapshot without changing the project.</summary>
    public static DatabaseSnapshot ReadDatabaseTable(string dsn, DatabaseTable table, int rowLimit, string? user = null, string? password = null) =>
        DatabaseImporter.ReadTable(dsn, table, rowLimit, user, password);

    /// <summary>Adds an imported snapshot as an undoable workbook.</summary>
    public Worksheet AddDatabaseSnapshot(DatabaseSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var sheet = snapshot.Worksheet;
        if (sheet.Parent != null) throw new ArgumentException("This snapshot is already attached to a workbook.", nameof(snapshot));
        var folder = Project.RootFolder;
        string name = sheet.Name;
        for (int suffix = 2; folder.Items.Any(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)); suffix++)
            name = sheet.Name + " (" + suffix.ToString(CultureInfo.InvariantCulture) + ")";

        var workbook = new Workbook(name);
        workbook.RemoveSheet(workbook.Sheets[0]);
        workbook.AddSheet(sheet);
        var command = new AttachWorkbookCommand(folder, workbook, "Import database table", "ImportDatabaseSnapshot()");
        Commands.Execute(command);
        Audit.Append(Environment.UserName, "ImportDatabaseSnapshot", command.ToScript(), sheet.Id.ToString("N"));
        return sheet;
    }
}
