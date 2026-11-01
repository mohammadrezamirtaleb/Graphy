using System.Windows;

namespace Pf.App.Views;

public partial class PlotSetupDialog : Window
{
    public PlotSetupDialog()
    {
        InitializeComponent();
    }

    private void OnActionClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
