using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Pf.Api;
using Pf.IO;

namespace Pf.App.Views;

/// <summary>Selects an ODBC table and reads a snapshot before the project is modified.</summary>
public partial class DatabaseImportDialog : Window
{
    private const int RowLimit = 100_000;
    private bool _busy;
    private bool _closed;
    private (string Dsn, string User, string Password)? _listedSource;

    /// <summary>The selected table snapshot after a successful import.</summary>
    public DatabaseSnapshot? Snapshot { get; private set; }

    /// <summary>Creates an import dialog using the current Graphy palette.</summary>
    public DatabaseImportDialog()
    {
        InitializeComponent();
        DsnBox.TextChanged += (_, _) => InvalidateTables();
        UserBox.TextChanged += (_, _) => InvalidateTables();
        PasswordInput.PasswordChanged += (_, _) => InvalidateTables();
    }

    private void InvalidateTables()
    {
        _listedSource = null;
        TablePicker.ItemsSource = null;
        SetBusy(false);
    }

    private void OnBrowseSource(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Database sources|*.dsn;*.mdb;*.accdb|ODBC file data sources|*.dsn|Microsoft Access databases|*.mdb;*.accdb"
        };
        if (picker.ShowDialog(this) == true) DsnBox.Text = picker.FileName;
    }

    private async void OnListTables(object sender, RoutedEventArgs e)
    {
        var source = (Dsn: DsnBox.Text.Trim(), User: UserBox.Text.Trim(), Password: PasswordInput.Password);
        if (source.Dsn.Length == 0)
        {
            StatusLabel.Text = "Enter a configured ODBC data source or choose a file";
            DsnBox.Focus();
            return;
        }
        InvalidateTables();
        SetBusy(true);
        StatusLabel.Text = "Listing tables";
        try
        {
            var tables = await Task.Run(() => PlotforgeSession.ListDatabaseTables(source.Dsn, source.User, source.Password)).ConfigureAwait(true);
            if (_closed) return;
            _listedSource = source;
            TablePicker.ItemsSource = tables;
            TablePicker.SelectedIndex = tables.Count > 0 ? 0 : -1;
            StatusLabel.Text = tables.Count > 0 ? "Select a table or view to import" : "The data source returned no visible tables or views";
        }
        catch (Exception error) when (error is DbException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            if (!_closed) StatusLabel.Text = "Could not list tables. Check the ODBC data source, driver and credentials.";
        }
        finally { if (!_closed) SetBusy(false); }
    }

    private async void OnImportTable(object sender, RoutedEventArgs e)
    {
        if (_listedSource is not { } source || TablePicker.SelectedItem is not DatabaseTable table) return;
        SetBusy(true);
        StatusLabel.Text = "Reading table";
        try
        {
            Snapshot = await Task.Run(() => PlotforgeSession.ReadDatabaseTable(source.Dsn, table, RowLimit, source.User, source.Password))
                .ConfigureAwait(true);
            if (!_closed) DialogResult = true;
        }
        catch (Exception error) when (error is DbException or InvalidOperationException or ArgumentException or IOException or NotSupportedException or FormatException or OverflowException)
        {
            if (!_closed) StatusLabel.Text = "Could not read this table. Check that the table is available and you have permission to read it.";
        }
        finally { if (!_closed) SetBusy(false); }
    }

    private void OnTableSelected(object sender, SelectionChangedEventArgs e)
    {
        if (ImportButton != null) ImportButton.IsEnabled = !_busy && TablePicker.SelectedItem is DatabaseTable;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        SourceInputs.IsEnabled = !busy;
        TablePicker.IsEnabled = !busy && _listedSource.HasValue;
        ImportButton.IsEnabled = !busy && TablePicker.SelectedItem is DatabaseTable;
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _listedSource = null;
        PasswordInput.Clear();
        base.OnClosed(e);
    }
}
