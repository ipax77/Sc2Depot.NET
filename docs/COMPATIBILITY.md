# Compatibility policy for 1.x

This policy applies to `Sc2Depot` and `Sc2Depot.Cli` starting with 1.0.0.
It defines the contract for the prepared release; it does not mean that a package
has been published. See [release status](RELEASE_READINESS.md).

## Library API

Within 1.x, existing documented public types and members remain source and binary
compatible for supported .NET callers. Names, parameter names (including named
arguments), signatures, optional defaults, nullability, and record constructors
and deconstruction are part of the reviewed contract. Removing or renaming an
API, changing its type, or making a formerly valid call ambiguous requires a new
major version. New APIs may be added in minor releases after compatibility review;
an additive overload is not automatically source compatible. Deprecation uses
documentation and non-error warnings before any removal in a later major release.

1.x retains .NET 10 support. Additional targets may be added; dropping the
net10.0 target requires a major release. Runtime parsing remains offline, without
Python, game installation, network access, credentials or runtime NuGet dependencies.

The documented behavior is part of the contract:

- Byte and stream entry points preserve input independence; caller-owned streams
  remain open on success and failure. Reads start at the current position.
- Original slots, ordered lists, repeated statistics, unknown values, missing
  values and complete raw bytes remain available. No identity, commander, label,
  epoch or clock-unit inference is silently introduced.
- Schema strictness is opt-in and separate from mandatory resource limits.
  Existing option defaults and the default pinned build-96921 schema/catalogs
  remain stable. New schema selection or interpretations must be explicit opt-ins
  unless introduced in a new major version.
- Documented argument, malformed-data and resource-limit exception categories,
  resolver exception propagation, localization order and unresolved-reference
  behavior remain stable. Exact exception messages, stack traces and internal
  implementation details are not contracts.
- S2MI's single-byte legacy suffix remains an explicit opt-in, with the original
  suffix preserved; the other plain-BSN readers reject trailing data.

Patch releases may correct behavior that violates these documented contracts.
Security/resource-exhaustion fixes may reject previously accepted unsafe input;
release notes must identify the changed acceptance or limit and caller impact.
This exception does not permit unrelated schema or semantic changes. Performance,
allocation totals and process peak memory are not stable guarantees.

## CLI and JSON

Within 1.x, existing command options, format/extension selection, binary stdin,
stdout/stderr roles and exit codes remain compatible: `0` success, `1`
input/parse/output failure, `2` usage error. New options/formats may be added in
minor releases. Help layout, diagnostic wording and JSON whitespace/property
order are not stable. The tool reports its package version with `--version`.

`formatVersion: 1` is independent of the package version. Existing envelope and
property names, JSON scalar kinds, null-versus-absent behavior, array ordering,
duplicate preservation, and ordinary/raw inclusion rules are stable. Integers
of arbitrary precision remain decimal strings; byte buffers remain Base64;
FourCCs retain all four Latin-1 characters; non-finite floats retain their named
string representation. Values continue to follow the documented parser contracts.

Additive JSON properties and new format envelopes are allowed in minor releases
after review. Consumers must ignore unrecognized properties. Removing or renaming
fields, changing types/meaning or array ordering, or changing null/raw conventions
requires a new `formatVersion`; making such output the default requires a new
package major version. An explicitly selected future format version can be added
without changing version 1. Existing input failures must not produce partial JSON
before serialization; output-device failures can still interrupt a write.

## Evidence and safeguards

Stable API does not mean universal SC2 compatibility. The [support matrix](SUPPORTED_CASES.md)
defines the verified files, dialects and limits. Structural agreement, independent
implementation checks and semantic evidence remain distinct. Broader build/game
coverage, ZpmC-wrapped map records, schema discovery, encoding and network adapters
are not prerequisites for this scoped release.

`src/Sc2Depot/PublicAPI.Shipped.txt` freezes the reviewed 1.0 candidate, including
nullable annotations; the analyzer's conventional filename does not claim NuGet
publication. `PublicAPI.Unshipped.txt` tracks reviewed future additions. Build-time
public API diagnostics are errors. Never remove old entries or add `*REMOVED*`
markers to bypass the 1.x promise. The analyzer is a private development dependency
and is excluded from package runtime dependencies and contents.

`tests/Sc2Depot.Tests/Contracts/` contains reviewed JSON snapshots. Tests compare
complete JSON values while ignoring whitespace/object property order, exercising
all four formats, raw mode, scalar edge cases, statistics, legacy suffixes, and
resolved/unresolved S2QL output. These tests deliberately flag additive changes
too, so a reviewer must decide whether to approve an addition or version a break.
Existing fixture, error, resource and ownership tests protect behavior that an API
inventory cannot capture. See [contributor workflow](../CONTRIBUTING.md#compatibility-review).
