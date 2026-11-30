# Dense text rendering

GroupNode batches groups of at least 128 compatible TextNode labels into one positioned vector glyph blob. Eligible labels have a single normal text run, the same font family, size and opaque color, and default node-level transform, clip, rotation and opacity. Complex groups use individual node rendering.

The batch uses the same immutable text and baseline offsets as RichTextLayout. Public layout metadata does not change an already-built label's glyph snapshot. The existing paint is reused during rendering.

A weak-key cache associates native blobs with their scene groups. MarkDirty disposes a cached blob immediately, and child edits, collection changes and outline-mode changes invalidate the parent. Text disposal also invalidates its group. Weak keys permit collection when the scene group becomes unreachable, with native wrapper finalization releasing remaining native resources.

Pixel comparisons exercise repeated renders, text/property edits, parent transforms, clipping, opacity, different viewport sizes and removed children. A warmed SVG export test checks vector content. Custom TextNode subclasses retain isolated rendering.

The Release performance gate draws 10,000 labels on a 1000 by 1000 bitmap after warm-up. Every one of five measured frames must fit the 15 ms budget and allocate fewer than 256 managed bytes. Timing and allocation figures are written into the test report. These budgets cover warmed rendering on the executing machine.
