using System;
using System.IO;
using System.Text;
using Pf.Data;
using Pf.IO;
using Xunit;

namespace Pf.LocaleTests;

public sealed class LocaleImportTests
{
    private static readonly string[] TestLocales = ["en-US", "de-DE", "fr-FR", "tr-TR", "ja-JP", "fa-IR", "ar-SA"];

    [Fact]
    public void EuropeanCsv_ImportsIdenticallyAcrossAllLocales()
    {
        string euroText = "Zeit (s);Spannung (V)\n0,1;1,55\n0,2;2,75\n0,3;3,95";

        string? baselineHash = null;

        foreach (var loc in TestLocales)
        {
            using (new CultureScope(loc))
            {
                using var ms = new MemoryStream(Encoding.UTF8.GetBytes(euroText));
                var sheet = CsvImporter.ImportFromStream(ms, "EuroSheet");

                Assert.Equal(2, sheet.ColumnCount);
                Assert.Equal(3, sheet.RowCount);
                Assert.Equal("Zeit", sheet.Columns[0].Name);
                Assert.Equal("s", sheet.Columns[0].Units);
                Assert.Equal("Spannung", sheet.Columns[1].Name);
                Assert.Equal("V", sheet.Columns[1].Units);

                Assert.Equal(0.1, ((NativeColumn<double>)sheet.Columns[0])[0]);
                Assert.Equal(1.55, ((NativeColumn<double>)sheet.Columns[1])[0]);
                Assert.Equal(2.75, ((NativeColumn<double>)sheet.Columns[1])[1]);

                string hash = StateHasher.ComputeWorksheetHash(sheet);
                if (baselineHash == null)
                {
                    baselineHash = hash;
                }
                else
                {
                    Assert.Equal(baselineHash, hash);
                }
            }
        }
    }

    [Fact]
    public void StandardScientificCsv_ImportsIdenticallyAcrossAllLocales()
    {
        string text = "Wavelength (nm),Intensity (a.u.)\n5.00E+02,1.25E-03\n6.00E+02,2.50E-03";

        string? baselineHash = null;

        foreach (var loc in TestLocales)
        {
            using (new CultureScope(loc))
            {
                using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
                var sheet = CsvImporter.ImportFromStream(ms, "SciSheet");

                Assert.Equal(2, sheet.ColumnCount);
                Assert.Equal(2, sheet.RowCount);
                Assert.Equal(500.0, ((NativeColumn<double>)sheet.Columns[0])[0]);
                Assert.Equal(0.00125, ((NativeColumn<double>)sheet.Columns[1])[0]);

                string hash = StateHasher.ComputeWorksheetHash(sheet);
                if (baselineHash == null)
                {
                    baselineHash = hash;
                }
                else
                {
                    Assert.Equal(baselineHash, hash);
                }
            }
        }
    }
}
