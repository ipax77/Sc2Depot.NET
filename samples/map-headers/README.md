# S10 map-header evidence

Four unchanged `.s2mh` files were copied from the local Battle.net cache on
3 December 2026. Read-only discovery found 11,080 headers totaling 271,493,384
bytes under `%ProgramData%\Blizzard Entertainment\Battle.net\Cache`. The selected
files total 373,137 bytes. No network request, authentication, or dependency
download was needed.

S10 was a fixture and reference-validation milestone. S11 source builds now expose
the public [S2MH decoder](../../docs/MAP_HEADERS.md), validated against these
unchanged baselines. S12 adds [CLI export](../../docs/CLI.md) for these files.
Both S2MH APIs and CLI support are unreleased source-build features.

## Corpus and provenance

| Label | Embedded filename | Map ID / raw version | Bytes | Observed coverage |
| --- | --- | --- | --- | --- |
| `eu-multiple-variants` | `Especial Edition - Center Bridge CCC.SC2Map` | 257708 / 199 | 9,139 | Four variants, two locale entries, five dependencies, 17 result definitions |
| `eu-small-mod` | `Lotv v1.0.SC2Mod` | 208479 / 65555 | 445 | Empty definitions, null dimensions/tileset/arcade data, omitted variant fields |
| `us-large-result-table` | `A Storm of Swords.SC2Map` | 318224 / 131115 | 363,106 | 2,728 result definitions, arcade sections and image references |
| `eu-small-mod-optionals` | `modo2.SC2Mod` | 270153 / 65536 | 447 | Small mod with explicit null premium information and an empty team-name list |

[manifest.json](manifest.json) records complete SHA-256 filenames, original byte
counts, cache-relative paths, acquisition timestamps, embedded identifiers and
pinned reference identity. These four headers were selected as the first hash
in lexical order, smallest file, largest file, and latest filesystem modification
time in the inspected cache. This is a varied sample, not a random population
study or a historical-build coverage claim. Cache timestamps are not publication
dates or client-build evidence. The EU/US labels reflect region codes in embedded
archive handles; the cache path itself does not establish a region.

The recorded source-relative path reconstructs the original location as
`<cache>/<first-two-hash-characters>/<next-two>/<sha256>.s2mh`. To reacquire an
individual file from that cache, copy that path unchanged and verify its SHA-256
against the manifest. The checked-in copies make normal verification independent
of the cache and an installed game. The cache's future availability is not assumed.

Embedded filenames are not resolved localized display titles. Localization and
image handles remain unresolved; their original bytes and positions are retained
in the structures. No archive, image, or S2ML files are included in this corpus.

These are third-party game-data fixtures, not project-authored content. The
project's MIT license does not establish a license for these bytes. Preserve their
provenance when copying or moving them. The separately pinned reference code and
schema retain their [upstream MIT notice](../../tools/reference/upstream/LICENSE-MIT).

## Format observations and reference verification

All four inputs are **plain BSN**, beginning with the Struct wire tag `0x05`.
None has a `ZpmC` wrapper. Each decodes as one `Battlenet::S2Map::Header` root
with `m_bnet` and `m_game` fields, using the build-96921 **`Battlenet`** catalog.
S2GS uses a different catalog, `Battlenet_Client`. Catalog/build-specific type IDs
must not be borrowed between them. The schema build identifies the reference
catalog, not the originating client build of these files.

Run the separate, offline Python check from the repository root:

```powershell
python -B tools/reference/verify_map_headers.py
```

The verifier checks pinned upstream file hashes, corpus inventory, source hashes
and sizes, cache-relative paths, observed encoding, embedded metadata, exact
single-root consumption, and byte-identical raw-tree and named-JSON roundtrips.
It compares every generated structural JSON byte and the generated
[reference.json](reference.json) with their preserved counterparts. The latter
records catalog identity, byte spans, consumption, roundtrip results, and each
structural baseline's size and SHA-256. JSON is deterministic UTF-8 with LF endings.
Actual outputs go only to ignored `artifacts/reference/map-headers/`.

An explicit reference-tooling operation can replace only this corpus's four
structural baselines and `reference.json`:

```powershell
python -B tools/reference/verify_map_headers.py --update
python -B tools/reference/verify_map_headers.py
```

Review that diff. The command never replaces the acquisition manifest, binaries,
pinned upstream files, or another corpus's baselines. All four inputs must pass
validation before it writes any expectations.

## .NET checks and evidence limits

`MapHeaderFixtureVerificationTests` verifies the complete copied inventory,
source and baseline hashes/sizes, pinned catalog identity, embedded identifiers,
and recorded single-root consumption/roundtrip evidence. Fixtures are loaded from
`AppContext.BaseDirectory`, following the existing harness. Missing, modified, or
unregistered fixtures fail verification. Tests do not invoke Python, access the
client cache, fetch resources, regenerate expectations, or decode S2MH through .NET.

Successful roundtrips and structural agreement with this reference are not an
independent implementation check or semantic validation. No broader historical,
compressed-header, or universal map-header compatibility is established. The S11
public reader adds its own API contract, bounded-input behavior, complete tree
comparisons, malformed-input tests, and performance evidence. Those tests are
separate from the S10 integrity checks described above.
