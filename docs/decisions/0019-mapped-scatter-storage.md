# 0019 Preserve continuous scatter mappings in schema 5

## Decision

Serialize colormaps through an explicit record containing their name, inversion and ordered position/color stops. Avoid serializing tuple fields or relying on a built-in palette name because users can supply custom stops and alpha values.

Allow continuous colormaps on scatter series and register the existing multidimensional scatter type in the project series discriminator. Reuse the column ID converter so restored X, Y, color and size references resolve to the actual project columns. Reject external columns before writing output.

Advance the project schema to 5 and register a schema 4 identity migration. Earlier projects need no JSON rewrite because the new series discriminator and colormap settings were previously unsupported.

## Consequences

No new dependency or plotting API is required. Tests compare rendered marker positions, colors, sizes and shapes before and after loading, verify mapping changes after a worksheet edit, exercise undoable recoloring, and check safe failure for foreign references in file and folder mode.

Categorical mapping persistence is deferred because its private assignment cache affects category styles independently of the palette. Formula axis links also remain unsupported.
