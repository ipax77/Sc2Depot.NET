# Sc2Depot.NET roadmap

A trackable sequence of implementation slices for a clean, standalone .NET 10
library. This is a delivery checklist, not a full specification. Keep format
details in [FORMAT.md](FORMAT.md), boundaries in [SCOPE.md](SCOPE.md),
and unresolved design questions in [OPEN_QUESTIONS.md](OPEN_QUESTIONS.md).

## Tracking

Work in dependency order. Keep slice IDs stable; mark a checkbox complete only
when its completion criteria and the shared quality gates pass. Use each evidence
line for PR/commit links and validation results. Record work in progress or blockers
there without checking the box. Resolve detailed design questions in the relevant
slice rather than expanding this document into a specification.

## Quality gates

- Target .NET 10 with nullable reference types enabled. Centralize build settings
  so the library, tests, and benchmarks use the same quality baseline.
- Set `TreatWarningsAsErrors=true`, `CodeAnalysisTreatWarningsAsErrors=true`,
  `EnableNETAnalyzers=true`, `RunAnalyzersDuringBuild=true`, `AnalysisLevel=10.0`,
  `AnalysisMode=All`, and `EnforceCodeStyleInBuild=true`.
- Configure build-enforced style rules in `.editorconfig`. Allow only narrowly
  scoped, documented analyzer exceptions; no blanket warning suppression or
  analyzer-warning opt-out.
- Use MSTest for unit, fixture, and integration tests. Require relevant tests and
  a clean Release build for every implementation slice.
- Use a separate BenchmarkDotNet project to measure execution time and
  allocations. Compare established benchmarks when changing parsing paths;
  introduce numeric regression thresholds only after measurements are repeatable.
  Keep generated reports under ignored build artifacts.
- Update public API documentation and slice evidence with the implementation.
  Keep the runtime library offline and independent of Python, dsstats, network
  access, credentials, and an installed StarCraft II client.

## Implementation slices

- [x] **S00 — Research and reference baseline**
  - Outcome: preserve real inputs, pinned reference tooling, and expected output.
  - Done when: five fixtures have provenance and structural baselines, with exact
    input consumption and Python roundtrips recorded.
  - Evidence: [fixtures](../samples/README.md), [reference tooling](../tools/reference/README.md),
    and [validation manifest](../samples/reference/manifest.json).

- [x] **S01 — Engineering foundation**
  - Outcome: add the library, MSTest, and BenchmarkDotNet projects to the solution.
  - Done when: shared build settings and formatting rules enforce the quality
    gates; CI restores/builds/tests the solution and verifies formatting; MSTest
    discovery is verified and the benchmark runner is wired up.
  - Evidence: [shared settings](../Directory.Build.props), [style rules](../.editorconfig),
    [CI workflow](../.github/workflows/ci.yml), and [developer commands](../CONTRIBUTING.md#build-and-validate).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: restore passed;
    Release build passed with zero warnings/errors; formatting verification passed;
    MSTest discovered and passed one foundation test; BenchmarkDotNet Dry job built
    and executed one benchmark with allocation reporting. CI is configured for
    Windows/Linux; a hosted run has not yet been observed. The smoke workload is
    runner validation, not a parser performance baseline.

- [x] **S02 — Fixture verification harness**
  - Outcome: load checked-in inputs and structural expectations from MSTest.
  - Done when: fixture integrity and baseline loading are checked offline without
    regenerating expected files or requiring Python for the .NET tests; the
    existing Python baseline verification remains a separate reference check.
  - Evidence: [MSTest harness](../tests/Sc2Depot.Tests/FixtureVerificationTests.cs),
    [fixture loader](../tests/Sc2Depot.Tests/Fixtures/FixtureFiles.cs), and
    [usage and boundaries](../samples/README.md#net-fixture-verification).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: Release build
    passed with zero warnings/errors; formatting verification passed; all 12 tests
    passed (11 fixture cases plus the foundation test), including from another
    working directory. Temporary build-output corruption of an input/baseline
    and removal of a baseline each produced the expected failure; restored copies
    passed. The separate Python 3.13.2 check passed four upstream self-tests and
    verified all 11 reference outputs without updating expectations. CI now runs
    that check in an independent job; a hosted run has not yet been observed.
    Implementation commit: `a6071ae`.

- [x] **S03 — ZpmC container reader**
  - Outcome: validate headers and inflate bounded payloads.
  - Done when: all five fixtures load; malformed headers, truncation, corrupt
    compression, size mismatches, and resource limits have MSTest coverage.
    Add the first meaningful container benchmarks.
  - Evidence: [reader](../src/Sc2Depot/Containers/ZpmcContainerReader.cs),
    [contract](FORMAT.md#container-reader-contract-s03),
    [tests](../tests/Sc2Depot.Tests/ZpmcContainerReaderTests.cs), and
    [initial benchmark measurements](BENCHMARKS.md).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: Release build
    passed with zero warnings/errors; formatting verification passed; all 51
    MSTest cases passed. All five inflated fixture hashes match independently
    recorded Python zlib results. BenchmarkDotNet ShortRun completed for all five
    fixtures (means 172.6–215.6 µs, managed allocations 188.54–188.89 KiB); results
    are preliminary, without regression thresholds. CI exercises the container
    benchmarks as Dry jobs; a hosted run has not yet been observed.
    Implementation commit: `4e581c6`.

- [x] **S04 — Schema-driven BSN decoder**
  - Outcome: use the pinned schema to decode values, defaults, choices, and
    unknown fields, keeping schema strictness separate from resource limits.
  - Done when: synthetic tests cover integer encoding, byte order, absent fields,
    zero-payload Null choices, unknown fields, invalid tags, and decoder limits.
  - Evidence: [decoder and schema loader](../src/Sc2Depot/Bsn),
    [contract and default-value limitations](BSN_DECODER.md),
    [synthetic tests](../tests/Sc2Depot.Tests/BsnDecoderTests.cs), and
    [schema tests](../tests/Sc2Depot.Tests/BsnSchemaTests.cs).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: Release build
    passed with zero warnings/errors; formatting verification passed; all 121
    MSTest cases passed. Python 3.13.2 separately passed its four self-tests and
    verified all 11 preserved outputs. Both pinned catalogs and the schema license
    are embedded; no runtime package was added. The schema provides no client
    defaults: absent fields remain explicit, with support for supplied typed
    defaults. Complete structural comparison and decoder benchmarks remain S05.
    Implementation commit: `5e2fc50`.

- [x] **S05 — Complete structural decoding**
  - Outcome: decode the complete S2GS root sequence before interpreting it.
  - Done when: all five fixtures match structural reference data, root boundaries,
    and exact input consumption (currently 15 roots per fixture). Record full
    decoding time and allocation baselines.
  - Evidence: [sequence reader](../src/Sc2Depot/Bsn/S2gsStructuralReader.cs),
    [structural tests](../tests/Sc2Depot.Tests/S2gsStructuralReaderTests.cs),
    [contract](BSN_DECODER.md#complete-s2gs-sequence-s05), and
    [decoding measurements](BENCHMARKS.md#s05-initial-structural-measurement--3-december-2026).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: Release build
    passed with zero warnings/errors; formatting verification passed; all 140
    MSTest cases passed. All five complete trees match the unchanged structural
    references, all 15 root types/spans per fixture, and exact input consumption.
    Sequence tests cover missing/truncated roots, invalid suffixes, variable root
    counts, cumulative limits, and optional schema bounds. BenchmarkDotNet ShortRun
    completed ten structural measurements and five container comparisons:
    payload decoding means 17.02–17.73 ms / 17.80–17.82 MiB; inflation plus decoding
    17.16–17.83 ms / 17.98–18.00 MiB. These are preliminary warm-schema managed
    allocation/time baselines; container allocations are unchanged. The existing
    CI wildcard includes the new benchmarks; a hosted run has not yet been observed.
    Implementation commit: `cca3944`.

- [x] **S06 — Typed summary models**
  - Outcome: expose map, player, and result data through byte/stream parsing
    entry points.
  - Done when: tests preserve original player slots, raw clocks, and unknown
    values, including empty/computer/observer cases; parsing failures and stream
    ownership are documented.
  - Evidence: [public parser](../src/Sc2Depot/GameSummaryParser.cs),
    [typed models](../src/Sc2Depot/GameSummary.cs),
    [lossless raw views](../src/Sc2Depot/SummaryValue.cs),
    [API and ownership contract](TYPED_SUMMARIES.md),
    [model tests](../tests/Sc2Depot.Tests/GameSummaryTests.cs), and
    [input/stream tests](../tests/Sc2Depot.Tests/GameSummaryParserTests.cs).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: Release build
    passed with zero warnings/errors; formatting verification passed; all 177
    MSTest cases passed. All five fixtures' typed fields match preserved structural
    data through the byte/stream API; synthetic cases retain empty/computer/Watcher
    slots, unknown variants/enums/fields, raw clocks, unsigned extremes, and absent
    fields. Tests cover non-seekable short reads, current position, source ownership
    on success/failure, input independence, malformed data, and every public limit.
    Fifteen BenchmarkDotNet ShortRun measurements completed; typed parsing means
    17.24–17.83 ms / 18.00–18.02 MiB. Structural allocation baselines are unchanged
    at reported precision; timings remain preliminary. See [measurements](BENCHMARKS.md).
    The existing CI wildcard includes the new cases; a hosted run has not yet been observed.
    Implementation commit: `47af56d`.

- [x] **S07 — Statistics**
  - Outcome: associate statistic definitions and samples by `(namespace, id)`.
  - Done when: tests show that custom statistics, unknown definitions, raw values,
    original player-slot associations, and every time-series sample are retained.
  - Evidence: [statistics models/index](../src/Sc2Depot/SummaryStatistics.cs),
    [contract](STATISTICS.md), [tests](../tests/Sc2Depot.Tests/SummaryStatisticsTests.cs),
    and [benchmark comparison](BENCHMARKS.md).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: Release build
    passed with zero warnings/errors; formatting verification passed; all 186
    MSTest cases passed. Each fixture's 643 definitions, 107 instances, and 1,380
    samples match unchanged structural references, including 158 custom-namespace
    definitions and two instance keys without definitions. Synthetic cases cover
    namespace collisions, duplicate definitions/repeated instances, partial handles,
    genuine zero keys, missing data, empty/out-of-range slots, independent player-list
    positions, raw numeric extremes, repeated/decreasing clocks, and unknown fields.
    All 15 ShortRun benchmarks completed: typed parsing with statistics measured
    19.36–19.96 ms / 19.27–19.38 MiB; structural allocations remain unchanged at
    reported precision. Measurements remain preliminary. Existing CI exercises
    the updated parser; a hosted run has not yet been observed.

- [x] **S08 — Localization and richer views**
  - Outcome: support caller-supplied S2ML localization, score groups, graphs, and
    build orders.
  - Done when: missing locales/handles retain indices and unresolved references;
    additional verified localization and semantic fixtures support the exposed
    interpretations, including real build-order events checked through an
    independent implementation rather than synthetic reference agreement alone.
  - Evidence: implementation and validation complete in
    [localization](../src/Sc2Depot/SummaryLocalization.cs),
    [bounded S2ML loading](../src/Sc2Depot/S2mlStringTable.cs),
    [richer views](../src/Sc2Depot/SummaryStatisticViews.cs), and the
    [API/evidence contract](LOCALIZATION_AND_VIEWS.md).
    Four [real S2ML fixtures](../samples/localization/README.md) are hash-verified
    against original handles; every string agrees with an independent XML parser
    and pinned Python. [Additional semantic expectations](../samples/views/README.md)
    cover localized real score/graphs and synthetic build-order conversion/sorting.
    All five fixtures retain every locale/file slot and parent relationship.
    Local Windows validation on 3 December 2026 with SDK 10.0.403: Release build
    passed with zero warnings/errors; formatting verification passed; all 223
    MSTest cases passed. Original Python self-tests and all 11 baselines remain
    unchanged and pass; the new offline S08 verifier also passes and is in CI.
    All 20 ShortRun benchmarks completed: typed parsing allocated 19.53–19.55 MiB;
    parsing plus richer views allocated 19.88–19.90 MiB. Structural allocations
    are unchanged at reported precision; timings showed substantial variation
    and do not establish a performance improvement. See [measurements](BENCHMARKS.md).
    **Real build-order gate passed:** the unchanged public sc2reader
    [Oblivion Express co-op fixture](../samples/build-order/README.md) has 17 roots
    and 128 build events. All events, raw source positions, labels, supply/caps,
    Q12 whole-game clocks, and sequence ordering agree with sc2reader's separately
    pinned schema-free decoder and original semantic method. Four additional
    S2ML files are hash-verified. Both byte/stream APIs match the preserved evidence.
    No runtime parsing change or dependency was needed. This is independent
    implementation validation of one real 2019 co-op game, not replay/screen
    reconstruction or a general historical compatibility guarantee.
    Both new real-fixture ShortRun cases completed: view construction measured
    512.5 µs / 792.13 KiB; full parsing plus views measured 38.07 ms / 23,987.93 KiB.
    These are preliminary measurements; CI's existing wildcard includes the new cases.
    A hosted CI run has not yet been observed.

- [x] **S09 — Release readiness**
  - Outcome: prepare a documented, validated library package.
  - Done when: public API and documentation are reviewed; fixture coverage is
    expanded and supported cases documented; performance is reviewed; package
    identity, ownership, and release policy are agreed; [MIT license](../LICENSE)
    metadata and third-party notices are verified; a packed-library consumer smoke
    test passes.
  - Evidence: [release/API/performance review and agreed policy](RELEASE_READINESS.md),
    [support matrix](SUPPORTED_CASES.md),
    [package metadata](../src/Sc2Depot/Sc2Depot.csproj),
    [runtime notices](PACKAGE_NOTICES.md),
    [packed-consumer verification](../tools/package-smoke/verify.ps1), and
    [expanded historical melee/observer fixture](../samples/release-readiness/README.md).
    Maintainer-approved identity: `Sc2Depot`, `ipax77`, `0.1.0-preview.1`;
    publication requires a separate manual decision. Local Windows validation on
    3 December 2026 with SDK 10.0.403: Release build passed with zero warnings/errors;
    formatting verification and all 226 MSTest cases passed. Python 3.13.2 passed
    all original self-tests/baselines, localization/co-op checks, and the new
    historical full-tree/roundtrip/independent-wire check. The real 2012 fixture
    adds six zero-payload Watcher roles and all 128 build events at original slots
    10/11; repeated instances remain intact despite the pinned semantic view
    dropping 32 events. No runtime parsing change was required. Package metadata,
    allowlisted contents, license bytes, and embedded schema/license hashes pass.
    A fresh local-feed/cache restore builds and runs an ordinary PackageReference
    consumer over all seven summaries without project references or Python.
    Existing performance measurements were reviewed; no new throughput promise
    or regression threshold is made. CI includes package verification on
    Windows/Linux and the new Python check; hosted results are still unobserved.
    At that review, registry ownership and canonical repository metadata remained
    publication prerequisites. The repository metadata is now set as described below;
    no package has been published.

- [x] **S10 — Map-header fixture corpus and reference evidence**
  - Outcome: preserve four real S2MH files before designing a public reader.
  - Done when: unchanged inputs have complete provenance, hashes, full structural
    baselines, exact single-root consumption and both reference roundtrips;
    offline MSTest integrity checks, Release build and formatting verification pass.
  - Evidence: [corpus and limits](../samples/map-headers/README.md),
    [offline reference verifier](../tools/reference/verify_map_headers.py), and
    [fixture-integrity tests](../tests/Sc2Depot.Tests/MapHeaderFixtureVerificationTests.cs).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: Release build
    passed with zero warnings/errors; formatting verification and all 247 MSTest
    cases passed, including nine new fixture-integrity cases. Python 3.13.2
    verified all four single-root payloads and both byte-exact roundtrips; all
    existing reference checks passed without baseline changes. Isolated artifact
    copies with altered binary bytes, altered structural JSON, and a missing
    input were each rejected by the new verifier; restored copies passed.
    Local documentation links resolve. This slice adds no public S2MH reader or
    CLI support, changes no runtime parsing path, and makes no performance claim.

- [x] **S11 — Public plain-BSN map-header decoder**
  - Outcome: offline byte/stream S2MH parsing with typed metadata and complete raw access.
  - Done when: all four unchanged S10 reference trees match through both public
    overloads; resource limits, malformed/trailing data, raw fidelity, localization
    tables and stream ownership pass tests; Release/format/package checks and
    benchmark comparisons pass with evidence recorded.
  - Evidence: [API contract](MAP_HEADERS.md),
    [tests](../tests/Sc2Depot.Tests/MapHeaderParserTests.cs), and
    [measurements](BENCHMARKS.md#s11-map-header-decoding--3-december-2026).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: restore and
    Release build passed with zero warnings/errors; formatting verification and
    all 279 MSTest cases passed, including 32 new decoder cases. Every node and
    span in all four real headers matches the unchanged Python reference through
    both public overloads. The separate Python fixture/roundtrip check passed.
    Isolated library-package consumption passed for all seven summaries and four
    headers; installed-CLI package checks passed. Eight BenchmarkDotNet ShortRun
    comparisons completed with owned/borrowed time and allocation results recorded.
    Local documentation links resolve. Shared BSN and S2GS parsing behavior and
    preserved baselines are unchanged. This is unreleased source support; the CLI
    remains S2GS-only, package versions are unchanged, and nothing was published.

- [x] **S12 — CLI map-header export and format selection**
  - Outcome: export S2GS and plain-BSN S2MH using case-insensitive filename
    extensions, with an explicit format option for stdin and renamed files.
  - Done when: all four headers export through the CLI with typed metadata and
    optional complete raw roots; format/error/stream behavior and existing S2GS
    output pass tests; Release, formatting and both package checks pass.
  - Evidence: [CLI contract](CLI.md),
    [tests](../tests/Sc2Depot.Tests/MapHeaderCliTests.cs), and
    [installed-tool checks](../tools/cli-smoke/verify.ps1).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: restore and
    Release build passed with zero warnings/errors; formatting verification and
    all 307 MSTest cases passed, including 28 new CLI cases. Both local package
    checks passed. The installed CLI exported all seven summaries and four map
    headers, verified binary stdin/raw-header hash identity, case-insensitive
    extension selection, explicit overrides and error exit codes. Documentation
    links resolve. S2GS JSON conventions, runtime parsers, and fixture baselines
    are unchanged; no parsing benchmark or performance claim was added. Package
    versions remain unchanged and no packages were published.

- [x] **S13 — Public plain-BSN map-information decoder**
  - Outcome: offline byte/stream S2MI parsing with typed metadata, complete raw
    access and explicit preservation of legacy single-byte suffixes.
  - Done when: preserved real fixtures match pinned structural references through
    both public overloads; resource limits, raw fidelity, malformed/trailing data
    and stream ownership pass tests; Release/format/package checks and benchmark
    comparisons pass with evidence recorded.
  - Evidence: [API contract](MAP_INFO.md), [fixtures](../samples/map-info/README.md),
    [tests](../tests/Sc2Depot.Tests/MapInfoParserTests.cs),
    [reference verification](../tools/reference/verify_map_info.py), and
    [measurements](BENCHMARKS.md#s13-map-information-decoding--3-december-2026).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: Release build
    passed with zero warnings/errors; formatting verification and all 339 MSTest
    cases passed, including 32 new S2MI cases. Four unchanged cache files have
    acquisition provenance and new pinned baselines; every decoded node matches
    through both input overloads. Python 3.13.2 verified all existing reference
    checks and both new roundtrips with the original suffix retained. Isolated
    package consumption passed for seven summaries, four headers and four map
    information files; installed-CLI checks passed. All 16 ShortRun measurements
    completed; existing S2MH allocation figures are unchanged at reported precision,
    while concurrent validation and wide timing intervals preclude speed claims.
    Shared decoder behavior and existing baselines are unchanged. S2MI is library-only,
    unreleased source support; versions are unchanged and nothing was published.

- [x] **S14 — CLI map-information export**
  - Outcome: export S2MI through extension selection or `--format s2mi`, with
    typed metadata, optional complete raw data and explicit legacy-suffix handling.
  - Done when: all four preserved S2MI files export through file/stdin paths;
    raw bytes, suffixes, numeric precision, strict mode and error behavior pass
    tests; existing S2GS/S2MH exports, Release/format and both package checks pass.
  - Evidence: [CLI contract](CLI.md),
    [tests](../tests/Sc2Depot.Tests/MapInfoCliTests.cs), and
    [installed-tool checks](../tools/cli-smoke/verify.ps1).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: restore and
    Release build passed with zero warnings/errors; formatting verification and
    all 367 MSTest cases passed, including 28 new CLI cases. Both package checks
    passed. The installed CLI exported seven summaries, four map headers and four
    map-information files, checking binary stdin, original input hashes, raw-root
    plus suffix reconstruction, case-insensitive extensions, explicit overrides
    and failure exit/stream behavior. `--allow-legacy-trailing-byte` is S2MI-only
    and independent of `--strict`; default parsing still rejects suffixes.
    Runtime parsers and preserved baselines are unchanged; this adds no parsing
    benchmark or performance claim. Package versions are unchanged; nothing was published.

- [x] **S15 — Matchmaker-header decoding and CLI export**
  - Outcome: offline byte/stream plain-BSN S2QH decoding with typed queue metadata,
    complete raw access and extension/explicit-format CLI JSON export.
  - Done when: preserved real fixtures match pinned full-tree references through
    both overloads; resource limits, raw fidelity, malformed/trailing data, stream
    ownership and CLI contracts pass; Release/format/package checks and benchmark
    comparisons pass with evidence recorded.
  - Evidence: [API contract](MATCHMAKER_HEADERS.md),
    [fixtures](../samples/matchmaker-headers/README.md),
    [parser tests](../tests/Sc2Depot.Tests/MatchmakerHeaderParserTests.cs),
    [CLI tests](../tests/Sc2Depot.Tests/MatchmakerHeaderCliTests.cs), and
    [reference verifier](../tools/reference/verify_matchmaker_headers.py).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: restore and
    Release build passed with zero warnings/errors; formatting verification and
    all 428 MSTest cases passed, including 61 new S2QH cases. Four unchanged cache
    fixtures match every pinned reference node through both public overloads;
    the separate Python check verifies exact consumption and both byte-exact
    roundtrips. All existing Python reference checks pass without baseline changes.
    Both package checks passed, including isolated library consumption and installed
    CLI file/stdin exports for all four headers. All 16 ShortRun benchmark cases
    and four focused repeat cases completed; [measurements and limitations](BENCHMARKS.md#s15-matchmaker-header-decoding--3-december-2026)
    record an unreproduced S2MH allocation difference without a performance claim.
    Documentation links resolve, fixture binaries are Git-marked binary and new
    structural JSON uses LF. Shared parsing behavior and existing baselines are
    unchanged. S2QL handles remain unresolved; this is structural evidence, not
    independent semantic validation. Package versions are unchanged; nothing was published.

- [x] **S16 — S2QL localization and matchmaker string resolution**
  - Outcome: bounded offline S2QL XML decoding, explicit library resolution of
    queue names/short names/descriptions, and opt-in CLI export from local files.
  - Done when: preserved real files match original header handles and independent
    XML expectations; missing references, locale fallback, malformed XML, resource
    limits and stream ownership pass tests; CLI integrity/error contracts,
    Release/format/package checks and parsing benchmark comparison pass.
  - Evidence: [API contract](MATCHMAKER_HEADERS.md#s2ql-string-tables-and-resolution-s16),
    [eight real tables](../samples/matchmaker-localization/README.md),
    [library tests](../tests/Sc2Depot.Tests/MatchmakerLocalizationTests.cs),
    [XML boundary tests](../tests/Sc2Depot.Tests/S2qlStringTableTests.cs),
    [CLI tests](../tests/Sc2Depot.Tests/MatchmakerLocalizationCliTests.cs), and
    [reference verification](../tools/reference/verify_matchmaker_localization.py).
    Local Windows validation on 3 December 2026 with SDK 10.0.403: restore and
    Release build passed with zero warnings/errors; formatting verification and
    all 490 MSTest cases passed, including 62 new cases. Eight unchanged cache
    files cover deDE/enUS for all four S15 headers; hashes, original slots and all
    strings match preserved expectations, ElementTree and pinned text decoding.
    All existing Python reference checks pass without baseline changes.
    Both package checks passed, including isolated library consumption and installed
    CLI resolution, raw/stdin preservation, missing files and hash mismatch errors.
    S2ML and S2QL ShortRun benchmarks completed; S2ML allocations are unchanged
    at reported precision and timing intervals overlap. See [measurements](BENCHMARKS.md#s16-localization-decoding--3-december-2026).
    S2ML's XML dialect and resolver restriction are preserved; S2QL supports the
    evidenced lowercase dialect. No rendered-UI or general-dialect claim is made.
    Existing fixtures/baselines and BSN parsing behavior are unchanged. Package
    versions remain unchanged and no packages were published.

- [x] **S17 — Stable 1.0 preparation**
  - Outcome: prepare both 1.0.0 packages with an explicit compatibility promise,
    API/JSON safeguards and reviewed user/release documentation; do not publish.
  - Done when: nullable public API inventory and complete JSON contract checks
    pass; versions, package checks and documentation agree; Release build,
    formatting, full MSTest suite, both package checks, separate Python reference
    verification and benchmark runner smoke pass, with evidence recorded.
  - Evidence: [1.x policy](COMPATIBILITY.md), [release notes/status](RELEASE_READINESS.md),
    [API inventory](../src/Sc2Depot/PublicAPI.Shipped.txt),
    [JSON tests](../tests/Sc2Depot.Tests/JsonContractTests.cs), and
    [snapshot provenance](../tests/Sc2Depot.Tests/Contracts/README.md).
    Local Windows validation on 3 December 2026 with SDK 10.0.403 and Python
    3.13.2: Release build passed with zero warnings/errors; formatting and all
    522 MSTest cases passed, including 32 new JSON cases over 16 reviewed snapshots.
    Both isolated package checks passed at version 1.0.0, including all seven
    summaries, four each of S2MH/S2MI/S2QH and eight S2QL tables. All seven Python
    reference commands passed without fixture or baseline changes. The benchmark
    runner Dry smoke passed; parsing paths are unchanged and no new performance
    claim is made. Negative probes confirmed API removal (RS0017) and JSON format
    drift are rejected; original files were restored. Documentation links resolve.
    The private API analyzer is excluded from runtime packages. This completes
    local preparation only: final-candidate Windows/Linux hosted CI, registry
    access/version availability and the separate publication decision remain
    publication gates. No package or release was published.

- [x] **S18 — Generic S2GS lobby attributes**
  - Expose [lobby attributes](TYPED_SUMMARIES.md#lobby-attributes) on first
    access. Preserve definitions and working-set instances in wire order, link
    unique handles and resolve game and slot selections against local tables.
    Keep unresolved choices, codes, flags and label references available.
  - Lobby definitions and selections match all seven frozen structural references.
    Synthetic tests cover special and reordered scopes, unknown variants, missing
    fields, repeated handles and invalid indices. A real S2ML table resolves
    both an attribute and its selected option.
  - A separate local regression check read 60,670 hash-verified Direct Strike
    summaries. It matched 364,020 human participant records by region, realm
    and toon ID against a prior raw-field export. Scope, code and normalized
    enUS label agreed for every choice (118,878 named, 166,962 Select and
    78,180 Random). The caller used attribute ID 3 in namespaces 172033 and
    246347. This comparison checks extraction consistency. It cannot establish
    the final in-game commander. Private inputs stay outside the repository.
  - Release build and formatting passed with all 534 tests, including 12 new
    cases and unchanged JSON snapshots. The isolated package and installed CLI
    checks passed. [ShortRun measurements](BENCHMARKS.md#s18-lobby-attributes)
    compare parsing before and after the change and with the view requested.

## Project rename — 3 December 2026

Renamed the solution to `Sc2Depot.NET.slnx`, the library/package namespace to
`Sc2Depot`, and the CLI package/command to `Sc2Depot.Cli` / `sc2depot`. Project
references, embedded resource names, CI, package consumers, and documentation
use the new names. Both packages carry the canonical GitHub repository metadata.

Local validation: Release build passed with zero warnings/errors; formatting
verification and all 238 MSTest cases passed. The isolated library-consumer and
installed-CLI checks passed, including repository URLs, renamed assemblies,
embedded resources, and all seven real summaries. The BenchmarkDotNet runner
completed a Dry smoke job. Parser logic, fixtures, and pinned reference sources
are unchanged; the rename adds no new format support or performance claim.

## Boundaries and later work

Automatic CI runs the .NET build, tests, package checks, and benchmark smoke jobs
on Windows and Linux. Python reference verification is now manual; see
[contributor commands](../CONTRIBUTING.md#reference-validation). Earlier slice
entries record the CI configuration used at those milestones.

The library/package namespace is now `Sc2Depot`, with canonical repository
[ipax77/Sc2Depot.NET](https://github.com/ipax77/Sc2Depot.NET). S15 source builds add plain-BSN `.s2qh` matchmaker-header parsing and CLI export;
S16 adds caller-supplied S2QL localization decoding and opt-in queue-string
resolution in the library and CLI. S11 and S13 source builds add
plain-BSN `.s2mh` and `.s2mi` parsing;
published preview support remains S2GS and S2ML
as described in the [scope](SCOPE.md#format-scope).

Structural reference agreement is required; matching the Python semantic views
alone does not establish correct units, labels, or Direct Strike commander data.
One historical co-op fixture and one historical melee/observer fixture are covered;
broader co-op/melee/historical-build coverage is still missing. Use
synthetic cases for parser edge conditions while collecting broader evidence.

API signatures and detailed compatibility policies belong to their implementation
slices. CLI/JSON export is available in the [separate tool](CLI.md).
Network/cache adapters, C# encoding/roundtripping,
and dsstats integration remain later backlog items. Full replay reconstruction
and rating/database work are outside the initial library scope.
