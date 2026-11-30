# Console command API

## Status

Accepted.

## Decision

Implement desktop console expressions and cell edits through PlotforgeSession.ExecuteConsoleCommand. Reuse the existing worksheet expression evaluator, SetCellValue, Undo and Redo operations. Accept one expression or command per submission and validate inputs before changing state.

The console resolves its session and worksheet at execution time so project switches cannot retain stale data references. Return explicit success, output and history-change status to the view model. Refresh existing workspace views after a history change. Keep output clearing local to the console view.

## Validation

Eleven acceptance tests failed against the original console before implementation. Tests cover actual evaluation, failed input without mutation, quoted columns, invariant numbers, shared history, audit, project switching and output clearing. Additional API tests exercise row-dependent formulas, foreign/read-only columns and preserved history after rejected operations.
