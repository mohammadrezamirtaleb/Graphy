# Numeric workflow contracts

## Status

Accepted.

## Decision

Define the existing CleanData step as DropNonFiniteRows, preserving raw input in its original worksheet. Extract complete finite unmasked rows into an independent workbook using the shared API command stream. Limit this operation to equally sized numeric double columns and retain metadata.

Validate step ordering, option names and supported values before importing. Keep Linear as the documented fitting model for the current pipeline. Attach prepared plot objects through the existing API command. Label connected observations according to the plotted data.

## Consequences

Existing definitions without options use the stated defaults. Unsupported options now fail explicitly. Runtime errors retain completed upstream steps and any exported files. Transactional multi-step replay and the desktop batch editor remain separate work packages.

## Validation

Seven new workflow acceptance cases failed before implementation. Further failing cases exposed ignored option names and single-column plotting success. Regression tests cover raw-data preservation, paired row alignment, masks, metadata, foreign worksheets, empty/unequal columns, undo/redo and existing workflow callers.
