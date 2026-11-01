# Running the full unit suite under a culture

Set `PLOTFORGE_TEST_CULTURE` to a culture name before launching `dotnet test` for
`tests/Unit/Pf.UnitTests/Pf.UnitTests.csproj`. A module initializer sets default
thread cultures before tests execute. `CultureHarnessTests` verifies the requested
culture is active inside the worker. The environment variable is optional.

CI runs de-DE, fr-FR, tr-TR, ja-JP, fa-IR, and ar-SA after the normal test suite.
The Persian run caught locale-sensitive negative exponent signs in scientific and
engineering tick labels; both formatting paths now explicitly use invariant culture.
