# Test quality gates

## Status

Accepted.

## Decision

Use the requested Test directory as the single home for automated tests. Move existing projects without changing their relative depth, preserve xUnit suites and existing dependencies, and use one PowerShell runner for local and CI checks. Keep integration tests under Unit/Integration to reuse the existing non-UI test host and full culture matrix.

Run performance suites serially and without coverage instrumentation. Retain their existing timing budgets. Collect reports even when a suite fails. Add dependency-cycle and foundational-layer allowlist tests alongside compiled assembly checks.

## Consequences

Existing solution and culture-test paths change to Test. Consumers invoking old test paths must update them. Unit integration coverage is reported with the Unit assembly. CI failures expose unmet gates and can block merging when repository branch protection requires the CI check.
