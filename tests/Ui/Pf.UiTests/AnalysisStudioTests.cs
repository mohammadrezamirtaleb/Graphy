using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Pf.Api;
using Pf.App.Views;
using Pf.Data;

namespace Pf.UiTests;

public sealed class AnalysisStudioTests
{
    [Fact]
    public void Dialogs_LoadAndPresentApiBackedOperations()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
                session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3 });
                using var dialog = new AnalysisDialog(session, sheet);
                dialog.Measure(new Size(1040, 720)); dialog.Arrange(new Rect(0, 0, 1040, 720));
                var operations = Assert.IsType<ComboBox>(dialog.FindName("OperationPicker"));
                Assert.True(operations.Items.Count >= 16);
                Assert.NotNull(operations.SelectedItem);
                sheet.AddColumn(new TextColumn("Input", ["sample-1", "control-2"]));
                sheet.AddColumn(new TextColumn("Output", ["", ""]));
                var smart = new SmartFormulaDialog(session, sheet);
                Assert.Equal("trim()", Assert.IsType<TextBox>(smart.FindName("RuleBox")).Text);
                Assert.Equal(2, Assert.IsType<ComboBox>(smart.FindName("SourcePicker")).Items.Count);
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }
}
