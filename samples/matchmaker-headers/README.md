# S15 matchmaker-header evidence

Four unchanged S2QH files were copied from the local Battle.net cache on
3 December 2026. A read-only scan found 248 files under
`%ProgramData%\Blizzard Entertainment\Battle.net\Cache`. All decoded with the
pinned reference as one plain-BSN `Battlenet::MatchMaker::Header` root in
`Battlenet_Client`, consuming the entire file. This scan is a local observation,
not a compatibility guarantee.

| Label | Bytes | Queue region / ID / raw version | Map entries |
| --- | ---: | --- | ---: |
| `eu-smallest` | 1,263 | 2 / 283 / 147 | 1 |
| `us-large-map-pool` | 71,308 | 1 / 291 / 142 | 180 |
| `commander-settings` | 4,530 | 1 / 292 / 130 | 15 |
| `eu-tournament` | 2,107 | 2 / 311 / 165 | 9 |

Selection used the smallest file, largest file, smallest file with present
`m_alliedCommanderSettings`, and most recently modified file with enabled
`m_tournamentConfig`, respectively. Ties used lexical cache paths. Filesystem
timestamps do not establish publication dates or originating client builds.
Region prefixes agree with the stored string-file handle regions. These handles
use S2QL; no localization files, map archives or linked resources are included.
S16 preserves the English and German S2QL files separately in
[matchmaker-localization](../matchmaker-localization/README.md).

[manifest.json](manifest.json) records source-relative paths, acquisition times,
byte sizes, SHA-256s, observed handles/map counts and pinned reference identity.
Source paths are `<cache>/<first-two-hash-characters>/<next-two>/<hash>.s2qh`.
Runtime parsing and tests do not require cache access or an installed game.

These are third-party game-data fixtures. The project's MIT license does not
establish a license for these bytes; retain their provenance. The pinned schema
and reference retain their [MIT notice](../../tools/reference/upstream/LICENSE-MIT).

## Reference validation

```powershell
python -B tools/reference/verify_matchmaker_headers.py
```

This separate offline command checks pinned source hashes, corpus inventory,
input hashes/sizes, metadata, exact root consumption and both raw-tree and
named-JSON byte-exact roundtrips. [reference.json](reference.json) records spans
and deterministic UTF-8/LF structural baseline hashes. Normal verification writes
only ignored `artifacts/reference/matchmaker-headers/` output.

Initial baselines were explicitly created with `--update`. Future replacement is
a separate reviewed reference-tooling operation using that flag. It only changes
this corpus's structural JSON and reference manifest, after input checks pass;
it never replaces binary fixtures, acquisition metadata or pinned sources.

.NET tests compare every node through both public overloads against these saved
baselines, without Python or expectation regeneration. Reference agreement and
roundtrips establish structural evidence, not independent semantic validation.
See the [API contract](../../docs/MATCHMAKER_HEADERS.md).
