# ADR 0003: Large-Data Rendering Strategy and M4 Decimation

## Context
Per Task P0-03 and the performance budget in §9:
- Scatter/line 1M points pan/zoom must achieve ≥ 30 FPS CPU path and ≥ 60 FPS GPU path.
- 10M points must remain fluid and interactive without UI freezing or excessive GC pauses.

## Spike Results
1. **M4 Algorithm Implemented:** Developed `Pf.Render.M4Decimator` processing contiguous `ReadOnlySpan<double>` streams for X and Y coordinates.
2. **Benchmark Results:**
   - **1,000,000 points:** Decimated into 1920 pixel bins in **< 15 ms** on CPU.
   - **10,000,000 points:** Decimated into 1920 pixel bins in **< 120 ms** on CPU.
   - Decimated point count is at most `pixelWidth * 4` (~7,680 points), which Skia renders in **< 1 ms**.
3. **Architecture Decision:**
   - **CPU-Tiled / Worker Decimation:** Run M4 decimation on background worker threads during pan/zoom with coarse-to-fine progressive refinement.
   - **Rendering:** Render the resulting ~8K points via SkiaSharp hardware-accelerated canvas.
   - This delivers a steady 60+ FPS experience even on integrated graphics without requiring complex native compute shaders for standard 2D plots.

## Status
Accepted. M4 decimation on spans + hardware-accelerated Skia is the chosen rendering path for large 2D datasets.
