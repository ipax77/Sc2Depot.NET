# 1.1 support and evidence

This matrix defines the scope of `Sc2Depot` 1.1.0 for .NET 10.
See [publication status](RELEASE_READINESS.md) and [1.x compatibility](COMPATIBILITY.md).
It is a tested compatibility statement, not universal support for every SC2
summary, build, game mode, locale, or operating system.

| Area | Real evidence | Additional validation / limits |
| --- | --- | --- |
| Container and complete BSN tree | Seven original files: five 2026 Direct Strike, one 2019 co-op, one 2012 WoL-era summary | Every root/value and exact consumption compared with pinned schema output; truncation, corrupt compression, size/resource limits and unknown fields have synthetic tests |
| Root sequence | Real files with 9, 15, and 17 roots | Three required roots followed by instance roots to EOF; no fixed root count assumption |
| Map/player/result models | All seven raw trees; loss/win participants, empty slots, six real Watcher roles | Computer and unknown choice/enum cases also tested synthetically; original summary and result-player lists are separate |
| [Lobby attributes](TYPED_SUMMARIES.md#lobby-attributes) | Definitions and selections checked against seven structural references, plus a Direct Strike S2ML label check | Reordered scopes, ambiguous handles and invalid indices have synthetic coverage. Recorded choices alone cannot establish the commander played. |
| Statistics | All original definitions, instances, slots and samples | Namespace/ID association, duplicates, partial handles, numeric extremes and nonmonotonic clocks have synthetic tests |
| Localization | Eight hash-verified English/German S2ML files from two summaries | All original locale slots retained; missing IDs/locales/files, malformed/zero handles, XML bounds and forbidden DTD cases tested; caller controls I/O, hash verification and fallback |
| Score groups / graphs | Localized Direct Strike score/graphs against pinned reference | No inferred labels, units or duplicate-row aliases; cycles/duplicates remain direct relationships |
| Build orders | 128 real co-op events independently checked with sc2reader; 128 historical events checked against the full schema tree and independent wire decoder | All slots, raw samples, packed pairs, Q12 shifts and sequence ordering checked; repeated historical instances retained despite the semantic reference dropping 32 events; co-op labels resolved; wider caps/negative times/ties are synthetic only |
| Streams and ownership | Public bytes/stream APIs exercised with fixtures | Short/nonseekable reads, current position, failure ownership and malformed input tested; synchronous reads can block on caller I/O |
| Packaging | Fresh local-feed restore and ordinary consumer with all seven files | No project reference, Python, game installation, service access or runtime NuGet dependencies; exact package inventory and embedded resources checked |

The newly preserved 2012 file has six Watcher roles at slots 2, 8, 9, 12, 13,
and 14, and participant events at slots 10 and 11. It is the upstream sc2reader
`test_s2gs/s2gs1.s2gs` WoL test fixture, not a synthetic observer example. Its
historical unknown map-link field is preserved. Its localization files were not
collected, so no localized map/unit label claim is made for that file.

## S2MH map headers (S11, added in 1.0)

`MapHeaderParser` decodes plain-BSN map headers using the pinned `Battlenet`
catalog. All four unchanged S10 fixtures match their complete preserved Python
trees through byte and stream entry points, including exact spans and consumption.
They cover two small mods, multiple variants/locales, and a 2,728-entry result
definition list. Synthetic cases check missing/unknown values, duplicate entries,
separate locale tables, malformed/zero handles, text validity, resource budgets,
trailing/truncated input and stream ownership. Package-consumer checks exercise
all four headers. See [the API contract](MAP_HEADERS.md).

This is structural reference agreement, not independent semantic validation or
universal map-header compatibility. ZpmC-wrapped S2MH is unsupported. S12
adds CLI export with extension selection and an explicit format option;
all four headers have ordinary/raw JSON tests and installed-tool checks. The
published `0.1.0-preview.1` packages do not contain these S2MH features.

## BSN schema compatibility

The S2GS decoder always uses embedded `Battlenet_Client` build-96921 schema data.
The S2MH reader explicitly uses `Battlenet` from the same bundle.
This remains the current policy; automatic build detection and multiple-schema
selection are not implemented.

The known S2GS format and pinned schema expose no game-build identifier equivalent
to a replay's `m_build` or `m_baseBuild`. The ZpmC header's version (currently zero)
identifies the compression container format, and map/dependency versions identify
published content. Neither provides a reliable game-build selector. The schema's
96921 label identifies the source catalog, not the build of a decoded summary.

Successful decoding of the 2012 and 2019 examples is evidence for those files,
not a promise to decode every historical or future build. Exact byte consumption
and roundtrips alone do not prove that every field has the correct meaning.
Unknown fields are preserved where the decoder can read their wire representation;
incompatible types or unknown zero-byte Null choices may still prevent decoding.
The default is lenient schema bounds with mandatory resource limits; setting
`StrictSchemaBounds` does not add semantic validity or broaden support.

Blizzard's replay `protocol*.py` tables, including those used by s2protocol.NET,
do not contain the S2GS summary/result type definitions. They cannot supply a BSN
summary schema for each replay build. Future schema coverage would require suitable
historical client/editor BSN catalogs or extracted schema dumps, comparison of the
summary types, and representative fixtures. Identical verified schemas could be
shared across builds; reliable selection would still need external build evidence
or another validated mechanism. This work is deferred.

See the pinned upstream [S2GS model](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/s2gs.md),
[BSN format](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/bsn-versioned.md),
and [compiled catalog layout](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/bsn-bytecode-grammar.md).

## Explicit exclusions

- The library has no replay reconstruction, writing/encoding API, JSON exporter,
  downloader/cache service, database integration, or dsstats rating logic.
  JSON export is available through the separate `Sc2Depot.Cli` tool;
  see the repository's `docs/CLI.md` for its output contract.
- No Direct Strike commander inference, game-data label fallback, implicit map
  lookup, or promise that S2ML alone names every score row.
- No wall-clock conversion: `WholeGameSeconds` is an arithmetic Q12 shift;
  graph/sample times and simulation/end clocks retain their stored values.
- No NativeAOT, trimming, alternative target-framework, or performance SLA claim.
- No general coverage guarantee for game modes, historical versions or locales.
  Fixture counts are small and game-data evidence remains distinct from synthetic
  edge tests and independent implementation agreement.

Local validation is on Windows with SDK 10.0.403. CI is configured for Windows
and Linux; hosted results must be checked before manual publication. Runtime and
packed-consumer execution are offline. Package restore/build tools require the
SDK and, for development projects, their restored NuGet dependencies.

Detailed evidence lives in the repository's `samples/README.md`,
`samples/build-order/README.md`, and `samples/release-readiness/README.md`.
Fixtures are intentionally excluded from the NuGet package.

## S2MI map information (S13, added in 1.0)

Version 1.0 adds `MapInfoParser` for plain-BSN `Battlenet::S2Map::Info` in the
pinned `Battlenet_Client` catalog. Four hash-preserved cache fixtures cover an
official mod, a legacy suffix/unknown field, a long name and Direct Strike TE.
Both public overloads match all pinned reference tree nodes. Raw clocks, missing
fields, unknown data, labels and author structures are retained. The one-byte
legacy suffix requires explicit `AllowLegacyTrailingByte` opt-in and remains
available separately from the root. Default parsing rejects all trailing data.

This is structural reference agreement, not independent semantic validation or
universal historical support. ZpmC-wrapped map information is unsupported, the
CLI exports S2MI since S14, and published `0.1.0-preview.1` lacks
these additions.
See [the API contract](MAP_INFO.md) and repository `samples/map-info/README.md`.

## S2QH matchmaker headers (S15, added in 1.0)

Version 1.0 adds `MatchmakerHeaderParser` and CLI export using the pinned
`Battlenet_Client` catalog. Four hash-preserved cache fixtures cover small and
large map pools, commander settings and enabled tournaments (1–180 map entries).
Both public overloads match all pinned reference nodes, including floats. Queue
metadata, raw configuration, duplicate lists, unknown fields and unresolved S2QL
references remain intact. All trailing data and ZpmC wrappers are rejected.

This is structural reference agreement, not independent semantic evidence,
live matchmaking verification or universal build compatibility. Published
`0.1.0-preview.1` does not include these additions. See
[the API contract](MATCHMAKER_HEADERS.md) and repository
`samples/matchmaker-headers/README.md`.

## S2QL matchmaker localization (S16, added in 1.0)

Eight hash-preserved cache files cover `deDE` and `enUS` for all four S15 headers.
Version 1.0 decodes their lowercase `<locale locale="…">` XML through
`S2qlStringTable` and resolve names, short names and descriptions with explicit
locale order. The CLI can load a caller-selected flat directory of hash-named
files. Every string and original header link has offline fixture coverage,
including escaped markup, Unicode and multiline descriptions.

S2ML's uppercase dialect and resolver remain separate. No broader S2QL dialect,
rendered UI or live service compatibility is claimed. See the
[contract](MATCHMAKER_HEADERS.md#s2ql-string-tables-and-resolution-s16) and
repository `samples/matchmaker-localization/README.md`.
