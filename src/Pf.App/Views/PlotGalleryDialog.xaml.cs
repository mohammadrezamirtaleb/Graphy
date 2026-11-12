// <copyright file="PlotGalleryDialog.xaml.cs" company="Plotforge">
// Copyright (c) Plotforge. All rights reserved.
// Licensed under the Apache License, Version 2.0.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Pf.App.Models;
using Pf.App.ViewModels;

namespace Pf.App.Views;

/// <summary>
/// Interaction logic for PlotGalleryDialog.xaml implementing OriginPro-matching plot tabs.
/// </summary>
public partial class PlotGalleryDialog : Window
{
    private readonly MainViewModel _mainViewModel;

    public PlotTypeEntry? SelectedPlot { get; private set; }

    public PlotGalleryDialog(MainViewModel mainViewModel)
    {
        InitializeComponent();
        _mainViewModel = mainViewModel ?? throw new ArgumentNullException(nameof(mainViewModel));
        UpdateDisplay();
    }

    private void OnCategorySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateDisplay();
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateDisplay();
    }

    private void OnClearSearchClicked(object sender, RoutedEventArgs e)
    {
        SearchTextBox.Text = string.Empty;
    }

    private void UpdateDisplay()
    {
        if (PlotsItemsControl == null) return;

        string query = SearchTextBox?.Text?.Trim().ToUpperInvariant() ?? string.Empty;

        if (string.IsNullOrEmpty(query))
        {
            if (CategoryListBox?.SelectedItem is PlotTabCategory selectedCat)
            {
                PlotsItemsControl.ItemsSource = selectedCat.Plots;
                if (StatusInfoText != null)
                {
                    StatusInfoText.Text = $"{selectedCat.Name}: {selectedCat.Plots.Count(plot => plot.IsAvailable)} supported plot types.";
                }
            }
        }
        else
        {
            var matches = new List<PlotTypeEntry>();
            foreach (var cat in PlotGalleryCatalog.Categories)
            {
                foreach (var p in cat.Plots)
                {
                    if (p.Name.ToUpperInvariant().Contains(query, StringComparison.Ordinal) ||
                        p.Category.ToUpperInvariant().Contains(query, StringComparison.Ordinal) ||
                        p.Description.ToUpperInvariant().Contains(query, StringComparison.Ordinal))
                    {
                        matches.Add(p);
                    }
                }
            }
            PlotsItemsControl.ItemsSource = matches;
            if (StatusInfoText != null)
            {
                StatusInfoText.Text = $"Found {matches.Count} plot types matching '{SearchTextBox?.Text}'.";
            }
        }
    }

    private void OnPlotTileClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: PlotTypeEntry { Kind: { } kind } entry }) return;
        if (!_mainViewModel.TryCreateWorksheetPlot(kind))
        {
            StatusInfoText.Text = _mainViewModel.StatusText;
            return;
        }
        SelectedPlot = entry;
        DialogResult = true;
    }

    private void OnGraphMakerClicked(object sender, RoutedEventArgs e)
    {
        _mainViewModel.OpenPlotSetup();
        Close();
    }

    private void OnTemplateLibraryClicked(object sender, RoutedEventArgs e)
    {
        // Select Extended Templates tab
        CategoryListBox.SelectedIndex = PlotGalleryCatalog.Categories.Count - 1;
    }

    private void OnOpenPlotSetupClicked(object sender, RoutedEventArgs e)
    {
        _mainViewModel.OpenPlotSetup();
        Close();
    }

    private void OnCloseClicked(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
