# Real S08 build-order fixture

This is the unchanged `test_s2gs/lotv.s2gs` from
[ggtracker/sc2reader](https://github.com/ggtracker/sc2reader/blob/382b19359d9031ffbc1efe3cda211c8a91fabd09/test_s2gs/lotv.s2gs),
pinned to revision `382b19359d9031ffbc1efe3cda211c8a91fabd09` and retrieved on
3 December 2026. Its source Git blob is `1324259498a75792f3cef8511a9a6ae1458c4020`.
[manifest.json](manifest.json) records the source URL, content hashes, sizes, and
the four additional localization files downloaded from the handles in this summary.

| Fact | Preserved evidence |
| --- | --- |
| SHA-256 | `d0ad1493a5352501b827ebd4466508b46a739f430260e543890febddc5bfad1b` |
| Container / inflated bytes | 30,667 / 219,213 |
| Roots | 17, with exact boundaries checked by both Python decoders and C# |
| Map title | Oblivion Express, directly resolved through English file slot 10 |
| End time | 2019-06-24 20:25:48 UTC, from the stored end-time integer |
| Players | Original slots 0 and 1; both winners, with raw commander codes `Vora` / `Horn` |
| Build events | 64 per slot, 128 total, spanning 29 EVENT definitions |
| First events | Slot 0: Probe, supply 13/15, raw time 46,080, whole game second 11, sequence 1; slot 1: SCV, supply 13/15, raw time 17,920, whole game second 4, sequence 0 |

The map, commander codes, and two winning players identify a co-op game. The
upstream filename `lotv.s2gs` is retained in provenance; it is not an authoritative
client build identifier. This adds one historical co-op compatibility example,
not general historical-schema, melee, or observer coverage.

## Independent validation

`python -B tools/reference/verify_build_order.py` is an offline check, also called
by the existing CI command `verify_views.py`. It performs:

1. SHA-256/size validation and original Git-blob verification of the binary;
   hash/size/handle-slot checks of all four English S2ML files (slots 2, 7, 8, 10).
2. Complete decoding with the existing pinned schema reference, exact root
   consumption, and byte-identical raw and named-JSON roundtrips.
3. Independent schema-free decoding using sc2reader's unchanged `BitPackedDecoder`,
   checking every root boundary and every build event's raw key/value/pair/time.
4. Independent XML parsing with ElementTree and execution of sc2reader's unchanged
   `GameSummary.load_player_stats` method. All 128 labels, supply values, caps,
   whole-game-second clocks, and sequence numbers agree with the schema reference.
5. The existing sc2reader `test_a_LotV_s2gs` assertion that the first player's
   first build item is `Probe`. The upstream test file is preserved as provenance.

The independent sources and their license are pinned under
`tools/reference/sc2reader`. The harness extracts only the original method's AST
and loads the standalone decoder, avoiding unrelated replay/network dependencies.
It supplies high-ID translations for build items, matching the original method's
selection convention; low-ID score/graph processing is outside this independent
comparison. No Python package installation, network, local game, or C# output is
used to generate the expected events.

`structure.json` preserves the full schema tree. `expected.json` records root
spans, inflated hash, source positions and raw fields for every event, and all
ordered semantic events. Only explicit `--update` replaces those expectations;
normal runs write actual results under ignored `artifacts/reference/build-order`.
The .NET tests use preserved files directly and compare every event through both
byte and stream entry points, including localized labels and result-player slots.

## Interpretation limits

This is independent implementation agreement on a real public fixture, not a
matching-replay reconstruction or a new score-screen capture. Sc2reader's legacy
cap extraction masks eight bits while our API and the pinned format research
use sixteen; this fixture's caps are all at most 255, so it cannot independently
prove the upper byte. All clocks are nonnegative and sequence numbers are unique
per slot. Synthetic tests continue to cover wider pairs, negative clocks,
duplicates, ties, missing values, and unresolved references. No wall-clock speed
conversion is validated or added, and 64 events is an observed server limit,
not a client-side truncation rule in this library.

The binary and S2ML are third-party game-data fixtures with public player IDs.
Sc2reader's MIT license covers the preserved tooling; it does not establish a
new license for Blizzard/map-author game data. Inputs are test/benchmark content
and are not embedded in or packaged with the runtime library.
