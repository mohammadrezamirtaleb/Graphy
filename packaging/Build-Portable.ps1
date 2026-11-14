[CmdletBinding()]
param(
    [ValidateSet('win-x64', 'win-arm64')]
    [string] $Runtime = 'win-x64',
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?$')]
    [string] $Version = '0.1.0'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/Pf.App/Pf.App.csproj'
$artifactRoot = Join-Path $root 'artifacts/portable'
$name = "Graphy-$Version-$Runtime"
$stage = Join-Path $artifactRoot "$name-$([guid]::NewGuid().ToString('N'))"
$zip = Join-Path $artifactRoot "$name.zip"
$userSdk = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
$sdk = if (Test-Path -LiteralPath $userSdk) { $userSdk } else { (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source }

& $sdk publish $project -c Release -r $Runtime --self-contained -o $stage "-p:Version=$Version"
if ($LASTEXITCODE -ne 0) { throw "Graphy publish failed with exit code $LASTEXITCODE." }
if (!(Test-Path -LiteralPath (Join-Path $stage 'Pf.App.exe'))) { throw 'The published executable is missing.' }

Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $stage
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Portable-Readme.txt') -Destination $stage
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip -Force
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$zip.sha256" -Value "$hash  $name.zip" -Encoding ascii
Write-Output $zip
