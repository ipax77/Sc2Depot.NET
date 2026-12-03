# S09 historical melee and observer fixture

The unchanged public sc2reader `test_s2gs/s2gs1.s2gs` is pinned to revision
`382b19359d9031ffbc1efe3cda211c8a91fabd09`. It is used in that repository's
`test_a_WoL_s2gs` test. [manifest.json](manifest.json) records the source URL,
retrieval date, SHA-256, Git blob SHA, and exact 8,761-byte input length.

The file contains nine roots and 42,089 inflated bytes. Its stored end time is
`1342994609` (2012-07-22 UTC). Six real Watcher roles occupy slots 2, 8, 9, 12,
13, and 14; their choice payloads are zero-byte Null values. Two participants at
slots 10 (Protoss/loss) and 11 (Terran/win) have 64 build-order samples each.
Closed slots are retained. The historical unknown map-link field with tag 2 is
preserved. The source's WoL classification is provenance; no exact client-build
inference or general historical compatibility claim is made.

`verify_release_fixture.py` checks the input's source hashes, compression, all
root spans, exact consumption, and raw/named-JSON roundtrips using the unchanged
pinned schema reference. `structure.json` preserves its complete output.
The original semantic reference overwrites a repeated statistic key
`(999, 16777328)` and drops 32 events from slot 10, reporting only 96 events.
`expected.json` records that lossy view separately from all 128 source events,
including root/instance/sample positions. Every instance root and event sample
is also checked against the pinned sc2reader schema-free decoder. The two
instances of that key contain 32 and one samples at slot 10; both are retained.
MSTest compares the full tree and every ordered event, and explicitly verifies
observer Null payloads, participant results, and original slots through both
public parsing overloads. This adds real observer/historical-melee coverage;
it is not independent game-client validation of build semantics. The separate
S08 co-op fixture also checks the original sc2reader semantic interpretation.

No localization files were fetched for this historical fixture. Names remain
unresolved; numeric handles and samples are retained. Game-data provenance is
separate from the project's MIT license. This fixture is copied only to test
output and read by the packed consumer; it is not shipped in the NuGet package.

Run `python -B tools/reference/verify_release_fixture.py` offline to verify it.
Only explicit `--update` replaces the two reference files; ordinary runs write
actual output under ignored `artifacts/reference/release-readiness`.
