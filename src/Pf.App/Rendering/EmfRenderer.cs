using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Pf.Render;
using SkiaSharp;

namespace Pf.App.Rendering;

[StructLayout(LayoutKind.Sequential)]
internal struct RECT
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

[SuppressMessage("Interoperability", "CA1401:P/Invokes should not be visible", Justification = "Internal native methods for GDI metafile generation.")]
internal static class NativeGdi
{
    public const int TRANSPARENT = 1;
    public const int NULL_BRUSH = 5;
    public const int NULL_PEN = 8;
    public const int PS_SOLID = 0;
    public const int TA_LEFT = 0;
    public const int TA_CENTER = 6;
    public const int TA_RIGHT = 2;

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern IntPtr CreateEnhMetaFileW(IntPtr hdcRef, string? lpFileName, ref RECT lpRect, string? lpDescription);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern IntPtr CloseEnhMetaFile(IntPtr hdc);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteEnhMetaFile(IntPtr hEmf);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern IntPtr CreatePen(int fnPenStyle, int nWidth, int crColor);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern IntPtr CreateSolidBrush(int crColor);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool MoveToEx(IntPtr hdc, int x, int y, IntPtr lpPoint);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool LineTo(IntPtr hdc, int x, int y);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Rectangle(IntPtr hdc, int nLeftRect, int nTopRect, int nRightRect, int nBottomRect);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern IntPtr CreateFontW(
        int nHeight, int nWidth, int nEscapement, int nOrientation, int fnWeight,
        uint fdwItalic, uint fdwUnderline, uint fdwStrikeOut, uint fdwCharSet,
        uint fdwOutputPrecision, uint fdwClipPrecision, uint fdwQuality,
        uint fdwPitchAndFamily, string lpszFace);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern int SetTextColor(IntPtr hdc, int crColor);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern int SetBkMode(IntPtr hdc, int iBkMode);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern uint SetTextAlign(IntPtr hdc, uint fMode);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool TextOutW(IntPtr hdc, int x, int y, string lpString, int nCount);

    [DllImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern IntPtr GetStockObject(int fnObject);
}

public static class EmfRenderer
{
    private static int ToColorRef(SKColor c) => c.Red | (c.Green << 8) | (c.Blue << 16);

    public static IntPtr RenderToEmfHandle(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        // Convert pixels (96 DPI) to 0.01mm (HIMETRIC) units for the EMF header
        int widthHiMetric = (int)(scene.Width * 2540.0f / 96.0f);
        int heightHiMetric = (int)(scene.Height * 2540.0f / 96.0f);

        var bounds = new RECT
        {
            Left = 0,
            Top = 0,
            Right = widthHiMetric,
            Bottom = heightHiMetric
        };

        IntPtr hdc = NativeGdi.CreateEnhMetaFileW(IntPtr.Zero, null, ref bounds, "Plotforge\0Graph Figure\0");
        if (hdc == IntPtr.Zero) return IntPtr.Zero;

        _ = NativeGdi.SetBkMode(hdc, NativeGdi.TRANSPARENT);

        // Render background if not transparent
        if (scene.BackgroundColor.Alpha > 0)
        {
            int bgCol = ToColorRef(scene.BackgroundColor);
            IntPtr bgBrush = NativeGdi.CreateSolidBrush(bgCol);
            IntPtr nullPen = NativeGdi.GetStockObject(NativeGdi.NULL_PEN);

            IntPtr oldBrush = NativeGdi.SelectObject(hdc, bgBrush);
            IntPtr oldPen = NativeGdi.SelectObject(hdc, nullPen);

            _ = NativeGdi.Rectangle(hdc, 0, 0, (int)scene.Width, (int)scene.Height);

            _ = NativeGdi.SelectObject(hdc, oldBrush);
            _ = NativeGdi.SelectObject(hdc, oldPen);
            _ = NativeGdi.DeleteObject(bgBrush);
        }

        // Render Scene Graph recursively
        RenderNode(hdc, scene.Root);

        IntPtr hEmf = NativeGdi.CloseEnhMetaFile(hdc);
        return hEmf;
    }

    private static void RenderNode(IntPtr hdc, SceneNode node)
    {
        if (!node.IsVisible) return;

        switch (node)
        {
            case LineNode line:
                RenderLine(hdc, line);
                break;
            case RectNode rect:
                RenderRect(hdc, rect);
                break;
            case TextNode text:
                RenderText(hdc, text);
                break;
            case GroupNode group:
                foreach (var child in group.Children)
                {
                    RenderNode(hdc, child);
                }
                break;
        }
    }

    private static void RenderLine(IntPtr hdc, LineNode line)
    {
        int col = ToColorRef(line.Color);
        int width = Math.Max(1, (int)line.StrokeWidth);
        IntPtr pen = NativeGdi.CreatePen(NativeGdi.PS_SOLID, width, col);
        IntPtr oldPen = NativeGdi.SelectObject(hdc, pen);

        _ = NativeGdi.MoveToEx(hdc, (int)line.P1.X, (int)line.P1.Y, IntPtr.Zero);
        _ = NativeGdi.LineTo(hdc, (int)line.P2.X, (int)line.P2.Y);

        _ = NativeGdi.SelectObject(hdc, oldPen);
        _ = NativeGdi.DeleteObject(pen);
    }

    private static void RenderRect(IntPtr hdc, RectNode rect)
    {
        IntPtr brush = rect.FillColor.HasValue
            ? NativeGdi.CreateSolidBrush(ToColorRef(rect.FillColor.Value))
            : NativeGdi.GetStockObject(NativeGdi.NULL_BRUSH);

        IntPtr pen = (rect.StrokeColor.HasValue && rect.StrokeWidth > 0)
            ? NativeGdi.CreatePen(NativeGdi.PS_SOLID, Math.Max(1, (int)rect.StrokeWidth), ToColorRef(rect.StrokeColor.Value))
            : NativeGdi.GetStockObject(NativeGdi.NULL_PEN);

        IntPtr oldBrush = NativeGdi.SelectObject(hdc, brush);
        IntPtr oldPen = NativeGdi.SelectObject(hdc, pen);

        _ = NativeGdi.Rectangle(hdc, (int)rect.Rect.Left, (int)rect.Rect.Top, (int)rect.Rect.Right, (int)rect.Rect.Bottom);

        _ = NativeGdi.SelectObject(hdc, oldBrush);
        _ = NativeGdi.SelectObject(hdc, oldPen);

        if (rect.FillColor.HasValue) _ = NativeGdi.DeleteObject(brush);
        if (rect.StrokeColor.HasValue && rect.StrokeWidth > 0) _ = NativeGdi.DeleteObject(pen);
    }

    private static void RenderText(IntPtr hdc, TextNode text)
    {
        if (string.IsNullOrEmpty(text.Text)) return;

        int fontHeight = -(int)text.TextSize;
        int orientation = (int)(text.RotationDegrees * 10f); // tenths of a degree

        IntPtr font = NativeGdi.CreateFontW(
            fontHeight, 0, orientation, orientation, 400,
            0, 0, 0, 1, 0, 0, 0, 0,
            text.FontFamily ?? "Arial");

        IntPtr oldFont = NativeGdi.SelectObject(hdc, font);
        _ = NativeGdi.SetTextColor(hdc, ToColorRef(text.Color));

        uint align = text.Alignment switch
        {
            SKTextAlign.Center => NativeGdi.TA_CENTER,
            SKTextAlign.Right => NativeGdi.TA_RIGHT,
            _ => NativeGdi.TA_LEFT
        };
        _ = NativeGdi.SetTextAlign(hdc, align);

        _ = NativeGdi.TextOutW(hdc, (int)text.Position.X, (int)text.Position.Y, text.Text, text.Text.Length);

        _ = NativeGdi.SelectObject(hdc, oldFont);
        _ = NativeGdi.DeleteObject(font);
    }
}
