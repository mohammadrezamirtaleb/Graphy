using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using Pf.Data;

namespace Pf.IO;

/// <summary>A table or view exposed by a database driver.</summary>
public sealed record DatabaseTable(string Catalog, string Schema, string Name)
{
    /// <summary>Shows the table name with its schema where available.</summary>
    public string DisplayName => string.Join(".", new[] { Catalog, Schema, Name }.Where(value => value.Length > 0));
}

/// <summary>A worksheet snapshot with an indication that the row limit was reached.</summary>
public sealed record DatabaseSnapshot(Worksheet Worksheet, bool IsTruncated);

/// <summary>Lists and reads database tables through an installed ODBC driver.</summary>
public static class DatabaseImporter
{
    /// <summary>Lists tables and views visible to the selected data source.</summary>
    public static IReadOnlyList<DatabaseTable> ListTables(string dsn, string? user = null, string? password = null)
    {
        using var connection = Open(dsn, user, password);
        using var schema = connection.GetSchema("Tables");
        return schema.Rows.Cast<DataRow>()
            .Where(row => ReadMetadata(row, "TABLE_TYPE") is "TABLE" or "VIEW" or "BASE TABLE")
            .Select(row => new DatabaseTable(ReadMetadata(row, "TABLE_CAT"), ReadMetadata(row, "TABLE_SCHEM"), ReadMetadata(row, "TABLE_NAME")))
            .Where(table => table.Name.Length > 0).Distinct().OrderBy(table => table.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>Reads rows from a table or view using driver-specific identifier quoting.</summary>
    [SuppressMessage("Security", "CA2100:Review SQL queries for security vulnerabilities", Justification = "The SELECT is fixed and identifiers are quoted by the driver or validated for unquoted use.")]
    public static DatabaseSnapshot ReadTable(string dsn, DatabaseTable table, int rowLimit, string? user = null, string? password = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        using var connection = Open(dsn, user, password);
        using var quoting = new OdbcCommandBuilder();
        // Catalog qualification differs between drivers. The DSN selects the catalog.
        string tableName = QuoteIdentifier(quoting, connection, table.Name);
        if (table.Schema.Length != 0)
            tableName = QuoteIdentifier(quoting, connection, table.Schema) + "." + tableName;
        if (table.Catalog.Length != 0 && connection.Database.Length != 0 &&
            !string.Equals(table.Catalog, connection.Database, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Select a data source configured for the table's database.");

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM " + tableName;
        command.CommandTimeout = 30;
        using var reader = command.ExecuteReader(CommandBehavior.SingleResult);
        return ReadSnapshot(reader, table.Name, rowLimit);
    }

    /// <summary>Converts a result set to typed worksheet columns with database nulls marked as missing.</summary>
    public static DatabaseSnapshot ReadSnapshot(DbDataReader reader, string name, int rowLimit)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowLimit);
        if (reader.FieldCount == 0) throw new InvalidDataException("The database returned no columns.");

        var sheet = new Worksheet(SafeName(name, "Database table"));
        var columns = new ColumnBuffer[reader.FieldCount];
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < columns.Length; i++)
        {
            string baseName = SafeName(reader.GetName(i), "Column " + (i + 1).ToString(CultureInfo.InvariantCulture));
            string columnName = baseName;
            for (int suffix = 2; !names.Add(columnName); suffix++)
                columnName = baseName + "_" + suffix.ToString(CultureInfo.InvariantCulture);
            columns[i] = CreateBuffer(reader.GetFieldType(i), columnName);
        }

        int count = 0;
        while (count < rowLimit && reader.Read())
        {
            for (int i = 0; i < columns.Length; i++) columns[i].Add(reader, i, count);
            count++;
        }

        bool truncated = count == rowLimit && reader.Read();
        foreach (var column in columns) sheet.AddColumn(column.ToColumn());
        return new DatabaseSnapshot(sheet, truncated);
    }

    private static string QuoteIdentifier(OdbcCommandBuilder builder, OdbcConnection connection, string identifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        string quoted = builder.QuoteIdentifier(identifier, connection);
        if (string.Equals(quoted, identifier, StringComparison.Ordinal) &&
            !identifier.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
            throw new NotSupportedException("The driver cannot quote this table or schema name.");
        return quoted;
    }

    private static OdbcConnection Open(string dsn, string? user, string? password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dsn);
        string source = dsn.Trim();
        var builder = new OdbcConnectionStringBuilder();
        switch (Path.GetExtension(source).ToUpperInvariant())
        {
            case ".DSN":
                builder["FILEDSN"] = Path.GetFullPath(source);
                break;
            case ".MDB":
            case ".ACCDB":
                builder.Driver = "Microsoft Access Driver (*.mdb, *.accdb)";
                builder["DBQ"] = Path.GetFullPath(source);
                break;
            default:
                builder.Dsn = source;
                break;
        }
        if (!string.IsNullOrWhiteSpace(user)) builder["UID"] = user;
        if (!string.IsNullOrEmpty(password)) builder["PWD"] = password;
        var connection = new OdbcConnection(builder.ConnectionString);
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    private static string ReadMetadata(DataRow row, string name) =>
        row.Table.Columns.Contains(name) ? Convert.ToString(row[name], CultureInfo.InvariantCulture) ?? string.Empty : string.Empty;

    private static string SafeName(string name, string fallback) => string.IsNullOrWhiteSpace(name) ? fallback :
        string.Concat(name.Trim().Select(character => "\\/:*?\"<>|".Contains(character, StringComparison.Ordinal) ? '_' : character));

    private static ColumnBuffer CreateBuffer(Type type, string name)
    {
        if (type == typeof(double) || type == typeof(float))
            return new Buffer<double>(name, value => Convert.ToDouble(value, CultureInfo.InvariantCulture),
                (label, values) => new NativeColumn<double>(label, values), double.NaN);
        if (type == typeof(long) || type == typeof(int) || type == typeof(short) || type == typeof(byte) ||
            type == typeof(uint) || type == typeof(ushort) || type == typeof(sbyte))
            return new Buffer<long>(name, value => Convert.ToInt64(value, CultureInfo.InvariantCulture),
                (label, values) => new NativeColumn<long>(label, values), 0);
        if (type == typeof(bool))
            return new Buffer<bool>(name, value => (bool)value, (label, values) => new NativeColumn<bool>(label, values), false);
        if (type == typeof(DateTime))
            return new Buffer<DateTime>(name, value => (DateTime)value, (label, values) => new NativeColumn<DateTime>(label, values), default);
        return new Buffer<string>(name, FormatValue, (label, values) => new TextColumn(label, values), string.Empty);
    }

    private static string FormatValue(object value) => value switch
    {
        byte[] bytes => Convert.ToHexString(bytes),
        DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    private abstract class ColumnBuffer
    {
        public abstract void Add(DbDataReader reader, int ordinal, int row);
        public abstract ColumnBase ToColumn();
    }

    private sealed class Buffer<T>(string name, Func<object, T> convert, Func<string, T[], ColumnBase> create, T missing) : ColumnBuffer
    {
        private readonly List<T> _values = [];
        private readonly List<int> _missingRows = [];

        public override void Add(DbDataReader reader, int ordinal, int row)
        {
            if (reader.IsDBNull(ordinal))
            {
                _missingRows.Add(row);
                _values.Add(missing);
            }
            else _values.Add(convert(reader.GetValue(ordinal)));
        }

        public override ColumnBase ToColumn()
        {
            var column = create(name, _values.ToArray());
            foreach (int row in _missingRows) column.Mask.SetMasked(row, true);
            return column;
        }
    }
}
