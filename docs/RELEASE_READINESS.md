# Release readiness: 0.1.0-preview.1

## Publication status

The maintainer published both preview packages on NuGet on 3 December 2026:

- [Sc2Depot 0.1.0-preview.1](https://www.nuget.org/packages/Sc2Depot/0.1.0-preview.1)
- [Sc2Depot.Cli 0.1.0-preview.1](https://www.nuget.org/packages/Sc2Depot.Cli/0.1.0-preview.1)

The [Windows/Linux CI run](https://github.com/ipax77/Sc2Depot.NET/actions/runs/47154235459)
passed. The local validation record below describes the earlier readiness review;
publication remains a manual maintainer action.

## Agreed identity and policy

### Unreleased S16 localization support

Source builds add `S2qlStringTable`, `SummaryLocalization.ResolveS2ql`,
`MatchmakerHeader.ResolveStrings` and `MatchmakerHeaderStrings`. The CLI accepts
`--s2ql-directory` plus ordered `--locale` options for S2QH export. Eight real
tables cover English/German names and descriptions for the four S15 headers.
The [contract](MATCHMAKER_HEADERS.md#s2ql-string-tables-and-resolution-s16)
documents bounded lowercase XML decoding and unresolved-reference behavior.
Package versions remain unchanged; publication requires a new version and a
separate maintainer decision. Validation evidence is in S16 of the roadmap.

### Unreleased S15 matchmaker-header support

Source builds add `MatchmakerHeaderParser`, `MatchmakerHeaderParseOptions` and
`MatchmakerHeader`, plus CLI extension selection and `--format s2qh`. The
[API contract](MATCHMAKER_HEADERS.md) describes the pinned catalog, bounded
single-root decoding, owned input, raw fidelity and unresolved S2QL references.
Four preserved real headers have full reference comparisons and byte-exact
roundtrips. Isolated package-consumer and installed-tool checks exercise all four.
Package versions remain unchanged; choose a new version before publication.
No package publication is part of S15. Validation evidence is in the roadmap.

### Unreleased S11 source changes

Source builds add `MapHeaderParser`, `MapHeaderParseOptions`, `MapHeader`, and
`DepotCacheHandle`, reusing the existing public raw-value and localization types.
The [map-header contract](MAP_HEADERS.md) describes the additive API and the four
real fixtures used for validation. Plain-BSN headers are supported; S11 itself
made no CLI change (S12 adds export below). The library package includes the new contract, and its isolated consumer
check exercises all four headers as well as the existing seven summaries.

These additions are not in the published `0.1.0-preview.1` packages. Local package
checks retain the existing version; choose a new version before any publication.
No package publication is part of S11.

### Unreleased S12 CLI changes

S12 source changes add S2MH CLI export selected by `.s2mh`/`.s2gs` extensions,
case-insensitively, with `--format s2gs|s2mh` for overrides and binary stdin.
Bare stdin retains its S2GS default, and the S2GS JSON envelope remains unchanged.
The additive `mapHeader` JSON envelope and raw-root behavior are documented in
the [CLI contract](CLI.md). These CLI changes are also unreleased; package checks
build local artifacts only and do not replace the published preview.

### Unreleased S13 library changes

S13 adds `MapInfoParser`, `MapInfoParseOptions`, and `MapInfo` for offline plain-BSN
S2MI parsing with typed metadata and complete raw/input preservation. The
[map-information contract](MAP_INFO.md) documents strict default consumption and
explicit single-byte legacy suffix acceptance. Four real fixtures are compared
through byte/stream APIs and exercised by the isolated package consumer.
The contract is packaged; no CLI format, package version or publication changes.

### Unreleased S14 CLI changes

S14 adds `.s2mi` extension selection and `--format s2mi`, with a `mapInfo` JSON
envelope. Raw export preserves the complete root and input bytes; ordinary export
retains any explicitly accepted legacy suffix. `--allow-legacy-trailing-byte` is
S2MI-only and independent of `--strict`. The installed-tool check covers all four
S2MI fixtures alongside existing summaries and headers. See [the CLI contract](CLI.md).
Package versions remain unchanged and publication is a separate manual decision.

### Existing release policy

On 3 December 2026 the maintainer approved package ID `Sc2Depot`, initial
version `0.1.0-preview.1`, author/maintainer `ipax77`, local/CI package validation,
and manual publication only after a separate release decision. The project is
MIT-licensed and targets .NET 10. This does not claim endorsement or ownership
by Talv, sc2arcade, Blizzard, or sc2reader's authors.

This is a preview API. Later preview versions may change signatures and behavior;
changes must be described in release notes. Do not silently replace an already
published package version. Stable 1.0 compatibility is not promised by this
candidate; decide the stable compatibility contract before a 1.0 release.
Validation commands build and check local artifacts; they do not publish packages.

The project is named `Sc2Depot.NET`, with library package/namespace `Sc2Depot`,
tool package `Sc2Depot.Cli`, and CLI command `sc2depot`. The canonical source
repository is [ipax77/Sc2Depot.NET](https://github.com/ipax77/Sc2Depot.NET).
Shared build settings supply the repository URL, Git repository type, and package
project URL. Before publishing a package, confirm the registry owner, review the
candidate and hosted CI results, choose the publication channel, then obtain the
separate publication decision. CI does not publish packages automatically.

## Public API and documentation review

Reviewed the public surface and documented contracts for the initial preview:

| Surface | Review result |
| --- | --- |
| `GameSummaryParser`, `GameSummaryParseOptions` | Both byte/stream overloads share limits; ownership, argument errors, malformed-data errors, synchronous I/O and lenient/strict policy documented |
| `GameSummary`, map/player/toon/instance/reference models | Nullable absence and raw clocks/IDs preserved; no identity joins or slot compaction; model construction remains internal |
| `SummaryValue`, FourCC, enum/variant/field records | Complete raw access retained; collections are read-only; memory belongs to the result and must not be mutated through low-level APIs; repeated raw access allocates wrappers |
| Statistic definitions/instances/series/samples and keys | Complete namespace/ID matching, duplicate definitions/instances, all sample positions and unknowns retained |
| `SummaryLocalization`, locale/file/result models, `S2mlStringTable` | Caller-controlled resolution, no hidden I/O/cache, explicit provenance/fallback, bounded XML, single entity decoding and caller-owned streams documented |
| Groups, graph selections, build orders | Optional view construction; no recursive group expansion; raw/source and ordered lists distinct; interpretation and evidence limits documented |
| Assembly surface and dependencies | Public types are confined to `Sc2Depot`; schema/decoder/container implementation stays internal; no third-party runtime NuGet dependencies |

No signature or runtime behavior changes were needed for this review. The
expanded real observer fixture checks zero-payload Null choices and original
slots through both public entry points. It also checks all 128 historical build
events and their original sample positions: the pinned semantic reference drops
32 events when it overwrites a repeated statistic instance, while the complete
schema tree, independent wire decoder, and library preserve both instances.
The packed consumer compiles as an
ordinary assembly without access to internals and exercises the shipped APIs.
The package includes XML API documentation and the detailed API/support contracts.

## Performance review

The retained full tree deliberately prioritizes fidelity. Existing measurements
show about 19.53–19.55 MiB cumulative managed allocations per Direct Strike parse,
19.88–19.90 MiB with richer views, and about 23,987.93 KiB for the real co-op parse
plus views. Constructing only the co-op views measured 792.13 KiB / 512.5 µs.
These are allocation totals per operation, not retained size or process peak RAM.

ShortRun timing variation, including large variation in unchanged controls,
prevents useful regression thresholds or throughput guarantees. The current
costs are documented for the preview; callers should bound input and concurrency,
retain views they reuse, and measure their own workload. Input/node budgets do
not promise a fixed process-memory ceiling. Before promising production throughput
or stable performance thresholds, use longer controlled runs across representative
workloads. No parser path changed in S09, so existing benchmarks remain the review
baseline; the packed-consumer smoke check is correctness validation, not a timing
measurement. See `BENCHMARKS.md` for exact runs and limitations.

## Package and legal-content checks

The generated `.nuspec` must identify `Sc2Depot` / `0.1.0-preview.1` /
`ipax77`, declare SPDX `MIT`, point to the packaged README, and declare no runtime
package dependencies. The archive allowlist includes the net10.0 DLL and XML
documentation, README, project license, runtime notices, unchanged schema license,
and reviewed documentation. Game-data fixtures, Python scripts, test/benchmark
binaries, and executable build hooks are excluded.

The package smoke check compares project/schema license and runtime notice bytes
with their repository originals. Its consumer verifies both embedded schema and
embedded license against SHA-256s of the pinned source files. The repository's
broader third-party notice additionally records development-only sources and
fixture provenance. The package does not relicense third-party game data.

## Reproducible validation

From the repository root, with the selected SDK and restored development packages:

```powershell
dotnet restore Sc2Depot.NET.slnx
dotnet build Sc2Depot.NET.slnx -c Release --no-restore
dotnet format Sc2Depot.NET.slnx --verify-no-changes --no-restore
dotnet test Sc2Depot.NET.slnx -c Release --no-build
pwsh -NoProfile -File tools/package-smoke/verify.ps1
python -B tools/reference/run.py
python -B tools/reference/verify_views.py
python -B tools/reference/verify_release_fixture.py
```

The smoke script packs the validated Release build into a fresh ignored directory
under `artifacts/package-smoke`, verifies the archive, and copies a standalone
consumer project there. A fresh package cache and explicit local-only NuGet
configuration ensure restore uses the package just built; the cached `.nupkg`
hash is checked against it. The consumer has exactly one PackageReference and no
ProjectReference, builds with the shared quality baseline, and runs all seven
real summaries, localization/build views, real observers, stream ownership, and
malformed-input behavior. Python reference validation is separate from the .NET
and package-consumer checks. CI runs the .NET tests and package checks; Python
reference verification is a manual development/release check. Package publishing
is deliberately not a CI action.

## Local validation result — 3 December 2026

Windows, .NET SDK 10.0.403, Python 3.13.2:

- Release solution build: zero warnings or errors; formatting verification passed.
- MSTest: 226 passed, zero failed or skipped, including both public input paths
  for the new historical observer/repeated-instance fixture.
- Original Python reference: four self-tests and all 11 preserved outputs passed.
  Localization, independent co-op verification, and the historical fixture's
  full roundtrips and independent sample checks also passed without regeneration.
- Package metadata/content/license checks passed. Fresh local-only restore and
  consumer build passed with zero warnings/errors; the consumer ran all seven
  summaries, including 128 co-op and 128 historical build events.

S09's local readiness gates are complete. Windows/Linux hosted CI is configured
but has not been observed in this checkout. No registry publication was performed.
