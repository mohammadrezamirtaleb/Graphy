using System;
using FsCheck;
using FsCheck.Xunit;
using Pf.Core;
using Pf.Data;
using Xunit;

namespace Pf.UnitTests;

public class ObjectModelTests
{
    [Fact]
    public void ProjectHierarchy_MaintainsParentReferencesAndTimestamps()
    {
        var project = new Project("Experiment_2026");
        var folder = project.RootFolder.AddFolder("Spectra");
        var workbook = new Workbook("RunA");
        folder.AddItem(workbook);

        var sheet = workbook["Sheet1"];
        var col = new NativeColumn<double>("Wavelength", 100);
        sheet.AddColumn(col);

        Assert.Equal("Experiment_2026", project.Name);
        Assert.Equal(project.RootFolder, folder.Parent);
        Assert.Equal(folder, workbook.Parent);
        Assert.Equal(workbook, sheet.Parent);
        Assert.Equal(sheet, col.Parent);

        Assert.True(project.Id != Guid.Empty);
        Assert.True(col.Id != Guid.Empty);
    }

    [Theory]
    [InlineData("Col/A")]
    [InlineData("Col\\B")]
    [InlineData("Col:C")]
    [InlineData("Col*D")]
    [InlineData("Col?E")]
    [InlineData("Col\"F")]
    [InlineData("Col<G")]
    [InlineData("Col>H")]
    [InlineData("Col|I")]
    [InlineData("")]
    [InlineData("   ")]
    public void NamingRules_RejectInvalidCharactersOrWhitespace(string invalidName)
    {
        Assert.ThrowsAny<ArgumentException>(() => new Folder(invalidName));
        Assert.ThrowsAny<ArgumentException>(() => new NativeColumn<double>(invalidName, 0));
    }

    [Fact]
    public void ColumnMask_AndUserParameters_WorkCorrectly()
    {
        var col = new NativeColumn<double>("Voltage", 1000);
        col.UserParameters["Operator"] = "Dr. Curie";
        col.UserParameters["Instrument"] = "Potentiostat 5000";

        Assert.Equal("Dr. Curie", col.UserParameters["Operator"]);

        // Test mask
        Assert.Equal(0, col.Mask.MaskedCount);
        col.Mask.SetMasked(10, true);
        col.Mask.SetMasked(15, true);

        Assert.True(col.Mask.IsMasked(10));
        Assert.True(col.Mask.IsMasked(15));
        Assert.False(col.Mask.IsMasked(11));
        Assert.Equal(2, col.Mask.MaskedCount);

        col.Mask.Clear();
        Assert.Equal(0, col.Mask.MaskedCount);
    }

    [Fact]
    public void MirrorColumn_ZeroAllocation_AndInstantPropagation_AndConvert()
    {
        const int size = 1_000_000;
        var native = new NativeColumn<double>("Original", size)
        {
            Units = "mV",
            LongName = "Output Voltage"
        };
        native[500] = 42.0;

        long memBefore = GC.GetAllocatedBytesForCurrentThread();
        var mirror = new MirrorColumn<double>("MirrorView", native);
        long memAfter = GC.GetAllocatedBytesForCurrentThread();

        // Mirror should not allocate duplicate 8 MB buffer
        Assert.True(memAfter - memBefore < 50_000, "Mirror creation allocated more than 50KB!");

        // Value reads directly from source
        Assert.Equal(42.0, mirror[500]);
        Assert.Equal("mV", mirror.Units);

        // Mutating source propagates to mirror instantly
        native[500] = 99.5;
        Assert.Equal(99.5, mirror[500]);

        // Attempting to edit mirror directly is forbidden
        Assert.Throws<InvalidOperationException>(() => mirror[500] = 123.0);

        // Converting to native creates an independent copy
        var independent = mirror.ConvertToNative();
        Assert.Equal(99.5, independent[500]);

        // Changing independent does not affect original
        independent[500] = 1000.0;
        Assert.Equal(99.5, native[500]);
    }

    [Property(MaxTest = 50)]
    public bool FsCheck_ValidNames_CanBeAssignedAndRead(NonNull<string> input)
    {
        // Sanitize string to have valid characters
        string sanitized = input.Item.Replace('/', '_')
                                     .Replace('\\', '_')
                                     .Replace(':', '_')
                                     .Replace('*', '_')
                                     .Replace('?', '_')
                                     .Replace('"', '_')
                                     .Replace('<', '_')
                                     .Replace('>', '_')
                                     .Replace('|', '_')
                                     .Trim();

        if (string.IsNullOrWhiteSpace(sanitized)) return true;

        var folder = new Folder(sanitized);
        return string.Equals(folder.Name, sanitized, StringComparison.Ordinal);
    }
}
