using System;
using System.Windows;
using Pf.Api;

namespace Pf.App.Views;

public partial class TourDialog : Window
{
    public SampleProjectType? SelectedSample { get; private set; }
    public bool ShowOnStartup => ShowTourOnStartupCheckBox.IsChecked ?? true;

    public TourDialog(bool showOnStartup = true)
    {
        InitializeComponent();
        ShowTourOnStartupCheckBox.IsChecked = showOnStartup;
    }

    private void OnLoadSpectroscopy_Click(object sender, RoutedEventArgs e)
    {
        SelectedSample = SampleProjectType.Spectroscopy;
        DialogResult = true;
        Close();
    }

    private void OnLoadSensorKinetics_Click(object sender, RoutedEventArgs e)
    {
        SelectedSample = SampleProjectType.SensorKinetics;
        DialogResult = true;
        Close();
    }

    private void OnLoadDoseResponse_Click(object sender, RoutedEventArgs e)
    {
        SelectedSample = SampleProjectType.DoseResponse;
        DialogResult = true;
        Close();
    }

    private void OnClose_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
