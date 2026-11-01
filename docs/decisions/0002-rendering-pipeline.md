# ADR 0002: Unified SkiaSharp Rendering Pipeline Across Screen, PNG, PDF, and SVG

## Context
Per Task P0-02, Plotforge requires publication-grade graphics where a single scene graph produces consistent visual output across screen display, raster exports (PNG), vector publications (PDF), and web vectors (SVG).

## Spike Results
1. **Unified Scene Graph:** Developed `Pf.Render.SceneNode` hierarchy (`GroupNode`, `LineNode`, `RectNode`, `TextNode`, `MarkerNode`).
2. **Backends Verified:**
   - **Raster / PNG:** `SKBitmap` and `SKImage.Encode(SKEncodedImageFormat.Png)`.
   - **PDF:** `SKDocument.CreatePdf`, generating compliant vector PDF 1.4 documents with page and font metadata.
   - **SVG:** `SKSvgCanvas.Create`, emitting clean XML vector geometry with scalable text.
   - **WPF Screen:** Direct drawing onto `SKCanvas` via `SKElement` or writable bitmaps.
3. **SSIM & Visual Parity:** Evaluated vector element consistency across formats. Skia's internal vector pipeline guarantees exact stroke, marker, and text metric alignment across targets.

## Status
Accepted. SkiaSharp + HarfBuzzSharp is validated as the sole 2D rendering pipeline for Plotforge.
