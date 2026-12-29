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

## Repeated build orders, 29 December 2026

[Talv's issue #7 update](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/issues/7#issuecomment-8188460376)
reports four recent summaries with a complete or partial second result.
We checked one [EU depot example](https://eu-s2-depot.classic.blizzard.com/63cac4c567b9c9796f62cfb8644fa16f2245cb71c053e0ca894449a12b6ec016.s2gs)
on Canyon of Tribulation. Its 25,597 bytes matched the SHA-256 in the URL.
Strict byte and stream parsing agreed on 36 roots covering 193,130 inflated
bytes. Zero-based roots 3–18 contain 151 instances, root 19 contains an empty
`m_instanceList`, and roots 20–35 repeat the same 151 keys in order.

Of the 151 pairs, 146 have identical instance bytes, including all 43 EVENT
pairs. The five differences are VALUE keys in namespace 999 with IDs 9 and
19–22. The pinned sc2reader wire decoder and ElementTree agreed with Sc2Depot
on all 448 build samples, their positions, packed values, clocks and labels.
The enUS S2ML files were verified against slots 1 and 3 for events and slot 6
for the title. This was a local check using the public file and cached tables.
Neither the fixture set nor the pinned Python reference was changed.

| Summary | Original slots | All entries per slot | [First result](LOCALIZATION_AND_VIEWS.md#selecting-the-first-result) per slot |
| --- | --- | --- | --- |
| [2012 melee](../samples/release-readiness/README.md) | 10, 11 | 64, 64 | 64, 64 |
| [2019 co-op](../samples/build-order/README.md) | 0, 1 | 64, 64 | 64, 64 |
| 2026 EU example | 0–5 | 128, 64, 64, 64, 64, 64 | 64, 32, 32, 32, 32, 32 |

The 2012 file has no empty list. Both chunks for `{999, 16777328}` contribute
to slot 10 (32 + 1). The 2019 file ends with an empty list. The EU example
shows why a cap of 64 would still leave duplicates in five slots. We have
yet to check a partial second result or compare the stored events with a
replay of this match. The counts describe what survived in the files.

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
