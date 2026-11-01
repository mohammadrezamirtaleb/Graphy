using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Reader for MATLAB MAT-files (Level 4 binary and delimited matrix representations).
/// </summary>
public static class MatlabFileReader
{
    /// <summary>
    /// Reads a MAT file into a Worksheet with double-precision numeric columns.
    /// Supports MAT Level 4 binary format and ASCII matrix formats.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely handles corrupt or unrecognized MAT files.")]
    public static Worksheet ReadMatFile(string filePath, string worksheetName = "MatlabData")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("MAT file not found", filePath);
        }

        byte[] bytes = File.ReadAllBytes(filePath);
        if (bytes.Length >= 20 && IsMatLevel4(bytes))
        {
            return ReadMatLevel4(bytes, worksheetName);
        }

        // Fallback: ASCII text matrix
        return ReadAsciiMatrix(filePath, worksheetName);
    }

    private static bool IsMatLevel4(byte[] bytes)
    {
        // Level 4 MAT file header is 5 32-bit integers:
        // type (MOPT), mrows, ncols, imagf, namlen
        if (bytes.Length < 20) return false;
        int mopt = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0, 4));
        int mrows = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4, 4));
        int ncols = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8, 4));
        int imagf = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12, 4));
        int namlen = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(16, 4));

        return mrows >= 0 && mrows <= 10_000_000 &&
               ncols > 0 && ncols <= 10_000 &&
               (imagf == 0 || imagf == 1) &&
               namlen > 0 && namlen <= 256 &&
               20 + namlen + (mrows * ncols * 8) <= bytes.Length + 64; // tolerance
    }

    private static Worksheet ReadMatLevel4(byte[] bytes, string worksheetName)
    {
        int offset = 0;
        int mopt = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4)); offset += 4;
        int mrows = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4)); offset += 4;
        int ncols = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4)); offset += 4;
        int imagf = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4)); offset += 4;
        int namlen = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4)); offset += 4;

        string varName = "Matrix";
        if (namlen > 0 && offset + namlen <= bytes.Length)
        {
            varName = Encoding.ASCII.GetString(bytes, offset, namlen).TrimEnd('\0');
            offset += namlen;
        }

        var sheet = new Worksheet(string.IsNullOrWhiteSpace(worksheetName) ? varName : worksheetName);
        var cols = new List<NativeColumn<double>>(ncols);

        for (int c = 0; c < ncols; c++)
        {
            var col = new NativeColumn<double>(string.Format(CultureInfo.InvariantCulture, "{0}_Col{1}", varName, c + 1));
            cols.Add(col);
            sheet.AddColumn(col);
        }

        // MATLAB Level 4 stores matrices in column-major order
        for (int c = 0; c < ncols; c++)
        {
            for (int r = 0; r < mrows; r++)
            {
                if (offset + 8 <= bytes.Length)
                {
                    double val = BinaryPrimitives.ReadDoubleLittleEndian(bytes.AsSpan(offset, 8));
                    cols[c][r] = val;
                    offset += 8;
                }
                else
                {
                    cols[c][r] = 0.0;
                }
            }
        }

        return sheet;
    }

    private static Worksheet ReadAsciiMatrix(string filePath, string worksheetName)
    {
        var sheet = new Worksheet(worksheetName);
        var lines = File.ReadAllLines(filePath);
        var rowData = new List<double[]>();

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('%') || line.StartsWith('#'))
                continue;

            var parts = line.Split([' ', '\t', ','], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;

            var row = new double[parts.Length];
            bool valid = true;
            for (int i = 0; i < parts.Length; i++)
            {
                if (!double.TryParse(parts[i], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out row[i]))
                {
                    valid = false;
                    break;
                }
            }
            if (valid)
            {
                rowData.Add(row);
            }
        }

        if (rowData.Count == 0) return sheet;

        int numCols = rowData[0].Length;
        for (int c = 0; c < numCols; c++)
        {
            var col = new NativeColumn<double>(string.Format(CultureInfo.InvariantCulture, "Col{0}", c + 1));
            for (int r = 0; r < rowData.Count; r++)
            {
                if (c < rowData[r].Length)
                {
                    col[r] = rowData[r][c];
                }
            }
            sheet.AddColumn(col);
        }

        return sheet;
    }
}
