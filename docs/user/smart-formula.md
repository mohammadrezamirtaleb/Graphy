# Smart Formula from examples

Open **Analysis → Smart Formula from Examples**. Select distinct source and
destination text columns. Enter the desired output for the first two source rows,
then infer a rule. Inspect the preview and edit the expression before applying.
Applying replaces destination values in one undoable command.

Supported rules are `trim()`, `upper()`, `lower()`, `before("-")`, `after("-")`,
`token("-", 0)`, and `slice(0, 3)`. Offsets are zero-based. Before uses the first
delimiter; after uses the last. Missing delimiters and out-of-range tokens produce
empty strings. Inference favors delimiter-based extraction over fixed offsets and
rejects examples unsupported by the rule set. Case conversion is invariant.

The generated rule remains linked to its source and updates after edits. Undo
detaches it and restores previous values/rules; redo reconnects it. Cycles are
rejected. Save the project to preserve the rule and its stable source-column ID;
the analysis API restores links on reopening. This is deterministic inference,
not an arbitrary-code or machine-learning execution surface.
