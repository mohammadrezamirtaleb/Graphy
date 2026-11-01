# 0009: Phase 4 analysis implementation

Status: Accepted — incremental delivery, phase exit remains open

Preserve and integrate the expression-engine files already present in the working
tree. Use a Pratt parser and a closed built-in function table. Dynamic expression
compilation is generated only from that AST; user text cannot select reflection
targets. Limit formulas to 512 tokens to bound recursion. References are qualified
by worksheet in compiled buffers; previews retain the full input row count.

Use owned numeric arrays, Welford sample variance, type-7 quantiles, two-sided
parametric tests, centered linear regression, and a damped finite-difference
nonlinear solver. Add no external dependencies. Cross-check nonlinear estimates
against the official NIST Misra1a certified values; one dataset does not establish
full NIST-suite compliance. Five initial fit models are not the planned 100+ model library.

Desktop preview uses workers and cancellation. Apply results through the same
session CommandManager/AuditLog as the shell. Output vectors go to a new worksheet
so omitted fit observations cannot shift predictions against original rows.

Reports and Smart Formula links are explicitly session-local in this increment.
They must be exported before closing. Persisting recipes/results requires a project
schema migration and migration tests; do not silently extend or claim the v1 format.
Manual recalculation and freezing are supported; automatic dependency scheduling
and the multi-spectrum global-fit phase exit are remaining work.

References:
- https://www.itl.nist.gov/div898/handbook/eda/section3/eda353.htm
- https://www.itl.nist.gov/div898/strd/nls/data/LINKS/DATA/Misra1a.dat
