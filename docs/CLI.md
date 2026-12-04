# Sc2Depot CLI

`Sc2Depot.Cli` is an offline .NET tool for exporting StarCraft II `.s2gs`
game summaries, plain-BSN `.s2mh` map headers, `.s2mi` map information and `.s2qh` matchmaker headers to JSON.
It requires the .NET 10 runtime; building and installing with `dotnet tool`
requires the .NET 10 SDK.
Version `1.0.0` is prepared locally and has not been published. The
[published preview](https://www.nuget.org/packages/Sc2Depot.Cli/0.1.0-preview.1)
remains `0.1.0-preview.1` and exports S2GS only.

Part of [Sc2Depot.NET](https://github.com/ipax77/Sc2Depot.NET). The installed
command is `sc2depot`. This guide describes 1.0, including S2MH/S2MI/S2QH export
and S2QL resolution. See the [stable compatibility policy](https://github.com/ipax77/Sc2Depot.NET/blob/main/docs/COMPATIBILITY.md).

## Install the prepared package

Until publication, build and validate with `tools/cli-smoke/verify.ps1`, then use
the printed local feed directory (replace the example path):

```powershell
dotnet tool install Sc2Depot.Cli --version 1.0.0 --tool-path ./artifacts/sc2depot --add-source ./artifacts/cli-smoke/<run>/feed
./artifacts/sc2depot/sc2depot --help
```

After the separate publication decision, the registry install/update commands are:

```powershell
dotnet tool install --global Sc2Depot.Cli --version 1.0.0
dotnet tool update --global Sc2Depot.Cli --version 1.0.0
```

These registry commands will not work before 1.0.0 is available. To install the
older S2GS-only preview now, select `--version 0.1.0-preview.1` instead.

The tool package bundles the library and embedded schema; installing the library
package separately is unnecessary.

## Usage

```text
sc2depot [--format s2gs|s2mh|s2mi|s2qh] [--raw] [--compact] [--strict]
         [--s2ql-directory <dir> --locale <code> ...]
         [--allow-legacy-trailing-byte] [--] <file|->
sc2depot --help
sc2depot --version
```

```powershell
sc2depot match.s2gs > match.json
sc2depot --raw --compact match.s2gs > match.raw.json
sc2depot map.s2mh > map.json
sc2depot --raw --compact map.s2mh > map.raw.json
sc2depot --format s2mh downloaded-header.bin > map.json
sc2depot queue.s2qh > queue.json
sc2depot --raw --compact queue.s2qh > queue.raw.json
sc2depot map.s2mi > info.json
sc2depot --raw --compact map.s2mi > info.raw.json
sc2depot --allow-legacy-trailing-byte legacy.s2mi > legacy.json
sc2depot -- --filename-starting-with-dashes.s2gs
```

The final file extension selects `.s2gs`, `.s2mh`, `.s2mi` or `.s2qh`, case-insensitively. The CLI
does not guess from the bytes or retry another decoder after a parse error.
Missing or unsupported extensions are usage errors unless `--format s2gs`,
`--format s2mh`, `--format s2mi` or `--format s2qh` is supplied. This explicit option overrides the
extension; format values are also case-insensitive. Specify it at most once, before `--`.
The `--` marker makes subsequent arguments literal paths, not options.

Use `-` as the input path to consume binary standard input. For compatibility,
bare `-` defaults to S2GS; use `--format s2mh -` for a map header or
`--format s2mi -` for map information or `--format s2qh -` for a matchmaker header. For example,
in a POSIX shell:

```sh
cat match.s2gs | sc2depot - > match.json
cat map.s2mh | sc2depot --format s2mh - > map.json
cat map.s2mi | sc2depot --format s2mi - > info.json
```

The input must be binary, not a shell's decoded text. One invocation reads exactly
one file. S2MH and S2MI input remain plain BSN; ZpmC wrappers are unsupported.

JSON goes to stdout, diagnostics to stderr. Exit codes are `0` for success, `1`
for input/parse/output errors, and `2` for invalid command-line arguments.
`--compact` removes indentation. `--strict` enables the pinned schema's bounds
and string validation. The library's default resource limits always apply.
Malformed input is fully parsed before any JSON is written.

S2MI rejects trailing bytes by default. `--allow-legacy-trailing-byte` explicitly
accepts at most one uninterpreted suffix byte, preserved in `mapInfo.trailingBytes`.
It is independent of `--strict`, never accepts a second complete root, and is a
usage error for any format other than S2MI (before opening a file or reading stdin).
See the [library suffix contract](https://github.com/ipax77/Sc2Depot.NET/blob/main/docs/MAP_INFO.md#legacy-suffix-policy).

## JSON contract (formatVersion 1)

S2GS output is unchanged: the envelope contains `formatVersion: 1` and `summary`.
The summary includes map and instance metadata, raw clocks, every player slot, the separate result-player
list, statistic definitions and instances with every sample, localization file
references, and consumed inflated byte count. Shared raw properties and the
redundant statistics lookup index are omitted.

`--raw` additionally includes `summary.roots`: complete decoded values, unknown
fields, missing-field names, offsets, and original wire bytes. This can produce
substantially larger output. Numeric enum values and variant tags remain
available alongside their optional names.

S2MH output contains `formatVersion: 1` and `mapHeader` (no `summary` property).
The header mirrors the public model: identifiers and raw packed version, filename
and original filename bytes, archive handle, dimensions, default variant index,
name/description references, both separate locale tables, and consumed file bytes.
Working-set, variant, dependency, attribute-definition and result-definition
sections use the public BSN value shape (`fields`, `items`, `child`, numeric
values, missing-field names, offsets and wire bytes), including in ordinary output.
All ordered entries and duplicates are retained. These sections can be large.

`--raw` additionally includes `mapHeader.raw`, the complete root containing every
header section, including arcade/game data and unknown fields. Its `wireBytes`
is the entire original plain-BSN file encoded as Base64; all node offsets refer
to that file. Redundant `raw` properties on nested projections remain omitted.
No additional raw-tree property is added to ordinary output.

S2MI output contains `formatVersion: 1` and `mapInfo` (no `summary` or `mapHeader`).
It includes identifiers, raw packed version, name and original name bytes, header
handle, raw map size and clocks, main locale, stored flags, and consumed root bytes.
Author toon name/handle, profile record address, labels and cluster parent/children
use the same complete BSN value shape as the header's structured sections.
Missing values and duplicate entries remain intact. Linked headers are not fetched.

`mapInfo.trailingBytes` is always present as Base64, empty (`""`) without a suffix.
`--raw` additionally includes `mapInfo.raw`, the complete decoded root, and
`mapInfo.inputBytes`, the entire original file as Base64. `raw.wireBytes` excludes
any suffix; appending `trailingBytes` reconstructs `inputBytes` exactly.
`consumedBytes` counts only the root. Ordinary output omits `raw` and `inputBytes`;
redundant nested `raw` projections remain omitted in both modes.

All formats share the following scalar conventions:

- Arbitrary-precision integers are decimal **strings**, avoiding precision loss
  in JSON consumers. Ordinary counts and offsets remain JSON numbers.
- FourCC values are exactly four Latin-1 characters, with NULs escaped in JSON.
- Byte buffers (including wire bytes and localization handles) are Base64.
- Missing values are `null`; empty slots and repeated statistics are retained.
- Non-finite raw floating-point values use `"NaN"`, `"Infinity"`, or `"-Infinity"`.

Clocks are not converted to dates or seconds, and localization references are
not resolved or downloaded. Embedded map filenames are not localized titles.
This source build follows the bundled library's support
limits: pinned build-96921 schema, offline parsing, and no inferred player names
or game-specific interpretation. Existing JSON properties and scalar conventions
are stable in formatVersion 1. Additive properties are permitted in minor releases;
consumers must ignore unrecognized properties. Breaking output changes require
a new format version and a new package major version before becoming the default.

## Build from source

From the repository root, run the CLI directly or build a local package:

```powershell
dotnet run --project src/Sc2Depot.Cli -- match.s2gs
dotnet run --project src/Sc2Depot.Cli -- map.s2mh
dotnet run --project src/Sc2Depot.Cli -- map.s2mi
dotnet pack src/Sc2Depot.Cli -c Release -o artifacts/cli-packages
```

Use the isolated package verification below to test a locally built package
without resolving the published version from NuGet.

## Package verification

After a Release solution build, run:

```powershell
pwsh -NoProfile -File tools/cli-smoke/verify.ps1
```

This packs the tool, installs from an isolated local feed into a fresh tool path
and package cache, and exercises the installed command against seven real summaries,
four real map headers, four real map-information files, four matchmaker headers,
eight S2QL tables, raw export, binary stdin,
legacy suffix preservation, case-insensitive extensions,
explicit format overrides, help/version, and failure exit codes. CI runs it on
Windows and Linux. It does not publish or install a global tool.

## S2QH matchmaker-header export (S15)

S2QH output uses `{ "formatVersion": 1, "matchmakerHeader": { ... } }`.
It includes queue region/ID/version, program and premade-team FourCCs, team counts,
stored flags, unresolved name/short-name/description references, locale/file slots,
map entries with complete links/deltas, tags, definition handles, visual files,
and stored tournament/commander configurations. Integers use decimal strings;
FourCCs retain NULs; bytes use base64. Missing values remain null.

`--raw` adds `matchmakerHeader.raw`, including every configuration field, unknown
value, missing-field record, exact span and original wire byte. Its root
`wireBytes` reconstructs the complete original input. Raw floating-point fields
use the existing JSON convention (finite numbers or named nonfinite strings);
wire bytes preserve exact IEEE bits. Ordinary output omits the complete root.

S2QL handles remain unresolved by default. S16 adds the opt-in local resolution
below. Stored active/tournament settings are not live service state.
Only plain BSN is supported; all suffixes and additional roots are rejected.
`--strict` enables pinned schema bounds; `--allow-legacy-trailing-byte` remains
S2MI-only and is a usage error with S2QH. See [the API contract](https://github.com/ipax77/Sc2Depot.NET/blob/main/docs/MATCHMAKER_HEADERS.md).

## S2QL localization for matchmaker headers (S16)

```powershell
sc2depot --s2ql-directory ./locales --locale deDE --locale enUS queue.s2qh > queue.json
```

Supply a flat directory containing `<lowercase-sha256>.s2ql` files named by the
header's original handles. `--s2ql-directory` is accepted once and requires at
least one `--locale`; both options require S2QH. Repeat `--locale` in fallback
order, using exactly four ASCII letters/digits with the original case. No locale
is implicit. These options also work with `--format s2qh -`, `--raw`, `--compact`
and `--strict`. There is no standalone S2QL JSON format selector.

The export adds a top-level `localizedStrings` object with `name`, `shortName`
and `description`. Each contains `reference`, `text`, `locale` and `file`, with
original indices and hashes. Missing references are null; unresolved references
retain their IDs with null text/source. Empty strings remain resolved. All
existing `matchmakerHeader` properties and raw bytes are unchanged. Without
these options, the JSON shape is unchanged.

Only referenced files are opened, with successful and missing loads cached for
the export. Missing files and IDs allow fallback; malformed/zero/wrong-usage
handles never cause filesystem access. No recursive cache search, downloads or
automatic fallback occur. The CLI checks SHA-256 against the handle and limits
each file to 16 MiB before parsing with the library's 4 Mi-character/65,536-entry
limits. XML locale attributes are preserved but do not override the header's
selected locale. Game markup remains text, including escaped `<n/>` and newlines.

Invalid option combinations are exit 2. A missing/inaccessible directory,
unreadable file, hash mismatch, malformed XML or exhausted limit is exit 1, with
diagnostics on stderr and no partial JSON on stdout. Missing individual files
alone are not errors. `--strict` still applies only to the BSN header; XML resource
limits and validation always apply.
