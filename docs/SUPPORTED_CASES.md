# Preview support and evidence

This matrix defines the scope of `Sc2GameSummary` `0.1.0-preview.1` for .NET 10.
It is a tested compatibility statement, not universal support for every SC2
summary, build, game mode, locale, or operating system.

| Area | Real evidence | Additional validation / limits |
| --- | --- | --- |
| Container and complete BSN tree | Seven original files: five 2026 Direct Strike, one 2019 co-op, one 2012 WoL-era summary | Every root/value and exact consumption compared with pinned schema output; truncation, corrupt compression, size/resource limits and unknown fields have synthetic tests |
| Root sequence | Real files with 9, 15, and 17 roots | Three required roots followed by instance roots to EOF; no fixed root count assumption |
| Map/player/result models | All seven raw trees; loss/win participants, empty slots, six real Watcher roles | Computer and unknown choice/enum cases also tested synthetically; original summary and result-player lists are separate |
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

The decoder always uses embedded `Battlenet_Client` build-96921 schema data.
Successful decoding of the two historical examples is evidence for those files,
not automatic schema selection or a promise to decode every historical build.
The default is lenient schema bounds with mandatory resource limits; setting
`StrictSchemaBounds` does not add semantic validity or broaden support.

## Explicit exclusions

- No replay reconstruction, writing/encoding API, semantic JSON exporter,
  downloader/cache service, database integration, or dsstats rating logic.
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
