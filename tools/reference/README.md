# Python reference decoder

Tested with **Python 3.13.2** on Windows. The runner requires Python 3.13 or
newer. No pip packages, virtual environment, installed StarCraft II, credentials,
or network access are needed. Python is development/test tooling only.

Run this verification manually when changing reference tooling, schemas,
fixtures, or preserved baselines; it is not part of automatic CI. The separate
[.NET fixture harness](../../samples/README.md#net-fixture-verification) loads and
checks the preserved inputs and baselines without invoking this runner. Neither
the .NET runtime library nor its tests depend on Python.

From the repository root:

```powershell
python --version
python tools/reference/run.py
```

On this machine, `python` resolves to Python 3.13.2, but the old `py` launcher
defaults to `C:\Python27`. Do not use Python 2.7. If PATH changes, use:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" tools/reference/run.py
```

The runner works from any directory when invoked by its absolute path. It:

1. Verifies the vendored files against upstream Git blob hashes.
2. Runs all four upstream self-tests with temporary files under
   `artifacts/reference/tmp`. Do not pass Python's `-O` option.
3. Checks every sample's SHA-256, ZpmC header, bounded decompression and size.
4. Decodes all roots and explicitly checks exact end-of-input consumption.
5. Re-encodes each root from the raw tree and from named JSON, requiring both
   to match the uncompressed input bytes exactly.
6. Writes deterministic UTF-8/LF JSON to `artifacts/reference/` and compares
   it byte-for-byte with `samples/reference/`. Failure returns exit code 1.

To deliberately regenerate the expected outputs after reviewing a reference or
fixture change:

```powershell
python tools/reference/run.py --update
python tools/reference/run.py
```

Normal verification never updates expected outputs. Review regenerated files
before committing them. The repository currently has five inputs and eleven
expected JSON files: two per input plus a provenance/validation manifest.

## Outputs and interpretation

- `<sha256>.structure.json`: the schema-named `$roots` tree returned by upstream
  `decode_file`, preserving all original slots, fields and statistic samples.
- `<sha256>.summary.json`: upstream player, score, build-order and graph views,
  with the full source filename. This is a convenience interpretation, not the
  lossless comparison surface; upstream views filter empty slots and may use
  inferred labels. Array order and original slot numbers are retained.
- `manifest.json`: upstream revision/file hashes, schema build, output SHA-256s,
  per-root byte spans, input hashes, roundtrip results and missing string counts.

The wrapper calls the unmodified upstream decoder and view functions. It uses
`enUS` and an explicitly unavailable string resolver, without local caches,
map-title tables, game-data labels, downloads or upstream decode caching.
All five samples currently contain 15 roots and have 13 unresolved enUS string
file references each. Map names and many labels therefore remain null.

Use the structural outputs first when implementing the C# decoder. Semantic
agreement does not prove clock units, Direct Strike commander identification,
or other map-specific interpretations. Roundtrips compare inflated BSN bytes;
they do not require a recompressed zlib stream to be identical. No C# comparison
command exists yet because the C# decoder has not been implemented.

## Upstream provenance and license

Source: [sc2-arcade-watcher/sc2-file-format-docs](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/tree/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f).
Pinned revision: `47a4ad3951e36a66ecd78c12b98e0fd24a61e49f`.
Schema: `bsn-versioned-schema-96921.json`, build 96921.

`upstream/` contains the unmodified `bsn_versioned.py`, `s2gs_summary.py`,
`bnet_cache.py`, `map_titles.py`, schema and [MIT license](upstream/LICENSE-MIT).
The helper modules are needed by the summary reader. Their optional image,
network and history features are not used by this workflow.

`upstream.lock.json` records upstream Git blob hashes; verification tolerates
CRLF checkout conversion for source files, while `.gitattributes` requests LF.
To upgrade, replace the files and hashes from one reviewed upstream revision,
then run `--update` and inspect the resulting differences. Do not edit the
vendored implementation to make a local comparison pass.

The upstream MIT notice applies to this vendored code/schema. Sample game data
retains the provenance and rights described in `samples/README.md`; this setup
does not choose a license for the future .NET library.

## S08 localization and richer-view evidence

Run `python -B tools/reference/verify_views.py` to verify four hash-addressed S2ML
files, their original summary slots, every string against both ElementTree and
the pinned loader, localized real score/graph views, and a synthetic build-order
fixture. See [provenance](../../samples/localization/README.md) and
[evidence boundaries](../../samples/views/README.md). Run this offline check
separately from the unchanged original baselines. `--update` explicitly replaces
only `samples/views/expected.json`; normal runs write actual output under ignored
`artifacts/reference`. It never downloads data or modifies upstream tooling.

### Real build-order completion

`verify_views.py` also invokes `verify_build_order.py`: the unchanged public
sc2reader Oblivion Express fixture, four additional hash-verified S2ML files,
17 matching root boundaries, both schema-reference roundtrips, and all 128 events
compared against sc2reader's independently pinned decoder and original semantic
method. No installed sc2reader package is required. The original five fixtures
and S08 synthetic expectations are unchanged. Run the independent check directly
with `python -B tools/reference/verify_build_order.py`; its explicit `--update`
regenerates only `samples/build-order/{structure,expected}.json` after all checks
pass. See [provenance and scope](../../samples/build-order/README.md).

## S09 historical melee and observer evidence

Run `python -B tools/reference/verify_release_fixture.py` for the additional
unchanged sc2reader WoL-era summary: nine roots, six real Watcher roles, both
schema roundtrips, and 128 build events checked against the independent wire
decoder. The preserved expectations record every source position and separately
record the lossy 96-event semantic view, which overwrites a repeated instance.
Only explicit `--update` replaces `samples/release-readiness/{structure,expected}.json`.
See [provenance and limitations](../../samples/release-readiness/README.md).

## S10 map-header evidence

Run `python -B tools/reference/verify_map_headers.py` to verify four unchanged
S2MH files acquired from the local Battle.net cache. Normal verification uses
only preserved repository files and never reads the cache or downloads data.
The unchanged pinned decoder uses `Battlenet::S2Map::Header` from the build-96921
`Battlenet` catalog. All four inputs are plain BSN, consume exactly one root,
and roundtrip byte-for-byte through both raw nodes and named JSON.

The check verifies acquisition metadata and compares full structural outputs,
hashes, and consumption evidence. Actual output goes under ignored
`artifacts/reference/map-headers/`. Explicit `--update` replaces only this corpus's
four `*.structure.json` files and `reference.json`, after validation succeeds.
The acquisition manifest, binaries, existing baselines, and upstream snapshot
are never regenerated. Review any baseline changes before committing.
See [provenance and limits](../../samples/map-headers/README.md).
This is structural reference evidence, not independent semantic validation or
public .NET S2MH decoder support by itself. S11 adds separate
[public decoder comparisons](../../docs/MAP_HEADERS.md) against these unchanged
baselines. Python verification remains a manual check, separate from .NET tests.

## S13 map information

Run `python -B tools/reference/verify_map_info.py` for the separate offline S2MI
check. It verifies the four preserved inputs, pinned catalog identity, full trees,
root boundaries, exact legacy suffix and both roundtrips with the suffix retained.
See [fixture provenance and baseline policy](../../samples/map-info/README.md).

## S15 matchmaker headers

Run `python -B tools/reference/verify_matchmaker_headers.py` for four preserved
S2QH inputs, pinned catalog identity, full trees, exact consumption and both
byte-exact roundtrips. Normal validation is offline and leaves expectations
unchanged. Explicit `--update` only replaces this corpus's structural JSON and
reference manifest. See [provenance and policy](../../samples/matchmaker-headers/README.md).

## S16 matchmaker localization

Run `python -B tools/reference/verify_matchmaker_localization.py` to verify eight
S2QL tables against their original S15 header handles and preserved XML strings.
It checks bytes, hashes, locale/file slots, baseline integrity and pinned source
identity, then compares ElementTree with the pinned `load_s2ml` text extractor.
The supported S2QL files use lowercase `<locale locale="…">`; the reference's
S2ML resolver is not used. Verification is offline and never rewrites expectations.
See [provenance and evidence limits](../../samples/matchmaker-localization/README.md).
