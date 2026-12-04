# Scope and boundaries

## Why this library

In his [27 November 2026 comment](https://github.com/sc2-arcade-watcher/issue-tracker/issues/6#issuecomment-7226806992),
Talv invited help with a C#/.NET library for parsing the S2GS data used by his new
backend. He described access to score-screen statistics and build orders. A
reusable parser can serve his backend and applications such as dsstats.

The library implements a schema-driven decoder with typed summary models,
targeting .NET 10 under the [MIT license](../LICENSE). The
[roadmap](roadmap.md) records implementation and validation milestones.
S09 records the maintainer-approved package ID
`Sc2Depot`, author/maintainer `ipax77`, initial version `0.1.0-preview.1`,
and [manual publication policy](RELEASE_READINESS.md). The canonical repository is
[ipax77/Sc2Depot.NET](https://github.com/ipax77/Sc2Depot.NET). Registry ownership
and package publication remain separate release decisions; these local choices
do not imply Talv's approval.

## Format scope

`Sc2Depot.NET` is the project name; `Sc2Depot` is the library package and namespace.
The prepared 1.0 release supports S2GS, S2ML, S2MH, S2MI, S2QH and S2QL.
The published preview supports only S2GS/S2ML; see [release status](RELEASE_READINESS.md).
The broader
name leaves room for additional depot records using the shared decoder:

| Extension | Purpose | Status |
| --- | --- | --- |
| `.s2gs` | Game summaries | Implemented; see the support matrix |
| `.s2ml` | Localization string tables | Implemented; caller supplies the files |
| `.s2mh` | Map headers | Implemented for plain BSN in source builds; [S11 contract](MAP_HEADERS.md) |
| `.s2mi` | Map information | Plain-BSN library reader and CLI export; see [API](MAP_INFO.md) |
| `.s2qh` | Matchmaker headers | Plain-BSN library decoding and CLI export, with opt-in S2QL resolution |
| `.s2ql` | Matchmaker localization | S16 source builds: bounded XML tables and caller-controlled resolution; [contract](MATCHMAKER_HEADERS.md#s2ql-string-tables-and-resolution-s16) |

Future formats require their own reader/model contracts and representative
fixtures. A shared BSN codec alone does not establish support. The current
[support matrix](SUPPORTED_CASES.md) remains the compatibility statement.

## Architecture and boundaries

| Layer | Responsibility |
| --- | --- |
| Container reader | Recognize ZpmC, validate its header and inflate a bounded payload |
| BSN decoder | Load an explicit protocol schema and decode typed values, defaults and unknown fields |
| S2GS models | Interpret roots as map, players, results, definitions and statistic samples |
| S2MH reader/models | Decode one plain-BSN header using the base catalog; retain metadata and the complete raw tree |
| Localization | Resolve S2ML or S2QL references through explicit caller-supplied resolvers |
| CLI | JSON export through the separate `Sc2Depot.Cli` project |
| Caller integrations | Network/depot access, caching, authentication, and storage |

The parser, decoder, models, and localization live in one library assembly. The
CLI is a separate tool package. Core parsing works offline with no dsstats,
EF Core, ASP.NET, credentials, or installed SC2 dependency.

## Work sequence

Use the [implementation roadmap](roadmap.md) for the ordered slices, shared
quality gates, completion criteria, and progress evidence. Keep detailed format
research and validation guidance here and in [FORMAT.md](FORMAT.md); track work
in the roadmap rather than maintaining a second implementation checklist.

## Validation plan

- Compare structural decoding against the Python implementation at the source
  revision in [SOURCES.md](SOURCES.md), including exact end-of-input consumption.
- Validate semantic interpretation separately; reference agreement alone does
  not establish that a guessed unit or label is correct.
- Add observer/Null-choice, empty/computer-slot, unknown-field and missing-locale
  cases alongside real fixtures.
- Exercise truncated headers, invalid varints/tags, oversized counts, recursion
  limits and decompression limits. Report contextual parsing failures.
- Treat schema bounds separately from memory/resource limits: the Python
  reference is lenient about some schema bounds while the game client is stricter.
- Compare a Direct Strike summary with its matching replay and score screen
  before promising replay-equivalent analytics or commander identification.

Full replay reconstruction, API migration, rating calculations, database writes
and generic support for all Battle.net file formats are outside the initial
deliverable. A reusable BSN foundation may support other formats later.
