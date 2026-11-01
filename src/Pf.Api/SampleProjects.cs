using System;
using System.Globalization;
using Pf.Core;
using Pf.Data;
using Pf.Plot;

namespace Pf.Api;

public static class SampleProjects
{
    public static Project CreateSpectroscopySample()
    {
        var project = new Project("Spectroscopy_Sample");

        var workbook = new Workbook("UV_Vis_Spectra");
        var sheet = new Worksheet("Spectrum_Data");

        int n = 150;
        var waveCol = new NativeColumn<double>("Wavelength", n)
        {
            LongName = "Wavelength",
            Units = "nm",
            Designation = ColumnDesignation.X
        };

        var absCol = new NativeColumn<double>("Absorbance", n)
        {
            LongName = "Absorbance",
            Units = "a.u.",
            Designation = ColumnDesignation.Y
        };

        // Gaussian peaks at 520 nm and 610 nm
        for (int i = 0; i < n; i++)
        {
            double lambda = 400.0 + (i * 2.0); // 400 nm to 698 nm
            double peak1 = 1.2 * Math.Exp(-Math.Pow((lambda - 520.0) / 25.0, 2));
            double peak2 = 0.75 * Math.Exp(-Math.Pow((lambda - 610.0) / 35.0, 2));
            double baseline = 0.05 + (0.0002 * (lambda - 400.0));
            double noise = 0.008 * Math.Sin(lambda * 1.7);

            waveCol[i] = lambda;
            absCol[i] = Math.Round(peak1 + peak2 + baseline + noise, 4);
        }

        sheet.AddColumn(waveCol);
        sheet.AddColumn(absCol);
        workbook.AddSheet(sheet);
        project.RootFolder.AddItem(workbook);

        var graph = new GraphModel("Absorption Spectrum");
        graph.AddSeries(new LineSeries
        {
            Name = "Absorbance",
            XColumn = waveCol,
            YColumn = absCol,
            Color = new SkiaSharp.SKColor(30, 144, 255), // DodgerBlue
            StrokeWidth = 2.0f
        });
        graph.AutoFitBounds();
        project.RootFolder.AddItem(graph);

        return project;
    }

    public static Project CreateSensorKineticsSample()
    {
        var project = new Project("Sensor_Kinetics_Sample");

        var workbook = new Workbook("Sensors");
        var sheet = new Worksheet("Kinetics_Run1");

        int n = 120;
        var timeCol = new NativeColumn<double>("Time", n)
        {
            LongName = "Elapsed Time",
            Units = "s",
            Designation = ColumnDesignation.X
        };

        var voltCol = new NativeColumn<double>("Voltage", n)
        {
            LongName = "Sensor Voltage",
            Units = "V",
            Designation = ColumnDesignation.Y
        };

        var tempCol = new NativeColumn<double>("Temperature", n)
        {
            LongName = "Ambient Temperature",
            Units = "°C",
            Designation = ColumnDesignation.Y
        };

        for (int i = 0; i < n; i++)
        {
            double t = i * 0.5; // 0 to 59.5 s
            timeCol[i] = t;
            voltCol[i] = Math.Round(5.0 * (1.0 - Math.Exp(-t / 12.0)) + (0.05 * Math.Sin(t * 2.0)), 4);
            tempCol[i] = Math.Round(22.0 + (15.0 * (1.0 - Math.Exp(-t / 25.0))), 2);
        }

        sheet.AddColumn(timeCol);
        sheet.AddColumn(voltCol);
        sheet.AddColumn(tempCol);
        workbook.AddSheet(sheet);
        project.RootFolder.AddItem(workbook);

        var graph = new GraphModel("Sensor Kinetics");
        graph.AddSeries(new LineSeries
        {
            Name = "Voltage (V)",
            XColumn = timeCol,
            YColumn = voltCol,
            Color = new SkiaSharp.SKColor(220, 20, 60), // Crimson
            StrokeWidth = 2.0f
        });
        graph.AutoFitBounds();
        project.RootFolder.AddItem(graph);

        return project;
    }

    public static Project CreateDoseResponseSample()
    {
        var project = new Project("Dose_Response_Sample");

        var workbook = new Workbook("Assay");
        var sheet = new Worksheet("DoseResponse_Run");

        int n = 12;
        var concCol = new NativeColumn<double>("LogConcentration", n)
        {
            LongName = "Log Concentration",
            Units = "log(M)",
            Designation = ColumnDesignation.X
        };

        var respCol = new NativeColumn<double>("Response", n)
        {
            LongName = "Inhibition",
            Units = "%",
            Designation = ColumnDesignation.Y
        };

        // Standard 4PL sigmoidal curve: Bottom = 5%, Top = 98%, LogEC50 = -6.5, Hill = 1.2
        for (int i = 0; i < n; i++)
        {
            double logC = -9.0 + (i * 0.5); // -9.0 to -3.5
            double hill = 1.2;
            double logEC50 = -6.5;
            double resp = 5.0 + ((98.0 - 5.0) / (1.0 + Math.Pow(10.0, (logEC50 - logC) * hill)));
            concCol[i] = logC;
            respCol[i] = Math.Round(resp, 2);
        }

        sheet.AddColumn(concCol);
        sheet.AddColumn(respCol);
        workbook.AddSheet(sheet);
        project.RootFolder.AddItem(workbook);

        var graph = new GraphModel("Dose Response Assay");
        graph.AddSeries(new LineAndSymbolSeries
        {
            Name = "Dose Response",
            XColumn = concCol,
            YColumn = respCol,
            LineColor = new SkiaSharp.SKColor(70, 130, 180), // SteelBlue
            SymbolFillColor = new SkiaSharp.SKColor(70, 130, 180),
            SymbolSize = 8.0f
        });
        graph.AutoFitBounds();
        project.RootFolder.AddItem(graph);

        return project;
    }
}
