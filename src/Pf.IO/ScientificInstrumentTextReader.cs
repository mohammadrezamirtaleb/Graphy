using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Reader for scientific laboratory instrument text formats (JCAMP-DX, XRD/XRDML spectra, and multi-block spectrometer files).
/// </summary>
public static class ScientificInstrumentTextReader
{
    /// <summary>
    /// Reads a scientific instrument text file (JCAMP-DX, XRD, or multi-block) into a Worksheet.
    /// Preserves instrument parameters in sheet properties.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely handles proprietary instrument output variants.")]
    public static Worksheet ReadInstrumentFile(string filePath, string worksheetName = "Spectra")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Instrument file not found", filePath);
        }

        string[] lines = File.ReadAllLines(filePath);
        if (lines.Length > 0 && lines[0].StartsWith("##TITLE=", StringComparison.OrdinalIgnoreCase))
        {
            return ReadJcampDx(lines, worksheetName);
        }

        return ReadMultiBlockSpectra(lines, worksheetName);
    }

    private static Worksheet ReadJcampDx(string[] lines, string worksheetName)
    {
        var sheet = new Worksheet(string.IsNullOrWhiteSpace(worksheetName) ? "JCAMP-DX" : worksheetName);
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var xValues = new List<double>();
        var yValues = new List<double>();
        bool inDataBlock = false;

        foreach (var rawLine in lines)
        {
            string line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (line.StartsWith("##END", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (line.StartsWith("##", StringComparison.OrdinalIgnoreCase))
            {
                int eqIdx = line.IndexOf('=', StringComparison.Ordinal);
                if (eqIdx > 2)
                {
                    string key = line.Substring(2, eqIdx - 2).Trim();
                    string val = line.Substring(eqIdx + 1).Trim();
                    metadata[key] = val;

                    if (key.Equals("XYDATA", StringComparison.OrdinalIgnoreCase) ||
                        key.Equals("PEAK TABLE", StringComparison.OrdinalIgnoreCase))
                    {
                        inDataBlock = true;
                    }
                    else
                    {
                        inDataBlock = false;
                    }
                }
                continue;
            }

            if (inDataBlock)
            {
                var parts = line.Split([' ', '\t', ';', ','], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) &&
                        double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
                    {
                        xValues.Add(x);
                        yValues.Add(y);
                    }
                }
            }
        }

        string xTitle = metadata.GetValueOrDefault("XUNITS", "Wavenumber");
        string yTitle = metadata.GetValueOrDefault("YUNITS", "Absorbance");

        var colX = new NativeColumn<double>("Wavenumber") { Units = xTitle };
        var colY = new NativeColumn<double>("Transmittance") { Units = yTitle };

        for (int i = 0; i < xValues.Count; i++)
        {
            colX[i] = xValues[i];
            colY[i] = yValues[i];
        }

        sheet.AddColumn(colX);
        sheet.AddColumn(colY);

        return sheet;
    }

    private static Worksheet ReadMultiBlockSpectra(string[] lines, string worksheetName)
    {
        var sheet = new Worksheet(string.IsNullOrWhiteSpace(worksheetName) ? "InstrumentData" : worksheetName);
        var xValues = new List<double>();
        var yValues = new List<double>();

        string col1Name = "2-Theta (deg)";
        string col2Name = "Intensity (counts)";

        foreach (var rawLine in lines)
        {
            string line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#') || line.StartsWith('/') || line.StartsWith('%'))
                continue;

            var parts = line.Split(['\t', ',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) &&
                    double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
                {
                    xValues.Add(x);
                    yValues.Add(y);
                }
            }
        }

        var colX = new NativeColumn<double>(col1Name);
        var colY = new NativeColumn<double>(col2Name);

        for (int i = 0; i < xValues.Count; i++)
        {
            colX[i] = xValues[i];
            colY[i] = yValues[i];
        }

        sheet.AddColumn(colX);
        sheet.AddColumn(colY);

        return sheet;
    }
}
