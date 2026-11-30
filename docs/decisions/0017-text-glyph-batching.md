# Dense text glyph batching

## Status

Accepted.

## Decision

Batch large homogeneous groups of plain text into one vector glyph blob using the existing SkiaSharp dependency. Reuse label-layout snapshots and paints, invalidate on scene changes and keep cache keys weak.

Select groups of at least 128 compatible concrete TextNode instances to amortize batch construction. Preserve individual rendering for complex text and custom renderers. Test both paths against byte-identical raster output and verify vector export.

## Validation

Five-frame timing measurements exceeded the existing 15 ms budget before optimization. A failing outline-mode invalidation test exposed an additional dirty-tracking defect. Tests also caught a mismatch between mutable public layout metadata and the actual rendered glyph snapshot during batch development. All fixes retain the existing timing budget, with a stricter warmed allocation check.
