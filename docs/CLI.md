# Sc2Depot CLI

`Sc2Depot.Cli` is an offline .NET tool for exporting StarCraft II `.s2gs`
game summaries to JSON. It requires the .NET 10 runtime; building and installing
with `dotnet tool` requires the .NET 10 SDK. Preview `0.1.0-preview.1` is
[published on NuGet](https://www.nuget.org/packages/Sc2Depot.Cli/0.1.0-preview.1).

Part of [Sc2Depot.NET](https://github.com/ipax77/Sc2Depot.NET). The installed
command is `sc2depot`; this preview exports S2GS summaries only.

## Install from NuGet

Install the published tool:

```powershell
dotnet tool install --global Sc2Depot.Cli --version 0.1.0-preview.1
sc2depot --help
```

To update an existing global installation to this version:

```powershell
dotnet tool update --global Sc2Depot.Cli --version 0.1.0-preview.1
```

The tool package bundles the library and embedded schema; installing the library
package separately is unnecessary.

## Usage

```text
sc2depot [--raw] [--compact] [--strict] [--] <file.s2gs|->
sc2depot --help
sc2depot --version
```

```powershell
sc2depot match.s2gs > match.json
sc2depot --raw --compact match.s2gs > match.raw.json
sc2depot -- --filename-starting-with-dashes.s2gs
```

Use `-` as the input path to consume a binary stream on standard input (for
example, `cat match.s2gs | sc2depot -` in a POSIX shell). The input must be binary,
not a shell's decoded text. One invocation reads exactly one summary.

JSON goes to stdout, diagnostics to stderr. Exit codes are `0` for success, `1`
for input/parse/output errors, and `2` for invalid command-line arguments.
`--compact` removes indentation. `--strict` enables the pinned schema's bounds
and string validation. The library's default resource limits always apply.
Malformed input is fully parsed before any JSON is written.

## JSON contract (preview)

The envelope contains `formatVersion: 1` and `summary`. The summary includes map
and instance metadata, raw clocks, every player slot, the separate result-player
list, statistic definitions and instances with every sample, localization file
references, and consumed inflated byte count. Shared raw properties and the
redundant statistics lookup index are omitted.

`--raw` additionally includes `summary.roots`: complete decoded values, unknown
fields, missing-field names, offsets, and original wire bytes. This can produce
substantially larger output. Numeric enum values and variant tags remain
available alongside their optional names.

- Arbitrary-precision integers are decimal **strings**, avoiding precision loss
  in JSON consumers. Ordinary counts and offsets remain JSON numbers.
- FourCC values are exactly four Latin-1 characters, with NULs escaped in JSON.
- Byte buffers (including wire bytes and localization handles) are Base64.
- Missing values are `null`; empty slots and repeated statistics are retained.
- Non-finite raw floating-point values use `"NaN"`, `"Infinity"`, or `"-Infinity"`.

Clocks are not converted to dates or seconds, and localization references are
not resolved or downloaded. This preview follows the bundled library's support
limits: pinned build-96921 schema, offline parsing, and no inferred player names
or game-specific interpretation. Export shape may evolve during preview.

## Build from source

From the repository root, run the CLI directly or build a local package:

```powershell
dotnet run --project src/Sc2Depot.Cli -- match.s2gs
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
and package cache, and exercises the installed command against the seven real
fixtures, raw export, stdin, help/version, and failure exit codes. CI runs it on
Windows and Linux. It does not publish or install a global tool.
