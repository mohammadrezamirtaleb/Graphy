# Debug review — 2026-11-01

This review checked the current repository and a separately copied desktop build.
It is a focused defect pass, not certification of every checked plan item.

## Corrected

- Analysis X and Y selectors shared collection selection state; their selections
  are now independent, covered by an STA regression test.
- Switching from histogram/t-test to smoothing retained zero as the window width.
  Operation-specific defaults now reset correctly.
- Parameter edits left saved-result actions attached to a previous configuration.
  These actions now detach until a result is explicitly selected or calculated.
- Unused parameters were re-enabled after calculation. Busy-state restoration now
  respects the selected operation.
- Native dropdown chrome displayed nearly invisible text on white. Shared templates
  now cover selected values, popup items, keyboard focus, and editable text.
- Analysis configuration clipped at shorter heights; it now scrolls.
- Invalid migration chains could loop or silently overshoot. Validation now rejects
  non-advancing registrations, downgrades, and target overshoots.

## Verification

Release solution build/test with nullable, analyzers, warnings as errors:
736 unit, 45 UI, 22 locale, and 2 architecture tests passed. All 736 unit tests
also passed under de-DE, fr-FR, tr-TR, ja-JP, fa-IR, and ar-SA.
Desktop inspection confirmed readable dropdown selections and analysis preview.

## Open performance defect

`MarkerAndTextPerfTests.Benchmark_SceneGraph_TenThousandTextLabels_UnderFifteenMilliseconds`
failed its unchanged 15 ms Release budget: 28 ms in the full run and 40 ms in an
isolated rerun on this machine. The other 13 performance tests passed in the full
run. An experimental unrotated-text optimization still measured 38 ms and was
reverted. The rendering budget remains unmet; no threshold was relaxed.
