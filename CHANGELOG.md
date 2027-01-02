# Changelog

This changelog covers both `Sc2Depot` and `Sc2Depot.Cli`.

## 1.1.0 (unreleased)

### Library

- Read game-wide settings and per-slot selections through
  [`GameSummary.LobbyAttributes`](docs/TYPED_SUMMARIES.md#lobby-attributes).
  The summary builds this view on first access and reuses it on later reads.
- Use `FindInstance` with a namespace and ID, then `ForPlayer` to look up a
  selection by the player's recorded scope. Each selection retains its original
  index and baked flag. Resolved entries expose the four-byte code and optional
  text reference for use with caller-supplied S2ML tables.
- Inspect repeated definitions, unknown variants and unresolved choices in
  wire order. A recorded choice such as `Random` does not identify the commander
  played.

### CLI

- Bundles `Sc2Depot` 1.1.0. Command options and JSON `formatVersion` 1 remain
  unchanged. Use `--raw` to inspect lobby data in the original S2GS roots.

## [1.0.0](https://github.com/ipax77/Sc2Depot.NET/tree/v1.0)

- Established the [1.x compatibility policy](docs/COMPATIBILITY.md) for the
  .NET 10 library, CLI and JSON exports.
- Added plain-BSN readers and CLI exports for map headers (S2MH), map
  information (S2MI) and matchmaker headers (S2QH), plus caller-supplied
  S2QL localization.
- Added CLI format selection, binary standard input and opt-in support for
  legacy S2MI suffixes.

## 0.1.0-preview.1

- Introduced offline S2GS parsing, raw data access, statistics, build orders,
  caller-supplied S2ML localization and CLI JSON export.
