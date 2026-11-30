# 0021 Use Graphy throughout the repository

## Decision

Use Graphy for the product, public session and COM type names, assembly metadata, solution, automation modules, packaging identities, diagnostics, documentation and repository links. Update all callers atomically so the repository remains buildable. The internal Pf module namespaces and existing file extensions remain unchanged.

The public .NET entry point is `Pf.Api.GraphySession`. The solution is `Graphy.slnx`; the PowerShell module is `Graphy.psd1`. Test culture selection uses `GRAPHY_TEST_CULTURE`. Product settings and diagnostics use Graphy directories.

Advance the project schema to 7 for the `GraphyProject` manifest identity and register a schema 6 migration. Worksheet and graph JSON needs no rewrite. Legacy format labels remain readable through the existing loader and resaving writes the current identity.

## Consequences

Consumers must update session and COM type names, module import paths, and environment variable names. Existing project files remain readable. Previously used settings directories are not automatically copied. No external dependencies are introduced.

An architecture test checks tracked filenames and text for the retired product token and verifies assembly product metadata. Migration tests cover schema 6 loading and resaving with the new manifest. This coordinated naming refactor is one atomic task despite exceeding the usual small-commit target.

Historical Git objects retain their original contents. No published history is rewritten.
