[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Invoke-Dotnet {
    param([string[]] $Arguments)
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet failed with exit code $LASTEXITCODE"
    }
}

function Require {
    param([bool] $Condition, [string] $Message)
    if (-not $Condition) { throw $Message }
}

$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$runRoot = Join-Path $repoRoot ('artifacts/package-smoke/' + [Guid]::NewGuid().ToString('N'))
$feed = Join-Path $runRoot 'feed'
$consumer = Join-Path $runRoot 'consumer'
$cache = Join-Path $runRoot 'packages'
New-Item -ItemType Directory -Path $feed, $consumer, $cache -Force | Out-Null

# Pack only an already validated Release build. Each invocation gets a fresh feed/cache.
Invoke-Dotnet -Arguments @('pack', (Join-Path $repoRoot 'src/Sc2Depot/Sc2Depot.csproj'),
    '-c', 'Release', '--no-build', '--no-restore', '-o', $feed)
$packages = @(Get-ChildItem -LiteralPath $feed -Filter '*.nupkg')
Require ($packages.Count -eq 1) 'Expected exactly one newly packed library.'
$package = $packages[0].FullName
$archive = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $entries = @($archive.Entries | ForEach-Object { $_.FullName })
    $nuspecs = @($archive.Entries | Where-Object { $_.FullName.EndsWith('.nuspec', [StringComparison]::Ordinal) })
    Require ($nuspecs.Count -eq 1) 'Expected one package manifest.'
    $reader = [IO.StreamReader]::new($nuspecs[0].Open())
    try { [xml] $nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
    $metadata = $nuspec.package.metadata
    $version = [string] $metadata.version
    Require ([string] $metadata.id -ceq 'Sc2Depot') 'Unexpected package ID.'
    Require ($version -ceq '1.0.0') 'Update the reviewed release contract before changing versions.'
    Require ([string] $metadata.authors -ceq 'ipax77') 'Unexpected authors.'
    Require ([string] $metadata.license.type -ceq 'expression' -and [string] $metadata.license.InnerText -ceq 'MIT') 'Expected SPDX MIT license metadata.'
    Require ([string] $metadata.readme -ceq 'README.md') 'Package README metadata missing.'
    Require ([string] $metadata.projectUrl -ceq 'https://github.com/ipax77/Sc2Depot.NET') 'Unexpected package project URL.'
    Require ([string] $metadata.repository.type -ceq 'git' -and
        [string] $metadata.repository.url -ceq 'https://github.com/ipax77/Sc2Depot.NET') 'Unexpected repository metadata.'
    Require (@($metadata.SelectNodes('.//*[local-name()="dependency"]')).Count -eq 0) 'Unexpected runtime package dependency.'

    $required = @('lib/net10.0/Sc2Depot.dll', 'lib/net10.0/Sc2Depot.xml', 'README.md',
        'LICENSE', 'THIRD-PARTY-NOTICES.md', 'licenses/LICENSE-MIT',
        'docs/TYPED_SUMMARIES.md', 'docs/STATISTICS.md', 'docs/LOCALIZATION_AND_VIEWS.md',
        'docs/SUPPORTED_CASES.md', 'docs/RELEASE_READINESS.md', 'docs/COMPATIBILITY.md', 'docs/BENCHMARKS.md', 'docs/BSN_DECODER.md', 'docs/MAP_HEADERS.md', 'docs/MAP_INFO.md', 'docs/MATCHMAKER_HEADERS.md')
    foreach ($path in $required) { Require ($entries -ccontains $path) "Missing package content: $path" }
    foreach ($path in $entries) {
        $allowed = $required -ccontains $path -or $path -ceq 'Sc2Depot.nuspec' -or
            $path -ceq '_rels/.rels' -or $path -ceq '[Content_Types].xml' -or
            $path -cmatch '^package/services/metadata/core-properties/(?:[0-9a-f]+|nuget)\.psmdcp$'
        Require $allowed "Unreviewed package content: $path"
    }
    foreach ($pair in @(@('LICENSE', 'LICENSE'), @('licenses/LICENSE-MIT', 'tools/reference/upstream/LICENSE-MIT'),
        @('THIRD-PARTY-NOTICES.md', 'docs/PACKAGE_NOTICES.md'))) {
        $stream = $archive.GetEntry($pair[0]).Open()
        try { $actualHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
        finally { $stream.Dispose() }
        $expectedHash = (Get-FileHash -LiteralPath (Join-Path $repoRoot $pair[1]) -Algorithm SHA256).Hash
        Require ($actualHash -ceq $expectedHash) "Package license/notice differs: $($pair[0])"
    }
} finally { $archive.Dispose() }

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Consumer.csproj'), (Join-Path $PSScriptRoot 'Program.cs') -Destination $consumer
# Explicit config and source override avoid user feeds, stale global packages and fallback folders.
$escapedFeed = [Security.SecurityElement]::Escape($feed)
$config = Join-Path $runRoot 'NuGet.Config'
@"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /><add key="local-package" value="$escapedFeed" /></packageSources>
  <fallbackPackageFolders><clear /></fallbackPackageFolders>
</configuration>
"@ | Set-Content -LiteralPath $config -Encoding utf8
$project = Join-Path $consumer 'Consumer.csproj'
Invoke-Dotnet -Arguments @('restore', $project, '--configfile', $config, '--packages', $cache,
    '--source', $feed, '-p:NuGetAudit=false', "-p:SmokePackageVersion=$version")
$assets = Get-Content -LiteralPath (Join-Path $consumer 'obj/project.assets.json') -Raw | ConvertFrom-Json
$libraries = @($assets.libraries.PSObject.Properties)
Require ($libraries.Count -eq 1 -and $libraries[0].Name -ceq "Sc2Depot/$version" -and
    $libraries[0].Value.type -ceq 'package') 'Consumer did not resolve exactly the newly packed package.'
$cachedPackage = Join-Path $cache "sc2depot/$version/sc2depot.$version.nupkg"
Require ((Get-FileHash -LiteralPath $cachedPackage).Hash -ceq (Get-FileHash -LiteralPath $package).Hash) 'Restored package is not the package just built.'
Invoke-Dotnet -Arguments @('build', $project, '-c', 'Release', '--no-restore', '-m:1', '-p:UseSharedCompilation=false', "-p:SmokePackageVersion=$version")
$schemaHash = (Get-FileHash -LiteralPath (Join-Path $repoRoot 'tools/reference/upstream/data/bsn-versioned-schema-96921.json')).Hash.ToLowerInvariant()
$licenseHash = (Get-FileHash -LiteralPath (Join-Path $repoRoot 'tools/reference/upstream/LICENSE-MIT')).Hash.ToLowerInvariant()
Invoke-Dotnet -Arguments @((Join-Path $consumer 'bin/Release/net10.0/Consumer.dll'), (Join-Path $repoRoot 'samples'), $schemaHash, $licenseHash)
Write-Output "Verified package: $package"
Write-Output "SHA-256: $((Get-FileHash -LiteralPath $package).Hash.ToLowerInvariant())"
