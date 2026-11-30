using System.Globalization;
using Pf.Analysis;
using Pf.Core;
using Pf.Data;

namespace Pf.Api;

public sealed partial class PlotforgeSession
{
    /// <summary>
    /// Copies complete, finite, unmasked rows from equally sized double columns
    /// to a new undoable workbook, preserving the original worksheet.
    /// </summary>
    public Worksheet ExtractFiniteRows(Worksheet source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!OwnsObject(source)) throw new ArgumentException("Select a worksheet from this project.", nameof(source));
        var columns = source.Columns.OfType<NativeColumn<double>>().ToArray();
        if (columns.Length == 0 || columns.Length != source.ColumnCount || source.RowCount == 0 ||
            columns.Any(column => column.RowCount != source.RowCount))
            throw new ArgumentException("Cleaning requires equally sized numeric double columns with data.", nameof(source));

        var include = new bool[source.RowCount];
        Array.Fill(include, true);
        foreach (var column in columns)
        {
            var values = column.AsReadOnlySpan();
            for (int row = 0; row < include.Length; row++)
                include[row] &= !column.Mask.IsMasked(row) && double.IsFinite(values[row]);
        }
        if (!include.Contains(true)) throw new InvalidOperationException("No complete finite unmasked rows remain.");
        var buffers = DataTools.ExtractRows(columns.Select(column => column.AsReadOnlySpan().ToArray()).ToArray(), include);
        var cleaned = new Worksheet(source.Name + "_Cleaned")
        {
            LongName = source.LongName,
            Comments = string.Create(CultureInfo.InvariantCulture, $"{source.Comments}\nFinite unmasked rows from worksheet {source.Id:N}.")
        };
        foreach (string label in source.UserParameterRows) cleaned.UserParameterRows.Add(label);
        for (int index = 0; index < columns.Length; index++)
        {
            var original = columns[index];
            var column = new NativeColumn<double>(original.Name, buffers[index])
            {
                LongName = original.LongName, Units = original.Units,
                Comments = original.Comments, Designation = original.Designation
            };
            foreach (var parameter in original.UserParameters) column.UserParameters.Add(parameter.Key, parameter.Value);
            cleaned.AddColumn(column);
        }

        string name = cleaned.Name;
        for (int suffix = 2; Project.RootFolder.Items.Any(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)); suffix++)
            name = cleaned.Name + "_" + suffix.ToString(CultureInfo.InvariantCulture);
        var workbook = new Workbook(name);
        workbook.RemoveSheet(workbook.Sheets[0]);
        workbook.AddSheet(cleaned);
        string sourceHash = StateHasher.ComputeWorksheetHash(source);
        var command = new AttachWorkbookCommand(Project.RootFolder, workbook, "Extract finite rows",
            string.Create(CultureInfo.InvariantCulture, $"ExtractFiniteRows({source.Id:N})"));
        Commands.Execute(command);
        Audit.Append(Environment.UserName, "ExtractFiniteRows", command.ToScript(), sourceHash);
        return cleaned;
    }
}
