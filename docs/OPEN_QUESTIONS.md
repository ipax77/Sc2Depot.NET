# Open questions

The 1.0 candidate and its validation corpus are implemented. The following
questions remain for broader game compatibility and production integration.
The [1.x public compatibility policy](COMPATIBILITY.md) is now defined.

## With Talv

- Confirm whether the desired contribution is a reusable BSN decoder plus S2GS
  interpretation, or a narrower library. Identify any existing C# components.
- Confirm whether the locally chosen .NET 10 target, package name and MIT license
  fit Talv's integration needs; the local maintainer's release choices are recorded
  in [release readiness](RELEASE_READINESS.md).
- Request representative melee, co-op, observer and older-build fixtures, with
  expected output and relevant S2ML files. The seven-file corpus includes five
  Direct Strike inputs, one co-op game, and one historical melee/observer game.
- Clarify current Direct Strike collection enablement/author approval, archive
  access, raw-file retention and any planned mirror. Raw downloads by hash are
  already verified, so the original binary-access blocker is resolved.

## Engineering decisions

- Future build selection and schema upgrades. S04 embeds the pinned 96921 bundle
  with explicit catalog selection; numeric type IDs remain catalog/build-specific.
  Keep the current schema for now. S2GS has no known replay-style build selector,
  and replay protocol tables cannot supply the missing summary schemas. Catalog
  acquisition and a validated selection strategy remain deferred; see
  [schema compatibility limitations](SUPPORTED_CASES.md#bsn-schema-compatibility).
- Authentic per-field client default values: the pinned schema has none. S04
  preserves absence and accepts explicitly supplied defaults rather than guessing.
- Publication timing for the prepared 1.0 candidate. The [compatibility policy](COMPATIBILITY.md)
  now covers the public API, behavior and CLI/JSON; the separate manual
  [publication gate](RELEASE_READINESS.md#validation-and-publication-gate) remains open.
- Which clock units Direct Strike actually records, and how its commander and
  custom-statistic fields map to dsstats concepts.
- Whether encoding/roundtripping is required or only decoding. Encoding is useful
  for validation but was not established as part of Talv's request.

## Fixture coverage still missing

The checked-in files establish container/depot behavior in US and EU and cover
different Direct Strike variants/versions. S08 adds eight hash-verified S2ML files,
real localized score/graph checks, and a 2019 Oblivion Express co-op summary with
all 128 build events independently checked. S09 adds a real 2012 WoL-era
melee/observer summary with six Watcher roles and 128 events, including repeated
instances. Broader historical/co-op/melee coverage is still missing; corruption and build-order edge
behavior have synthetic tests. Pinned Python
structural and semantic outputs are now included in `samples/reference`, with exact
input consumption and raw/named-JSON roundtrips verified. Two matching PAX SC2Replay files are included;
their six-player rosters and teams were checked against the API records.
