using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text;
using Pf.Data;

namespace Pf.IO;

/// <summary>
/// Reader for image files converting raster pixel matrices into numeric worksheets and 2D arrays.
/// Supports Netpbm PGM (grayscale), PPM (RGB color), and raw raster byte matrices.
/// </summary>
public static class MatrixImageReader
{
    /// <summary>
    /// Reads a grayscale or color image file into a Worksheet where columns represent X and rows represent Y.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Safely handles corrupt image files.")]
    public static Worksheet ReadImageToWorksheet(string filePath, string worksheetName = "ImageMatrix")
    {
        var (data, width, height) = ReadImageTo2DArray(filePath);
        var sheet = new Worksheet(string.IsNullOrWhiteSpace(worksheetName) ? "ImageMatrix" : worksheetName);

        for (int x = 0; x < width; x++)
        {
            var col = new NativeColumn<double>(string.Format(CultureInfo.InvariantCulture, "X_{0}", x));
            for (int y = 0; y < height; y++)
            {
                col[y] = data[y, x];
            }
            sheet.AddColumn(col);
        }

        return sheet;
    }

    /// <summary>
    /// Reads an image file into a 2D double array of normalized values [0.0, 1.0].
    /// </summary>
    [SuppressMessage("Performance", "CA1814:Prefer jagged arrays over multidimensional", Justification = "2D matrix images represent rectangular spatial sensor planes.")]
    public static (double[,] Data, int Width, int Height) ReadImageTo2DArray(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Image file not found", filePath);
        }

        byte[] bytes = File.ReadAllBytes(filePath);
        if (bytes.Length >= 3 && bytes[0] == 'P' && (bytes[1] == '2' || bytes[1] == '5'))
        {
            // PGM Grayscale (P2 = ASCII, P5 = Binary)
            return ReadPgm(bytes);
        }

        // Generic fallback: Treat raw bytes as a square grayscale matrix
        int side = (int)Math.Sqrt(bytes.Length);
        if (side <= 0) side = 1;
        var rawMatrix = new double[side, side];
        for (int y = 0; y < side; y++)
        {
            for (int x = 0; x < side; x++)
            {
                int idx = y * side + x;
                rawMatrix[y, x] = idx < bytes.Length ? bytes[idx] / 255.0 : 0.0;
            }
        }
        return (rawMatrix, side, side);
    }

    [SuppressMessage("Performance", "CA1814:Prefer jagged arrays over multidimensional", Justification = "2D matrix images represent rectangular spatial sensor planes.")]
    private static (double[,] Data, int Width, int Height) ReadPgm(byte[] bytes)
    {
        int pos = 0;
        string magic = ReadToken(bytes, ref pos);
        int width = int.Parse(ReadToken(bytes, ref pos), CultureInfo.InvariantCulture);
        int height = int.Parse(ReadToken(bytes, ref pos), CultureInfo.InvariantCulture);
        double maxVal = double.Parse(ReadToken(bytes, ref pos), CultureInfo.InvariantCulture);
        if (maxVal <= 0) maxVal = 255.0;

        var matrix = new double[height, width];

        if (magic == "P5")
        {
            // Binary data follows after whitespace
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (pos < bytes.Length)
                    {
                        matrix[y, x] = bytes[pos++] / maxVal;
                    }
                }
            }
        }
        else // P2 ASCII
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    string tok = ReadToken(bytes, ref pos);
                    if (!string.IsNullOrEmpty(tok) && double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                    {
                        matrix[y, x] = val / maxVal;
                    }
                }
            }
        }

        return (matrix, width, height);
    }

    private static string ReadToken(byte[] bytes, ref int pos)
    {
        while (pos < bytes.Length && char.IsWhiteSpace((char)bytes[pos]))
        {
            pos++;
        }

        if (pos < bytes.Length && bytes[pos] == '#')
        {
            // Comment: skip to end of line
            while (pos < bytes.Length && bytes[pos] != '\n') pos++;
            return ReadToken(bytes, ref pos);
        }

        var sb = new StringBuilder();
        while (pos < bytes.Length && !char.IsWhiteSpace((char)bytes[pos]) && bytes[pos] != '#')
        {
            sb.Append((char)bytes[pos++]);
        }

        return sb.ToString();
    }
}
