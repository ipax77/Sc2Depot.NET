# S13 map-information evidence

Four unchanged S2MI files were copied from the local Battle.net cache on
3 December 2026. A read-only scan found 2,312 files under
`%ProgramData%\Blizzard Entertainment\Battle.net\Cache`. All decoded with the
pinned reference as plain-BSN `Battlenet::S2Map::Info` in `Battlenet_Client`:
2,093 consumed the entire file and 219 left exactly one byte. This scan is a local
observation, not a compatibility guarantee or a substitute for preserved fixtures.

| Label | Embedded name | ID / raw version | Bytes | Suffix hex |
| --- | --- | --- | ---: | --- |
| `eu-official-mod` | Teams 08 (Mod) | 10 / 65563 | 245 | empty |
| `cn-legacy-suffix` | Megaton | 79 / 0 | 213 | `74` |
| `eu-long-name` | Nexus Wars 2025 - Especial Edition - Center Bridge | 257708 / 142 | 278 | empty |
| `eu-direct-strike` | Direct Strike TE | 231019 / 11 | 236 | empty |

Selection used the first hash in lexical order, smallest file, largest file,
and latest filesystem modification time, respectively. Cache timestamps are not
publication dates or originating-client-build evidence. Labels' region prefixes
come from embedded header handles. The legacy fixture has unknown field tag 10
and omits newer fields. All four have an explicitly absent author real name.

[manifest.json](manifest.json) records source-relative paths, acquisition times,
byte sizes, SHA-256s, observed names/IDs/versions, suffix bytes and pinned decoder
identity. A source path is `<cache>/<first-two-hash-characters>/<next-two>/<hash>.s2mi`.
Inputs, hashes, and existing baselines must remain unchanged. The runtime and tests
do not depend on continued cache access, an installed game, or network access.

These are third-party game-data fixtures. The project's MIT license does not
establish a license for these bytes; preserve their provenance. The pinned
reference and schema retain their [MIT notice](../../tools/reference/upstream/LICENSE-MIT).
No map archives or linked headers are included in this corpus.

## Reference verification

```powershell
python -B tools/reference/verify_map_info.py
```

This separate offline command checks pinned source hashes, corpus inventory,
source hashes/sizes, metadata, complete root consumption and the exact suffix.
Both raw-tree and named-JSON roundtrips reconstruct the BSN root; appending the
separately preserved suffix reproduces every original byte. The suffix is not
decoded or silently discarded. [reference.json](reference.json) records these
boundaries and hashes/sizes of deterministic UTF-8/LF structural JSON.
Verification writes actual outputs only under ignored `artifacts/reference/map-info/`.

Initial baselines were created explicitly with `--update`. Future baseline
replacement is a separate reviewed reference-tooling operation using that flag;
it affects only this corpus's structural JSON and reference manifest, after all
inputs pass checks. It never replaces binaries, acquisition metadata, pinned
sources or another corpus's baselines.

The .NET tests compare every public tree node through both byte/stream overloads
with the unchanged baselines, and verify fixture hashes and inventory. They do
not invoke Python or generate expectations. Structural reference agreement and
roundtrips do not establish independent semantic evidence. See the
[public contract](../../docs/MAP_INFO.md) for supported boundaries and suffix opt-in.
