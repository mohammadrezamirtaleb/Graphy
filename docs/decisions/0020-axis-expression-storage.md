# 0020 Persist axis mappings as scalar expressions

## Decision

Represent reproducible formula links with a sealed `ExpressionAxisLinkage`, retaining immutable forward and optional inverse text and the compiled delegates. Use the existing Pf.Expr parser and compile a restricted arithmetic AST to a scalar expression delegate once. Add the internal Pf.Plot to Pf.Expr reference and update the architectural dependency allowlist. Pf.Expr does not reference Pf.Plot, so no cycle is introduced. No external dependency or license is added.

Support x, arithmetic, powers and a small scalar function whitelist. Reject columns, aggregates and arbitrary code. Enforce existing parser limits and finite results. Existing delegate links remain supported in memory and explicitly rejected by project saving.

Advance the project schema to 6 and store optional expression strings alongside axis link indices. Schema 5 needs an identity migration because existing links have no expression metadata. Restore compiled expressions and the actual master axis reference on load.

## Consequences

The API constructs and validates the mapping before executing the shared link command. Command scripts retain quoted expressions. Undo restores the previous bounds, including formerly independent axes. Compiled delegate identity is checked before saving so external delegate edits cannot silently serialize stale expression text.

This continues the existing endpoint-to-range axis linking semantics. Nonmonotonic coordinate transforms, automatic inverse derivation and a desktop expression editor remain separate work.
