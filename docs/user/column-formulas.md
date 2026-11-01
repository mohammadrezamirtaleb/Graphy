# Set column values

Open a worksheet, select the destination numeric column, and enter a formula in
the formula bar. With no selection the last existing column is used. **Apply**
records one undoable operation through `PlotforgeSession.SetColumnFormula`.
Native columns receive a calculated snapshot; this does not install a live numeric
dependency. Mirrors and nonnumeric targets are rejected. Source masks are unchanged.

References include `A`, `col("Voltage")`, `OtherSheet!A`, one-based row `i`, and
full-sheet row count `n`. Arithmetic, comparisons, ternary expressions, and math
functions are sandboxed. Use `sum(range(A, 2, 5))` for inclusive one-based ranges,
`lookup(A, B, C)` for an exact first-match lookup, and `lag`, `lead`, `cumsum`,
`movavg` for vector operations. Missing lookup matches return NaN.

Preview shows a small subset without changing data. Formula syntax uses decimal
points in every Windows locale. Expressions are limited to 512 tokens.
