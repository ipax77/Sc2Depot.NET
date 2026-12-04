[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Invoke-Dotnet {
    param([string[]] $Arguments)
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed with exit code $LASTEXITCODE" }
}

function Require {
    param([bool] $Condition, [string] $Message)
    if (-not $Condition) { throw $Message }
}

$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$runRoot = Join-Path $repoRoot ('artifacts/cli-smoke/' + [Guid]::NewGuid().ToString('N'))
$feed = Join-Path $runRoot 'feed'
$toolPath = Join-Path $runRoot 'tools'
$cache = Join-Path $runRoot 'packages'
New-Item -ItemType Directory -Path $feed, $toolPath, $cache -Force | Out-Null

Invoke-Dotnet -Arguments @('pack', (Join-Path $repoRoot 'src/Sc2Depot.Cli/Sc2Depot.Cli.csproj'),
    '-c', 'Release', '--no-build', '--no-restore', '-o', $feed)
$packages = @(Get-ChildItem -LiteralPath $feed -Filter '*.nupkg')
Require ($packages.Count -eq 1) 'Expected exactly one newly packed CLI.'
$package = $packages[0].FullName
$archive = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $reader = [IO.StreamReader]::new($archive.GetEntry('Sc2Depot.Cli.nuspec').Open())
    try { [xml] $nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
    $metadata = $nuspec.package.metadata
    $version = [string] $metadata.version
    Require ([string] $metadata.id -ceq 'Sc2Depot.Cli') 'Unexpected package ID.'
    Require ($version -ceq '1.0.0') 'Update the reviewed release contract before changing versions.'
    Require ([string] $metadata.packageTypes.packageType.name -ceq 'DotnetTool') 'Expected a .NET tool package.'
    Require ([string] $metadata.license.InnerText -ceq 'MIT') 'Expected MIT license metadata.'
    Require ([string] $metadata.readme -ceq 'README.md') 'Package README metadata missing.'
    Require ([string] $metadata.projectUrl -ceq 'https://github.com/ipax77/Sc2Depot.NET') 'Unexpected package project URL.'
    Require ([string] $metadata.repository.type -ceq 'git' -and
        [string] $metadata.repository.url -ceq 'https://github.com/ipax77/Sc2Depot.NET') 'Unexpected repository metadata.'
    foreach ($path in @('tools/net10.0/any/Sc2Depot.Cli.dll', 'tools/net10.0/any/Sc2Depot.dll',
        'tools/net10.0/any/Sc2Depot.Cli.runtimeconfig.json', 'tools/net10.0/any/Sc2Depot.Cli.deps.json',
        'tools/net10.0/any/DotnetToolSettings.xml', 'README.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'licenses/LICENSE-MIT')) {
        Require ($null -ne $archive.GetEntry($path)) "Missing package content: $path"
    }
} finally { $archive.Dispose() }

$escapedFeed = [Security.SecurityElement]::Escape($feed)
$config = Join-Path $runRoot 'NuGet.Config'
@"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /><add key="local-package" value="$escapedFeed" /></packageSources>
  <fallbackPackageFolders><clear /></fallbackPackageFolders>
</configuration>
"@ | Set-Content -LiteralPath $config -Encoding utf8
$previousPackages = $env:NUGET_PACKAGES
try {
    $env:NUGET_PACKAGES = $cache
    Invoke-Dotnet -Arguments @('tool', 'install', 'Sc2Depot.Cli', '--version', $version,
        '--tool-path', $toolPath, '--configfile', $config, '--no-cache')
} finally { $env:NUGET_PACKAGES = $previousPackages }

$command = Join-Path $toolPath $(if ($IsWindows) { 'sc2depot.exe' } else { 'sc2depot' })
function Invoke-Cli {
    param([string[]] $Arguments, [string] $InputFile)
    $start = [Diagnostics.ProcessStartInfo]::new($command)
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.RedirectStandardInput = $true
    foreach ($argument in $Arguments) { $start.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($start)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if ($InputFile) {
            $stream = [IO.File]::OpenRead($InputFile)
            try { $stream.CopyTo($process.StandardInput.BaseStream) } finally { $stream.Dispose() }
        }
        $process.StandardInput.Close()
        if (-not $process.WaitForExit(30000)) {
            $process.Kill($true)
            throw 'CLI timed out.'
        }
        return @{ Code = $process.ExitCode; Out = $stdout.GetAwaiter().GetResult(); Err = $stderr.GetAwaiter().GetResult() }
    } finally { $process.Dispose() }
}

$help = Invoke-Cli -Arguments @('--help')
Require ($help.Code -eq 0 -and $help.Out.Contains('Usage: sc2depot') -and $help.Err -eq '') 'Installed help failed.'
$reportedVersion = Invoke-Cli -Arguments @('--version')
Require ($reportedVersion.Code -eq 0 -and $reportedVersion.Out.Trim() -ceq $version) 'Installed version differs from the package.'
$samples = @(Get-ChildItem -LiteralPath (Join-Path $repoRoot 'samples') -Filter '*.s2gs') +
    @(Get-ChildItem -LiteralPath (Join-Path $repoRoot 'samples/build-order') -Filter '*.s2gs') +
    @(Get-ChildItem -LiteralPath (Join-Path $repoRoot 'samples/release-readiness') -Filter '*.s2gs')
Require ($samples.Count -eq 7) 'Expected seven real fixtures.'
foreach ($sample in $samples) {
    $result = Invoke-Cli -Arguments @('--compact', $sample.FullName)
    Require ($result.Code -eq 0 -and $result.Err -eq '') "Export failed: $($sample.Name): $($result.Err)"
    $json = $result.Out | ConvertFrom-Json
    Require ($json.formatVersion -eq 1 -and $json.summary.players.Count -gt 0 -and
        $json.summary.statistics.instances.Count -gt 0) 'Incomplete JSON export.'
}
$raw = Invoke-Cli -Arguments @('--raw', '--compact', '-') -InputFile $samples[0].FullName
Require ($raw.Code -eq 0 -and $raw.Err -eq '') 'Raw stdin export failed.'
$rawJson = $raw.Out | ConvertFrom-Json -Depth 512
Require ($rawJson.summary.roots.Count -gt 0 -and $rawJson.summary.roots[0].wireBytes.Length -gt 0) 'Missing raw roots/wire bytes.'
$mapDirectory = Join-Path $repoRoot 'samples/map-headers'
$mapManifest = Get-Content -LiteralPath (Join-Path $mapDirectory 'manifest.json') -Raw | ConvertFrom-Json
Require ($mapManifest.samples.Count -eq 4) 'Expected four map-header fixtures.'
foreach ($sample in $mapManifest.samples) {
    $result = Invoke-Cli -Arguments @('--compact', (Join-Path $mapDirectory $sample.file))
    Require ($result.Code -eq 0 -and $result.Err -eq '') "Map-header export failed: $($sample.file): $($result.Err)"
    $json = $result.Out | ConvertFrom-Json -Depth 512
    Require ($json.formatVersion -eq 1 -and $json.mapHeader.id -ceq [string] $sample.observed.mapId -and
        $json.mapHeader.version -ceq [string] $sample.observed.rawVersion -and
        $json.mapHeader.fileName -ceq $sample.observed.filename -and
        $json.mapHeader.resultDefinitions.Count -eq $sample.observed.resultDefinitionCount -and
        $json.mapHeader.consumedBytes -eq $sample.bytes) 'Incomplete map-header JSON.'
    Require ($json.mapHeader.PSObject.Properties.Name -cnotcontains 'raw') 'Unexpected complete raw header in default output.'
}
$smallHeader = $mapManifest.samples | Sort-Object bytes | Select-Object -First 1
$smallPath = Join-Path $mapDirectory $smallHeader.file
$mapRaw = Invoke-Cli -Arguments @('--format', 's2mh', '--raw', '--compact', '-') -InputFile $smallPath
Require ($mapRaw.Code -eq 0 -and $mapRaw.Err -eq '') 'Map-header stdin export failed.'
$mapRawJson = $mapRaw.Out | ConvertFrom-Json -Depth 512
$rawBytes = [Convert]::FromBase64String($mapRawJson.mapHeader.raw.wireBytes)
Require ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($rawBytes)).ToLowerInvariant() -ceq $smallHeader.sha256) 'Raw map header differs from the original file.'
$uppercasePath = Join-Path $runRoot 'map.S2MH'
[IO.File]::Copy($smallPath, $uppercasePath)
$uppercase = Invoke-Cli -Arguments @('--compact', $uppercasePath)
Require ($uppercase.Code -eq 0 -and $uppercase.Err -eq '') 'Uppercase extension selection failed.'
$renamedPath = Join-Path $runRoot 'map.bin'
[IO.File]::Copy($smallPath, $renamedPath)
$explicit = Invoke-Cli -Arguments @('--format', 'S2MH', '--compact', $renamedPath)
Require ($explicit.Code -eq 0 -and $explicit.Err -eq '' -and $explicit.Out -ceq $uppercase.Out) 'Explicit format override differs from automatic selection.'
foreach ($case in @(
    @{ Arguments = @(); Code = 2 },
    @{ Arguments = @('--unknown'); Code = 2 },
    @{ Arguments = @('--format'); Code = 2 },
    @{ Arguments = @('--format', 's2ml', '-'); Code = 2 },
    @{ Arguments = @($renamedPath); Code = 2 },
    @{ Arguments = @((Join-Path $runRoot 'missing.s2gs')); Code = 1 },
    @{ Arguments = @((Join-Path $runRoot 'missing.s2mh')); Code = 1 },
    @{ Arguments = @('--format', 's2gs', $uppercasePath); Code = 1 },
    @{ Arguments = @('--format', 's2mh', '-'); Code = 1 },
    @{ Arguments = @('-'); Code = 1 })) {
    $result = Invoke-Cli -Arguments $case.Arguments
    Require ($result.Code -eq $case.Code -and $result.Out -eq '' -and $result.Err.Length -gt 0) 'Failure exit/stream contract differs.'
}
$infoDirectory = Join-Path $repoRoot 'samples/map-info'
$infoManifest = Get-Content -LiteralPath (Join-Path $infoDirectory 'manifest.json') -Raw | ConvertFrom-Json
Require ($infoManifest.samples.Count -eq 4) 'Expected four map-information fixtures.'
foreach ($sample in $infoManifest.samples) {
    $infoPath = Join-Path $infoDirectory $sample.file
    $infoArguments = @('--compact', $infoPath)
    if ($sample.trailingHex.Length -gt 0) {
        $rejected = Invoke-Cli -Arguments $infoArguments
        Require ($rejected.Code -eq 1 -and $rejected.Out -eq '' -and $rejected.Err.Length -gt 0) 'Legacy suffix accepted without opt-in.'
        $infoArguments = @('--allow-legacy-trailing-byte') + $infoArguments
    }
    $result = Invoke-Cli -Arguments $infoArguments
    Require ($result.Code -eq 0 -and $result.Err -eq '') "Map-information export failed: $($sample.file): $($result.Err)"
    $json = $result.Out | ConvertFrom-Json -Depth 512
    Require ($json.formatVersion -eq 1 -and $json.mapInfo.id -ceq [string] $sample.observed.mapId -and
        $json.mapInfo.version -ceq [string] $sample.observed.rawVersion -and
        $json.mapInfo.name -ceq $sample.observed.name -and
        $json.mapInfo.consumedBytes -eq ($sample.bytes - $sample.trailingHex.Length / 2)) 'Incomplete map-information JSON.'
    Require ($json.mapInfo.PSObject.Properties.Name -cnotcontains 'raw' -and
        $json.mapInfo.PSObject.Properties.Name -cnotcontains 'inputBytes') 'Unexpected complete raw S2MI in ordinary output.'
    $suffix = [Convert]::FromBase64String($json.mapInfo.trailingBytes)
    Require ([Convert]::ToHexString($suffix).ToLowerInvariant() -ceq $sample.trailingHex) 'Ordinary export lost the S2MI suffix.'
    $infoRaw = Invoke-Cli -Arguments @('--format', 's2mi', '--raw', '--compact', '--allow-legacy-trailing-byte', '-') -InputFile $infoPath
    Require ($infoRaw.Code -eq 0 -and $infoRaw.Err -eq '') 'Raw S2MI stdin export failed.'
    $infoJson = ($infoRaw.Out | ConvertFrom-Json -Depth 512).mapInfo
    $infoBytes = [Convert]::FromBase64String($infoJson.inputBytes)
    Require ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($infoBytes)).ToLowerInvariant() -ceq $sample.sha256) 'Raw S2MI input differs from the original file.'
    [byte[]] $reconstructed = [Convert]::FromBase64String($infoJson.raw.wireBytes) + [Convert]::FromBase64String($infoJson.trailingBytes)
    Require ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($reconstructed)).ToLowerInvariant() -ceq $sample.sha256) 'Root plus suffix differs from the original S2MI file.'
}
$infoSample = $infoManifest.samples | Where-Object trailingHex -EQ '' | Select-Object -First 1
$uppercaseInfoPath = Join-Path $runRoot 'map.S2MI'
[IO.File]::Copy((Join-Path $infoDirectory $infoSample.file), $uppercaseInfoPath)
$uppercaseInfo = Invoke-Cli -Arguments @('--compact', $uppercaseInfoPath)
Require ($uppercaseInfo.Code -eq 0 -and $uppercaseInfo.Err -eq '') 'Uppercase S2MI selection failed.'
$renamedInfoPath = Join-Path $runRoot 'info.bin'
[IO.File]::Copy($uppercaseInfoPath, $renamedInfoPath)
$explicitInfo = Invoke-Cli -Arguments @('--format', 'S2MI', '--compact', $renamedInfoPath)
Require ($explicitInfo.Code -eq 0 -and $explicitInfo.Err -eq '' -and $explicitInfo.Out -ceq $uppercaseInfo.Out) 'Explicit S2MI selection differs.'
foreach ($case in @(
    @{ Arguments = @('--allow-legacy-trailing-byte', '-'); Code = 2 },
    @{ Arguments = @('--allow-legacy-trailing-byte', $uppercasePath); Code = 2 },
    @{ Arguments = @('--format', 's2mi', '--format', 's2mi', '-'); Code = 2 },
    @{ Arguments = @('--format', 's2mi', '-'); Code = 1 },
    @{ Arguments = @((Join-Path $runRoot 'missing.s2mi')); Code = 1 })) {
    $result = Invoke-Cli -Arguments $case.Arguments
    Require ($result.Code -eq $case.Code -and $result.Out -eq '' -and $result.Err.Length -gt 0) 'S2MI failure exit/stream contract differs.'
}
$queueDirectory = Join-Path $repoRoot 'samples/matchmaker-headers'
$queueManifest = Get-Content -LiteralPath (Join-Path $queueDirectory 'manifest.json') -Raw | ConvertFrom-Json
Require ($queueManifest.samples.Count -eq 4) 'Expected four matchmaker-header fixtures.'
foreach ($sample in $queueManifest.samples) {
    $queuePath = Join-Path $queueDirectory $sample.file
    $result = Invoke-Cli -Arguments @('--compact', $queuePath)
    Require ($result.Code -eq 0 -and $result.Err -eq '') "S2QH export failed: $($result.Err)"
    $json = $result.Out | ConvertFrom-Json -Depth 512
    Require ($json.formatVersion -eq 1 -and $json.matchmakerHeader.id -ceq [string] $sample.observed.handle.m_id -and
        $json.matchmakerHeader.version -ceq [string] $sample.observed.handle.m_version -and
        $json.matchmakerHeader.maps.Count -eq $sample.observed.mapCount -and
        $json.matchmakerHeader.consumedBytes -eq $sample.bytes) 'Incomplete S2QH JSON.'
    Require ($json.matchmakerHeader.PSObject.Properties.Name -cnotcontains 'raw') 'Unexpected complete raw S2QH.'
    $queueRaw = Invoke-Cli -Arguments @('--format', 's2qh', '--raw', '--compact', '-') -InputFile $queuePath
    Require ($queueRaw.Code -eq 0 -and $queueRaw.Err -eq '') 'Raw S2QH stdin export failed.'
    $rawBytes = [Convert]::FromBase64String(($queueRaw.Out | ConvertFrom-Json -Depth 512).matchmakerHeader.raw.wireBytes)
    Require ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($rawBytes)).ToLowerInvariant() -ceq $sample.sha256) 'Raw S2QH differs from original input.'
}
$uppercaseQueuePath = Join-Path $runRoot 'queue.S2QH'
[IO.File]::Copy((Join-Path $queueDirectory $queueManifest.samples[0].file), $uppercaseQueuePath)
$uppercaseQueue = Invoke-Cli -Arguments @('--compact', $uppercaseQueuePath)
Require ($uppercaseQueue.Code -eq 0 -and $uppercaseQueue.Err -eq '') 'Uppercase S2QH selection failed.'
$renamedQueuePath = Join-Path $runRoot 'queue.bin'
[IO.File]::Copy($uppercaseQueuePath, $renamedQueuePath)
$explicitQueue = Invoke-Cli -Arguments @('--format', 'S2QH', '--compact', $renamedQueuePath)
Require ($explicitQueue.Code -eq 0 -and $explicitQueue.Err -eq '' -and $explicitQueue.Out -ceq $uppercaseQueue.Out) 'Explicit S2QH selection differs.'
foreach ($case in @(
    @{ Arguments = @('--allow-legacy-trailing-byte', $uppercaseQueuePath); Code = 2 },
    @{ Arguments = @('--format', 's2qh', '--format', 's2qh', '-'); Code = 2 },
    @{ Arguments = @('--format', 's2qh', '-'); Code = 1 },
    @{ Arguments = @((Join-Path $runRoot 'missing.s2qh')); Code = 1 })) {
    $result = Invoke-Cli -Arguments $case.Arguments
    Require ($result.Code -eq $case.Code -and $result.Out -eq '' -and $result.Err.Length -gt 0) 'S2QH failure exit/stream contract differs.'
}
$localizationDirectory = Join-Path $repoRoot 'samples/matchmaker-localization'
$localizationManifest = Get-Content -LiteralPath (Join-Path $localizationDirectory 'manifest.json') -Raw | ConvertFrom-Json
$localizationExpected = Get-Content -LiteralPath (Join-Path $localizationDirectory 'expected.json') -Raw | ConvertFrom-Json -AsHashtable
Require ($localizationManifest.files.Count -eq 8) 'Expected eight S2QL fixtures.'
foreach ($sample in $localizationManifest.files) {
    $queuePath = Join-Path $queueDirectory $sample.header
    $localized = Invoke-Cli -Arguments @('--format', 's2qh', '--raw', '--compact', '--s2ql-directory',
        $localizationDirectory, '--locale', 'zzZZ', '--locale', $sample.locale, '-') -InputFile $queuePath
    Require ($localized.Code -eq 0 -and $localized.Err -eq '') "Localized S2QH export failed: $($localized.Err)"
    $json = $localized.Out | ConvertFrom-Json -Depth 512
    $expected = $localizationExpected[$sample.sha256]
    Require ($json.localizedStrings.name.text -ceq $expected['0'] -and
        $json.localizedStrings.shortName.text -ceq $expected['1'] -and
        $json.localizedStrings.description.text -ceq $expected['2']) 'Localized queue strings differ.'
    Require ($json.localizedStrings.name.file.sha256 -ceq $sample.sha256 -and
        $json.localizedStrings.name.locale.code -ceq $sample.locale) 'Localization provenance differs.'
    $rawBytes = [Convert]::FromBase64String($json.matchmakerHeader.raw.wireBytes)
    Require ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($rawBytes)).ToLowerInvariant() -ceq
        [IO.Path]::GetFileNameWithoutExtension($sample.header)) 'Localization altered raw S2QH bytes.'
}
$emptyLocalizationDirectory = Join-Path $runRoot 'empty-localization'
New-Item -ItemType Directory -Path $emptyLocalizationDirectory | Out-Null
$missingLocalization = Invoke-Cli -Arguments @('--s2ql-directory', $emptyLocalizationDirectory, '--locale', 'enUS', $uppercaseQueuePath)
Require ($missingLocalization.Code -eq 0 -and $missingLocalization.Err -eq '') 'Missing S2QL should remain unresolved.'
Require ($null -eq ($missingLocalization.Out | ConvertFrom-Json).localizedStrings.name.text) 'Missing S2QL resolved unexpectedly.'
$english = $localizationManifest.files | Where-Object { $_.header -ceq $queueManifest.samples[0].file -and $_.locale -ceq 'enUS' } | Select-Object -First 1
[IO.File]::WriteAllText((Join-Path $emptyLocalizationDirectory ($english.sha256 + '.s2ql')), '<locale/>')
$corruptLocalization = Invoke-Cli -Arguments @('--s2ql-directory', $emptyLocalizationDirectory, '--locale', 'enUS', $uppercaseQueuePath)
Require ($corruptLocalization.Code -eq 1 -and $corruptLocalization.Out -eq '' -and $corruptLocalization.Err.Contains('SHA-256')) 'S2QL hash mismatch did not fail atomically.'
$invalidLocalization = Invoke-Cli -Arguments @('--locale', 'enUS', $uppercaseQueuePath)
Require ($invalidLocalization.Code -eq 2 -and $invalidLocalization.Out -eq '' -and $invalidLocalization.Err.Length -gt 0) 'Invalid S2QL options did not fail.'
Write-Output "Verified CLI package (seven summaries, four map headers, four map information files, four matchmaker headers, eight localizations, raw/stdin exports and format selection): $package"
Write-Output "SHA-256: $((Get-FileHash -LiteralPath $package).Hash.ToLowerInvariant())"
