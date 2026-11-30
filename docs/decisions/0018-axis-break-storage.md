# 0018 Preserve axis breaks in project schema 4

## Decision

Use a scale converter on stored axis properties to extend the existing scale discriminator format with `BrokenScale`. Store its underlying scale, break settings, range and inversion explicitly. On restoration, make the axis refer to the same break object as its scale so subsequent edits and undo operate on the rendered settings.

Advance the project schema to 4. Register an identity migration from schema 3 because existing unbroken axis records already have the required representation. Test both a legacy graph record and workbook migrations through the default registry.

## Consequences

Compressed and folder projects share the same implementation. No new dependency or public plotting API is required. Existing unsupported graph configurations continue to fail explicitly. Older applications reject schema 4 rather than accidentally discarding the new scale representation.

Regression tests cover logarithmic scale mapping, break styling, inversion, shared object identity and removal with undo after loading.
