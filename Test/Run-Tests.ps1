[CmdletBinding()]
param(
    [ValidateSet('All', 'Arch', 'Unit', 'Ui', 'Locale', 'Perf')]
    [string] $Suite = 'All',
    [switch] $CultureMatrix,
    [switch] $Coverage
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$localSdk = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
$sdk = if (Test-Path -LiteralPath $localSdk) { $localSdk } else { (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source }
$results = Join-Path $PSScriptRoot ("TestResults/" + [guid]::NewGuid().ToString('N'))
$projects = [ordered]@{
    Arch = 'Arch/Pf.ArchTests/Pf.ArchTests.csproj'
    Unit = 'Unit/Pf.UnitTests/Pf.UnitTests.csproj'
    Ui = 'Ui/Pf.UiTests/Pf.UiTests.csproj'
    Locale = 'Locale/Pf.LocaleTests/Pf.LocaleTests.csproj'
    Perf = 'Perf/Pf.PerfSpikes/Pf.PerfSpikes.csproj'
}

& $sdk build (Join-Path $root 'Plotforge.slnx') -c Release -m:1 -p:TreatWarningsAsErrors=true -p:Nullable=enable -p:RunAnalyzers=true
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$failed = [System.Collections.Generic.List[string]]::new()
$previousCulture = $env:PLOTFORGE_TEST_CULTURE
try {
    $env:PLOTFORGE_TEST_CULTURE = $null
    foreach ($name in $projects.Keys) {
        if ($Suite -ne 'All' -and $Suite -ne $name) { continue }
        $arguments = @('test', (Join-Path $PSScriptRoot $projects[$name]), '-c', 'Release', '--no-build', '--no-restore',
            '--logger', 'trx', '--results-directory', (Join-Path $results $name))
        $collect = $Coverage -and $name -in @('Arch', 'Unit')
        if ($collect) { $arguments += @('--collect', 'XPlat Code Coverage') }
        & $sdk @arguments
        if ($LASTEXITCODE -ne 0) { $failed.Add($name) }
        if ($collect -and !(Get-ChildItem -LiteralPath (Join-Path $results $name) -Filter coverage.cobertura.xml -Recurse -ErrorAction SilentlyContinue)) {
            $failed.Add("$name-coverage")
        }
    }
    if ($CultureMatrix) {
        foreach ($culture in @('de-DE', 'fr-FR', 'tr-TR', 'ja-JP', 'fa-IR', 'ar-SA')) {
            $env:PLOTFORGE_TEST_CULTURE = $culture
            & $sdk test (Join-Path $PSScriptRoot $projects.Unit) -c Release --no-build --no-restore --logger trx --results-directory (Join-Path $results "Culture-$culture")
            if ($LASTEXITCODE -ne 0) { $failed.Add("Culture-$culture") }
        }
    }
}
finally {
    $env:PLOTFORGE_TEST_CULTURE = $previousCulture
}
Write-Output "Test reports: $results"
if ($failed.Count -gt 0) {
    Write-Error ("Failed test suites: " + ($failed -join ', ')) -ErrorAction Continue
    exit 1
}
exit 0
