# Sources and evidence

Research consolidated on 3 December 2026.

## Primary sources

- [Talv's invitation, 27 November 2026](https://github.com/sc2-arcade-watcher/issue-tracker/issues/6#issuecomment-7226806992):
  C# parser help, map-specific collection, author approval and the example lobby.
- [Current test API reference](https://test.sc2arcade.com/info/api#v2/description/introduction)
  and [OpenAPI JSON](https://test.sc2arcade.com/api/v2/openapi/v2.json): contract inspected
  on 3 December 2026.

## Pinned format/reference implementation

Repository: `sc2-arcade-watcher/sc2-file-format-docs`.
Revision used for the format notes: `47a4ad3951e36a66ecd78c12b98e0fd24a61e49f`.

| Resource | Purpose |
| --- | --- |
| [s2gs.md](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/s2gs.md) | Summary interpretation, statistics, clocks, lobby attributes and open findings |
| [bsn-versioned.md](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/bsn-versioned.md) | Wire grammar, schema behavior, roots and container |
| [depot-cache.md](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/depot-cache.md) | Handles, URLs, hashing and local cache layout |
| [bsn_versioned.py](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/scripts/bsn_versioned.py) | Schema-driven decoder/encoder and self-tests |
| [s2gs_summary.py](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/scripts/s2gs_summary.py) | Semantic views, JSON output, score/build/graph interpretation |
| [bnet_cache.py](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/scripts/bnet_cache.py) | Cache/depot resolver |
| [bsn-versioned-schema-96921.json](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/data/bsn-versioned-schema-96921.json) | Machine-readable schema |

The four scripts needed for offline summary decoding (including `map_titles.py`),
the schema and upstream MIT license are now vendored under `tools/reference/upstream`.
`tools/reference/upstream.lock.json` pins their Git blob hashes to this revision.
See [reference setup](../tools/reference/README.md) for the self-tests, generation
command and licensing boundary. They are development tooling, not .NET dependencies.

## Evidence and interpretation limits

- Raw summary access is now demonstrated using API hash/region plus the depot.
- Real Direct Strike binaries are now present; fixture acquisition is no longer
  wholly blocked on Talv.
- Do not assume summary time means wall-clock seconds or that API player results
  are complete. Preserve missing data and raw values.
- .NET 10, MIT, NuGet distribution and proposed method names were never agreed
  with Talv. They must not be presented as his requirements.

Fixture discovery also used the following local v2 experiment snapshot in the dsstats repository:
`artifacts/sc2arcade-v2test/20261203T084319282Z-e3573ab0/snapshot.json`.
The sample manifest stores the public URLs and refreshed match responses, so that
ignored local artifact is not required to use the samples.

## Independent real build-order validation (S08)

The public [sc2reader co-op fixture](https://github.com/ggtracker/sc2reader/blob/382b19359d9031ffbc1efe3cda211c8a91fabd09/test_s2gs/lotv.s2gs)
and its [existing first-Probe assertion](https://github.com/ggtracker/sc2reader/blob/382b19359d9031ffbc1efe3cda211c8a91fabd09/test_s2gs/test_all.py)
provide a real 128-event case. Independent validation uses that same revision's
[schema-free decoder](https://github.com/ggtracker/sc2reader/blob/382b19359d9031ffbc1efe3cda211c8a91fabd09/sc2reader/decoders.py)
and [GameSummary.load_player_stats](https://github.com/ggtracker/sc2reader/blob/382b19359d9031ffbc1efe3cda211c8a91fabd09/sc2reader/resources.py).
Exact sources and license are preserved offline; see the
[fixture provenance and interpretation limits](../samples/build-order/README.md).

## Local map-header corpus (S10)

Read-only inspection on 3 December 2026 found 11,080 `.s2mh` files in the local
Battle.net cache. Four unchanged files were selected and preserved with original
hashes, cache-relative paths, acquisition timestamps, and full structural output;
see [map-header provenance](../samples/map-headers/README.md). No API or depot
download was needed. Their referenced localization and images remain unresolved.

The existing pinned `bsn_versioned.py` decodes all four as plain BSN with one
`Battlenet::S2Map::Header` root from the build-96921 `Battlenet` catalog. Exact
consumption and raw/named-JSON roundtrips pass. This is structural reference
evidence, not independent semantic verification, client-build identification,
or .NET S2MH support. Cache timestamps do not establish publication dates.
