# Sc2Depot.NET release notes and policy

## Status and identity

The source tree targets 1.1.0 for both packages. Publication is a separate
manual decision. See the [changelog](https://github.com/ipax77/Sc2Depot.NET/blob/main/CHANGELOG.md)
for the version history.

The [v1.0 release](https://github.com/ipax77/Sc2Depot.NET/tree/v1.0) is available on NuGet as
[Sc2Depot 1.0.0](https://www.nuget.org/packages/Sc2Depot/1.0.0) (namespace `Sc2Depot`)
and [Sc2Depot.Cli 1.0.0](https://www.nuget.org/packages/Sc2Depot.Cli/1.0.0) (command `sc2depot`).
Both packages target .NET 10 and use the MIT license. The maintainer is `ipax77`.

The [1.x compatibility policy](COMPATIBILITY.md) freezes the public API and
documents CLI/JSON evolution, behavior guarantees and evidence limits. See the
[support matrix](SUPPORTED_CASES.md) for tested formats, fixtures and exclusions.
No universal historical/future game support or throughput guarantee is implied.

## Changes in 1.1.0

The library adds [S2GS lobby attributes](TYPED_SUMMARIES.md#lobby-attributes)
as a cached view on `GameSummary`. It preserves the 1.0 API and parser defaults.
The CLI bundles the updated library and keeps the existing command options
and JSON `formatVersion` 1. The dedicated lobby view is library-only.

## Changes from 0.1.0-preview.1 to 1.0.0

- Retains offline S2GS summaries, S2ML localization, complete raw data, statistics,
  score groups, graphs and build orders from the published preview.
- Adds plain-BSN S2MH map-header, S2MI map-information and S2QH matchmaker-header
  byte/stream parsers with typed metadata and complete raw/input preservation.
- Adds bounded S2QL XML tables and explicit queue-name/description resolution
  through caller-supplied tables, with ordered locale fallback.
- Adds CLI extension selection and `--format s2gs|s2mh|s2mi|s2qh`, including
  binary stdin; bare stdin remains S2GS. `--allow-legacy-trailing-byte` is S2MI-only.
  `--s2ql-directory` and ordered `--locale` options enable local S2QH localization.
- Retains S2GS JSON conventions. New envelopes use `formatVersion: 1` and preserve
  arbitrary-precision numbers, raw bytes, slots, duplicates and unresolved values.
- Establishes a reviewed public API inventory and complete JSON contract snapshots.
  No parser algorithm or existing fixture/reference baseline changes are part of
  the 1.0 preparation slice.

Existing S2GS/S2ML consumers can update the package reference without a namespace
or API migration. New formats follow their linked contracts: [S2MH](MAP_HEADERS.md),
[S2MI](MAP_INFO.md), [S2QH/S2QL](MATCHMAKER_HEADERS.md), and [CLI](CLI.md).

## Package and performance review

The library package must identify `Sc2Depot` / `1.1.0` / `ipax77`, SPDX `MIT`,
canonical repository metadata, and the packaged README, with no runtime package
dependencies. The CLI must identify `Sc2Depot.Cli` / `1.1.0` and install as
`sc2depot`. Both smoke scripts enforce the reviewed version.

Allowlisted package contents include the net10.0 assembly, XML API documentation,
licenses/notices, embedded schema and reviewed contracts. The library's API
analyzer, tests, game fixtures, Python tools and build hooks are not shipped.
Smoke checks compare notice/license bytes and embedded schema/license hashes,
restore into fresh caches from local-only feeds, and run an ordinary library
consumer and installed CLI over the preserved formats and localization cases.

Existing [benchmarks](BENCHMARKS.md) remain the performance evidence. Full-tree
fidelity has substantial allocation costs (about 19.53–19.55 MiB per measured
Direct Strike typed parse). These are cumulative allocations, not peak memory.
ShortRun variation does not support stable timing thresholds or throughput
promises. The [lobby benchmarks](BENCHMARKS.md#s18-lobby-attributes) compare
parsing before and after the change and measure first access to the view.

## Validation and publication gate

Run the complete [build/package checks](../CONTRIBUTING.md#build-and-validate),
the separate [Python reference checks](../CONTRIBUTING.md#reference-validation),
and the benchmark runner smoke command. Tests never invoke Python, fetch data,
or regenerate reference expectations. The 1.0 API/JSON baselines are application
compatibility contracts, not new independent evidence about game formats.

Local Windows validation on 3 December 2026 with .NET SDK 10.0.403 and Python
3.13.2 passed: Release build (zero warnings/errors), formatting, all 522 MSTest
cases, both isolated package checks, all seven Python reference commands, and
the BenchmarkDotNet runner Dry smoke job. The 32 new JSON cases cover 16 snapshots
in compact/indented modes. Negative checks rejected a missing declared API
(RS0017) and a changed JSON format version; original files were restored and
normal verification passed. Reports are ignored under `artifacts/release-1.0/`;
package artifacts are under `artifacts/package-smoke/` and `artifacts/cli-smoke/`.
See S17 in the [roadmap](roadmap.md). No performance improvement is claimed.

The prior source commit `b097cc8` passed
[Windows/Linux CI run 47183830350](https://github.com/ipax77/Sc2Depot.NET/actions/runs/47183830350).
That run predates the 1.0 preparation. Before publishing a new version, the
maintainer must complete the following steps.

1. Review the final diff, API/JSON contract changes and release notes.
2. Push/commit the reviewed candidate and confirm Windows/Linux hosted CI for
   that exact commit, including package and benchmark smoke checks.
3. Confirm registry ownership and access, and check that the proposed version is
   unused for both packages. Review the exact locally validated artifacts and
   select the release tag and channel.
4. Make a separate publication decision. CI and all preparation commands only
   build/check artifacts; they do not push packages or create releases.

The original preview review and S09–S16 validation history remain in the roadmap
and format/fixture evidence documents. The project claims no endorsement by
Talv, sc2arcade, Blizzard or sc2reader's authors, and does not relicense game data.
