using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

// ============================================================================
// P5-04: 3D PLOTS (Surface, Scatter, Trajectory, Bar, Camera, HTML export)
// ============================================================================

/// <summary>
/// 3D Camera with azimuth, elevation, distance, and 3D-to-2D projection.
/// </summary>
public sealed class Camera3D
{
    public float AzimuthDeg { get; set; } = 45f;
    public float ElevationDeg { get; set; } = 30f;
    public float Distance { get; set; } = 3.0f;
    public bool IsPerspective { get; set; } = true;

    public (float ScreenX, float ScreenY, float Depth) Project(
        double x, double y, double z,
        (double MinX, double MaxX, double MinY, double MaxY, double MinZ, double MaxZ) bounds,
        SKRect viewport)
    {
        // Normalize coordinates to [-1, 1] cube
        float nx = (float)((x - bounds.MinX) / Math.Max(1e-9, bounds.MaxX - bounds.MinX) * 2.0 - 1.0);
        float ny = (float)((y - bounds.MinY) / Math.Max(1e-9, bounds.MaxY - bounds.MinY) * 2.0 - 1.0);
        float nz = (float)((z - bounds.MinZ) / Math.Max(1e-9, bounds.MaxZ - bounds.MinZ) * 2.0 - 1.0);

        // Convert angles to radians
        float az = AzimuthDeg * MathF.PI / 180f;
        float el = ElevationDeg * MathF.PI / 180f;

        // Rotation around Z (azimuth)
        float cosAz = MathF.Cos(az);
        float sinAz = MathF.Sin(az);
        float x1 = nx * cosAz - ny * sinAz;
        float y1 = nx * sinAz + ny * cosAz;
        float z1 = nz;

        // Rotation around X (elevation)
        float cosEl = MathF.Cos(el);
        float sinEl = MathF.Sin(el);
        float x2 = x1;
        float y2 = y1 * cosEl - z1 * sinEl;
        float z2 = y1 * sinEl + z1 * cosEl;

        float depth = z2 + Distance;
        if (depth < 0.1f) depth = 0.1f;

        float projScale = IsPerspective ? (Distance / depth) : 1.0f;
        float scale = Math.Min(viewport.Width, viewport.Height) * 0.38f * projScale;

        float screenX = viewport.MidX + x2 * scale;
        float screenY = viewport.MidY - y2 * scale; // Invert Y for screen coordinates

        return (screenX, screenY, depth);
    }
}

/// <summary>
/// 3D Scatter series with depth-sorted marker projection.
/// </summary>
public class Scatter3DSeries : PlotSeriesBase
{
    public IColumn? ZColumn { get; set; }
    public Camera3D Camera { get; } = new();
    public SKColor FillColor { get; set; } = SKColors.SteelBlue;
    public float PointSize { get; set; } = 6f;
    public MarkerShape Shape { get; set; } = MarkerShape.Circle;

    public (double MinX, double MaxX, double MinY, double MaxY, double MinZ, double MaxZ) Get3DBounds()
    {
        if (XColumn is not NativeColumn<double> xCol ||
            YColumn is not NativeColumn<double> yCol ||
            ZColumn is not NativeColumn<double> zCol)
        {
            return (0, 1, 0, 1, 0, 1);
        }

        var xs = xCol.AsReadOnlySpan();
        var ys = yCol.AsReadOnlySpan();
        var zs = zCol.AsReadOnlySpan();
        int n = Math.Min(Math.Min(xs.Length, ys.Length), zs.Length);

        double minX = double.MaxValue, maxX = double.MinValue;
        double minY = double.MaxValue, maxY = double.MinValue;
        double minZ = double.MaxValue, maxZ = double.MinValue;

        for (int i = 0; i < n; i++)
        {
            if (xCol.Mask.IsMasked(i) || yCol.Mask.IsMasked(i) || zCol.Mask.IsMasked(i)) continue;
            double x = xs[i], y = ys[i], z = zs[i];
            if (double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(z))
            {
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
            }
        }

        if (minX >= maxX) { minX -= 1; maxX += 1; }
        if (minY >= maxY) { minY -= 1; maxY += 1; }
        if (minZ >= maxZ) { minZ -= 1; maxZ += 1; }

        return (minX, maxX, minY, maxY, minZ, maxZ);
    }

    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || XColumn is not NativeColumn<double> xCol ||
            YColumn is not NativeColumn<double> yCol ||
            ZColumn is not NativeColumn<double> zCol)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var bounds = Get3DBounds();
        var xs = xCol.AsReadOnlySpan();
        var ys = yCol.AsReadOnlySpan();
        var zs = zCol.AsReadOnlySpan();
        int n = Math.Min(Math.Min(xs.Length, ys.Length), zs.Length);

        var projected = new List<(SKPoint Pt, float Depth)>(n);
        for (int i = 0; i < n; i++)
        {
            if (xCol.Mask.IsMasked(i) || yCol.Mask.IsMasked(i) || zCol.Mask.IsMasked(i)) continue;
            double x = xs[i], y = ys[i], z = zs[i];
            if (double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(z))
            {
                var (sx, sy, depth) = Camera.Project(x, y, z, bounds, transform.DataArea);
                projected.Add((new SKPoint(sx, sy), depth));
            }
        }

        // Painter's algorithm: sort by depth descending
        projected.Sort((a, b) => b.Depth.CompareTo(a.Depth));

        var pts = projected.Select(p => p.Pt).ToArray();
        group.AddChild(new MarkerNode
        {
            Points = pts,
            Shape = Shape,
            Size = PointSize,
            FillColor = FillColor,
            StrokeColor = SKColors.Black,
            StrokeWidth = 1f
        });

        return group;
    }
}

/// <summary>
/// 3D Line and trajectory series.
/// </summary>
public class Trajectory3DSeries : PlotSeriesBase
{
    public IColumn? ZColumn { get; set; }
    public Camera3D Camera { get; } = new();
    public SKColor LineColor { get; set; } = SKColors.Navy;
    public float LineWidth { get; set; } = 2.0f;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || XColumn is not NativeColumn<double> xCol ||
            YColumn is not NativeColumn<double> yCol ||
            ZColumn is not NativeColumn<double> zCol)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var xs = xCol.AsReadOnlySpan();
        var ys = yCol.AsReadOnlySpan();
        var zs = zCol.AsReadOnlySpan();
        int n = Math.Min(Math.Min(xs.Length, ys.Length), zs.Length);
        if (n < 2) return group;

        var scatterHelper = new Scatter3DSeries { XColumn = XColumn, YColumn = YColumn, ZColumn = ZColumn };
        var bounds = scatterHelper.Get3DBounds();

        var path = new SKPath();
        bool first = true;

        for (int i = 0; i < n; i++)
        {
            if (xCol.Mask.IsMasked(i) || yCol.Mask.IsMasked(i) || zCol.Mask.IsMasked(i)) { first = true; continue; }
            double x = xs[i], y = ys[i], z = zs[i];
            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z)) { first = true; continue; }

            var (sx, sy, _) = Camera.Project(x, y, z, bounds, transform.DataArea);
            if (first) { path.MoveTo(sx, sy); first = false; }
            else { path.LineTo(sx, sy); }
        }

        group.AddChild(new PathNode
        {
            Path = path,
            StrokeColor = LineColor,
            StrokeWidth = LineWidth,
            IsAntialias = true
        });

        return group;
    }
}

/// <summary>
/// 3D Surface and Wireframe series over 2D matrix grids with painter's depth sorting and colormapping.
/// </summary>
public class Surface3DSeries : PlotSeriesBase
{
    public MatrixData? Matrix { get; set; }
    public Camera3D Camera { get; } = new();
    public Colormap Colormap { get; set; } = Colormap.Viridis;
    public bool ShowWireframe { get; set; } = true;
    public SKColor WireframeColor { get; set; } = new SKColor(0, 0, 0, 70);
    public float WireframeWidth { get; set; } = 1.0f;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || Matrix == null || Matrix.RowCount < 2 || Matrix.ColumnCount < 2)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var (minZ, maxZ) = Matrix.GetZRange();
        if (minZ >= maxZ) { minZ -= 0.5; maxZ += 0.5; }

        var bounds = (Matrix.XMin, Matrix.XMax, Matrix.YMin, Matrix.YMax, minZ, maxZ);

        int rows = Matrix.RowCount;
        int cols = Matrix.ColumnCount;

        // Quad faces with depth sorting
        var quads = new List<(SKPoint P0, SKPoint P1, SKPoint P2, SKPoint P3, float Depth, SKColor Color)>((rows - 1) * (cols - 1));

        for (int r = 0; r < rows - 1; r++)
        {
            for (int c = 0; c < cols - 1; c++)
            {
                double x0 = Matrix.GetX(c), x1 = Matrix.GetX(c + 1);
                double y0 = Matrix.GetY(r), y1 = Matrix.GetY(r + 1);

                double z00 = Matrix[r, c];
                double z10 = Matrix[r, c + 1];
                double z11 = Matrix[r + 1, c + 1];
                double z01 = Matrix[r + 1, c];

                var p0 = Camera.Project(x0, y0, z00, bounds, transform.DataArea);
                var p1 = Camera.Project(x1, y0, z10, bounds, transform.DataArea);
                var p2 = Camera.Project(x1, y1, z11, bounds, transform.DataArea);
                var p3 = Camera.Project(x0, y1, z01, bounds, transform.DataArea);

                float avgDepth = (p0.Depth + p1.Depth + p2.Depth + p3.Depth) / 4f;
                double avgZ = (z00 + z10 + z11 + z01) / 4.0;
                SKColor quadColor = Colormap.Map(avgZ, minZ, maxZ);

                quads.Add((
                    new SKPoint(p0.ScreenX, p0.ScreenY),
                    new SKPoint(p1.ScreenX, p1.ScreenY),
                    new SKPoint(p2.ScreenX, p2.ScreenY),
                    new SKPoint(p3.ScreenX, p3.ScreenY),
                    avgDepth,
                    quadColor
                ));
            }
        }

        // Painter's algorithm: sort from back to front
        quads.Sort((a, b) => b.Depth.CompareTo(a.Depth));

        foreach (var quad in quads)
        {
            var quadPath = new SKPath();
            quadPath.MoveTo(quad.P0);
            quadPath.LineTo(quad.P1);
            quadPath.LineTo(quad.P2);
            quadPath.LineTo(quad.P3);
            quadPath.Close();

            group.AddChild(new PathNode
            {
                Path = quadPath,
                FillColor = quad.Color,
                StrokeColor = ShowWireframe ? WireframeColor : quad.Color,
                StrokeWidth = ShowWireframe ? WireframeWidth : 0.5f,
                IsAntialias = true
            });
        }

        return group;
    }
}

/// <summary>
/// Exporter for generating standalone interactive 3D HTML visualizations with mouse orbit/drag.
/// </summary>
public static class Html3DExporter
{
    public static string ExportToHtml(MatrixData matrix, string title = "3D Surface")
    {
        ArgumentNullException.ThrowIfNull(matrix);

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head>");
        sb.AppendLine("  <meta charset=\"utf-8\" />");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  <title>{0}</title>", title));
        sb.AppendLine("  <style>");
        sb.AppendLine("    body { margin: 0; background: #0f172a; color: #f8fafc; font-family: sans-serif; display: flex; flex-direction: column; align-items: center; justify-content: center; height: 100vh; overflow: hidden; }");
        sb.AppendLine("    canvas { background: #1e293b; border-radius: 8px; box-shadow: 0 10px 25px rgba(0,0,0,0.5); cursor: grab; }");
        sb.AppendLine("    .controls { margin-top: 10px; font-size: 13px; color: #94a3b8; }");
        sb.AppendLine("  </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  <h2>{0}</h2>", title));
        sb.AppendLine("  <canvas id=\"cv\" width=\"750\" height=\"550\"></canvas>");
        sb.AppendLine("  <div class=\"controls\">Click &amp; Drag to rotate 3D view | Scroll to zoom</div>");
        sb.AppendLine("  <script>");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "    const rows = {0};", matrix.RowCount));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "    const cols = {0};", matrix.ColumnCount));

        // Embed matrix Z data as JSON array
        sb.Append("    const data = [");
        for (int r = 0; r < matrix.RowCount; r++)
        {
            sb.Append('[');
            for (int c = 0; c < matrix.ColumnCount; c++)
            {
                sb.Append(matrix[r, c].ToString("G6", CultureInfo.InvariantCulture));
                if (c < matrix.ColumnCount - 1) sb.Append(',');
            }
            sb.Append(']');
            if (r < matrix.RowCount - 1) sb.Append(',');
        }
        sb.AppendLine("];");

        sb.AppendLine(@"
    const cv = document.getElementById('cv');
    const ctx = cv.getContext('2d');
    let az = 45, el = 30, dist = 3.0;
    let dragging = false, lastX = 0, lastY = 0;

    cv.addEventListener('mousedown', e => { dragging = true; lastX = e.clientX; lastY = e.clientY; cv.style.cursor = 'grabbing'; });
    window.addEventListener('mouseup', () => { dragging = false; cv.style.cursor = 'grab'; });
    window.addEventListener('mousemove', e => {
      if (!dragging) return;
      az += (e.clientX - lastX) * 0.5;
      el = Math.max(-85, Math.min(85, el - (e.clientY - lastY) * 0.5));
      lastX = e.clientX; lastY = e.clientY;
      render();
    });
    cv.addEventListener('wheel', e => { dist = Math.max(1.5, Math.min(8.0, dist + e.deltaY * 0.002)); render(); e.preventDefault(); });

    function project(x, y, z) {
      const radAz = az * Math.PI / 180, radEl = el * Math.PI / 180;
      const x1 = x * Math.cos(radAz) - y * Math.sin(radAz);
      const y1 = x * Math.sin(radAz) + y * Math.cos(radAz);
      const x2 = x1;
      const y2 = y1 * Math.cos(radEl) - z * Math.sin(radEl);
      const z2 = y1 * Math.sin(radEl) + z * Math.cos(radEl);
      const d = z2 + dist;
      const scale = 250 * (dist / Math.max(0.1, d));
      return { sx: cv.width/2 + x2 * scale, sy: cv.height/2 - y2 * scale, depth: d };
    }

    function render() {
      ctx.clearRect(0, 0, cv.width, cv.height);
      const quads = [];
      let minZ = Infinity, maxZ = -Infinity;
      for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
        minZ = Math.min(minZ, data[r][c]); maxZ = Math.max(maxZ, data[r][c]);
      }
      for (let r = 0; r < rows - 1; r++) {
        for (let c = 0; c < cols - 1; c++) {
          const x0 = (c / (cols - 1)) * 2 - 1, x1 = ((c + 1) / (cols - 1)) * 2 - 1;
          const y0 = (r / (rows - 1)) * 2 - 1, y1 = ((r + 1) / (rows - 1)) * 2 - 1;
          const z00 = (data[r][c] - minZ)/(maxZ - minZ)*2 - 1;
          const z10 = (data[r][c+1] - minZ)/(maxZ - minZ)*2 - 1;
          const z11 = (data[r+1][c+1] - minZ)/(maxZ - minZ)*2 - 1;
          const z01 = (data[r+1][c] - minZ)/(maxZ - minZ)*2 - 1;
          const p0 = project(x0, y0, z00), p1 = project(x1, y0, z10);
          const p2 = project(x1, y1, z11), p3 = project(x0, y1, z01);
          const avgZ = (data[r][c] + data[r][c+1] + data[r+1][c+1] + data[r+1][c])/4;
          const normZ = (avgZ - minZ) / (maxZ - minZ);
          quads.push({ p0, p1, p2, p3, depth: (p0.depth+p1.depth+p2.depth+p3.depth)/4, normZ });
        }
      }
      quads.sort((a, b) => b.depth - a.depth);
      for (const q of quads) {
        ctx.beginPath();
        ctx.moveTo(q.p0.sx, q.p0.sy); ctx.lineTo(q.p1.sx, q.p1.sy);
        ctx.lineTo(q.p2.sx, q.p2.sy); ctx.lineTo(q.p3.sx, q.p3.sy); ctx.closePath();
        const hue = Math.floor((1 - q.normZ) * 240);
        ctx.fillStyle = `hsl(${hue}, 80%, 55%)`;
        ctx.fill();
        ctx.strokeStyle = 'rgba(0,0,0,0.15)'; ctx.stroke();
      }
    }
    render();
  </script>
</body>
</html>");

        return sb.ToString();
    }
}
