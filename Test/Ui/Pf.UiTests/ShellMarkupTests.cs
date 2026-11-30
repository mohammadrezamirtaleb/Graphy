using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace Pf.UiTests;

public sealed class ShellMarkupTests
{
    [Theory]
    [InlineData("M", "Ctrl+Shift", "OpenMultiPanelLayoutCommand")]
    [InlineData("P", "Ctrl+Shift", "OpenPlotSetupCommand")]
    [InlineData("C", "Ctrl+Shift", "CopyGraphCommand")]
    [InlineData("E", "Ctrl", "ExportGraphCommand")]
    [InlineData("D1", "Ctrl", "SelectToolCommand")]
    [InlineData("D2", "Ctrl", "ZoomToolCommand")]
    [InlineData("D3", "Ctrl", "PanToolCommand")]
    [InlineData("D4", "Ctrl", "DataReaderToolCommand")]
    [InlineData("D5", "Ctrl", "ScreenReaderToolCommand")]
    [InlineData("D6", "Ctrl", "DataSelectorToolCommand")]
    [InlineData("D0", "Ctrl", "ResetZoomCommand")]
    public void AdvertisedShortcut_HasCommandBinding(string key, string modifiers, string command)
    {
        var shell = XDocument.Load(Path.Combine(System.AppContext.BaseDirectory, "Shell.xaml"));
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        Assert.Contains(shell.Descendants(presentation + "KeyBinding"), binding =>
            (string?)binding.Attribute("Key") == key &&
            (string?)binding.Attribute("Modifiers") == modifiers &&
            (string?)binding.Attribute("Command") == "{Binding " + command + "}");
    }

    [Fact]
    public void GraphToolbar_WrapsActionsAtNarrowWidths()
    {
        var shell = XDocument.Load(Path.Combine(System.AppContext.BaseDirectory, "Shell.xaml"));
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var pointer = shell.Descendants(presentation + "Button").Single(button =>
            (string?)button.Attribute("Command") == "{Binding SelectToolCommand}");
        Assert.Equal(presentation + "WrapPanel", pointer.Parent?.Name);
    }
}
