# BSN decoder contract (S04–S05)

The internal `BsnSchema`, `BsnDecoder`, and node types implement one-value decoding
against an explicit catalog. `S2gsStructuralReader` drives the complete S2GS root
sequence, and tests compare its trees directly with the saved structural JSON.
The public S06 parser and typed/raw views are described in [TYPED_SUMMARIES.md](TYPED_SUMMARIES.md).
The S11 [map-header parser](MAP_HEADERS.md), added in 1.0, uses `S2mhStructuralReader`
to read one plain-BSN root from the base catalog and reject trailing bytes.

## Schema selection and distribution

`BsnSchema.LoadPinned()` selects `Battlenet_Client` from the unchanged build-96921
bundle; `LoadPinned("Battlenet")` selects the other catalog. Selection is explicit,
not inferred from a container header or a type ID. The bundle and its original MIT
notice are embedded in the runtime assembly. No runtime source file, Python,
network, installed client, or additional NuGet dependency is required. The source
revision and license are recorded in [third-party notices](../THIRD-PARTY-NOTICES.md).

The loader indexes type IDs, names, member tags, and enum aliases. `DynArray` in
this dump means indirection, not a counted wire array; it resolves to the concrete
type without consuming bytes. Missing references, alias cycles, duplicate IDs or
member tags/names, unsupported kinds, and invalid bounds are rejected. Recursive
concrete types remain valid and are constrained while decoding. Numeric TypeInfo
`tag` properties are not wire tags; the decoder maps each resolved kind to its
wire tag explicitly. The internal `Load` helper also accepts a trusted schema
bundle for synthetic tests and future explicit schema selection.

## Wire values and preservation

Each decoder maintains a cursor and cumulative work budget across `ReadValue`
calls. `ReadRawValue` uses the same grammar and limits without a known type. Known
types must match their wire tag in both bounds modes. Struct keys must be strictly
increasing, including unknown keys. Optional presence and typed Bool values must
be zero or one. Unknown values are recursively retained rather than discarded.

Varints use sign and magnitude, with six magnitude bits in the first byte and
seven in subsequent bytes. Values use `BigInteger`, preserving full unsigned
64-bit values without signed overflow. Integer bounds do not shift stored values
by their base. Counts and lengths reject the sign bit, including negative zero.
Signed negative zero and non-minimal vints are accepted; their wire bytes survive.

Nodes carry the concrete schema type (or null for generic values), wire tag,
absolute `[Offset, End)` span, original wire bytes, and decoded value:

| Wire kind | Node value |
| --- | --- |
| Array | Child nodes in original order |
| Struct | Present tagged fields plus a separate list of missing schema fields |
| Choice | Numeric variant tag, optional known name, child node |
| Optional | Child node or null for explicit absence |
| Int | `BigInteger` |
| Enum | Numeric value plus the first matching alias name, or null for an unknown value |
| Bool / generic byte | Original byte; typed Bool requires 0 or 1 |
| Blob / String / AsciiString / FourCC | Original bytes |
| BitArray | Bit count and original bytes, including unused padding bits |
| Real32 / Real64 | IEEE float/double decoded big-endian, with original bits retained in wire bytes |
| Unknown 4-/8-byte value | Original bytes, without guessing its meaning |
| Null | Null with a zero-length byte span |

All byte views borrow the caller's memory. Keep that memory unchanged while using
the decoder or returned nodes. Float NaN payloads, invalid text bytes in lenient
mode, FourCC NULs, unknown enum values, and unknown field tags remain recoverable.

Known Null values consume **no wire bytes**, including inside choices, arrays,
optionals, and struct fields. A generic decoder cannot infer an unknown variant's
zero-byte payload. It attempts an ordinary tagged value and fails if that value
is missing or malformed; it does not guess where a following field begins.

## Absence and defaults

The pinned JSON bundle contains no per-field default values. Although the
[upstream format notes](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/blob/47a4ad3951e36a66ecd78c12b98e0fd24a61e49f/bsn-versioned.md)
describe client defaults, they cannot be recovered from this bundle. Missing
fields therefore remain explicit `BsnMissingField` records with an unresolved
default. They are distinct from a present Optional containing null, a present
zero integer, and a present Null-kind field. No recursive zero/default tree is
invented, even for recursive schema types.

Internal callers can provide an explicit map from concrete struct type ID and
field tag to a previously decoded node from the same schema and field type. The
decoder snapshots the map and attaches those trusted defaults only to missing
field records. Present fields take precedence. Defaults do not consume input or
become serialized fields; their nodes retain their own source bytes and offsets.
Supplied default nodes are trusted configuration, not reparsed or recursively
charged to the current input's budget. Authentic client defaults still need
separate evidence before typed summary models apply them.

## Schema bounds and resource limits

`strictSchemaBounds` defaults to false for compatibility with the preserved Python
reference. Enabling it checks numeric values/choice tags, array and bit counts,
blob/ASCII byte lengths, and UTF-8 Unicode scalar counts against declared bounds.
It also rejects malformed UTF-8 and non-ASCII bytes in the corresponding string
kinds. Unknown enum/choice names are still retained when their numeric values fit
the bounds. This option is bounds validation, not a claim of full game-client
semantic equivalence. In particular, struct bounds describe field tags rather
than serialized field counts and do not prohibit future unknown fields.

Resource limits always apply, independently of schema bounds:

| Limit | Default |
| --- | ---: |
| Input bytes | 16 MiB |
| Nesting depth (root is depth 0) | 64 |
| Nodes plus missing-field records, across all reads | 1,000,000 |
| Elements/fields per collection, including missing fields | 1,000,000 |
| Bytes per blob/string/bit-array storage | 16 MiB |
| Bytes per varint | 10 |

Counts and remaining node capacity are checked before allocating collection
arrays. Zero-byte Null elements still consume node budget. Fixed-width reads and
blob slices check remaining input. Depth and varint limit settings have hard
ceilings of 128 to avoid unsafe recursion or unbounded integer growth; other
settings can be changed explicitly by internal callers. Memory exhaustion remains
a normal runtime failure if callers choose limits unsuitable for their process.

Malformed data and exceeded limits throw `InvalidDataException` with a byte
offset. Invalid decoder configuration/type IDs throw argument exceptions; invalid
schema definitions throw `InvalidDataException`. On decode failure, discard the
decoder: its cursor/budget is not rolled back. Successful one-value reads do not
require end-of-input; the complete root-sequence reader does.

## Complete S2GS sequence (S05)

`S2gsStructuralReader.Read` validates and inflates one complete ZpmC container,
then decodes its entire payload. `ReadPayload` accepts already inflated memory.
Both use the pinned `Battlenet_Client` catalog and resolve the root types by name:
Summary::Data, Result::DefinitionListContainer, Result::PlayerListContainer,
then zero or more Result::InstanceListContainer roots until end-of-input.
The first three roots are mandatory. The current corpus has twelve instance
lists, but their count is not hard-coded or interpreted as a player count.

The returned `S2gsStructure` retains the payload, ordered roots, and consumed byte
count. Root and nested node offsets are relative to the inflated payload. `Read`
retains an owned inflated buffer; `ReadPayload` and its nodes borrow caller memory,
which must remain unchanged. No schema defaults or game semantics are invented.

One decoder shares its work budget across all roots; the root list is consequently
bounded by the node budget. The input byte limit is also the inflation limit,
checked before allocating that buffer. The compressed-container limit is separate
and defaults to 16 MiB. Schema bounds remain optional and resource limits always
apply. Incomplete mandatory roots, malformed/truncated later roots, and invalid
trailing bytes throw `InvalidDataException`; no partially decoded result escapes.

BSN roots carry no type identifier or sequence terminator. A trailing valid
instance-list encoding is another root. Likewise, truncation exactly at an
instance boundary cannot be detected from BSN alone; the ZpmC length/checksum and
the independent fixture boundary/count expectations provide additional checks.
Structs with the same wire shape cannot be distinguished by their intended name.

## Validation boundary

Synthetic MSTest coverage includes integer extremes, endian handling, exact byte
spans, truncated values, all wire kinds, aliases, optional/field absence, supplied
defaults, known Null choices, unknown nested fields and variants, invalid tags and
ordering, and resource limits in both bounds modes. The real pinned Watcher
variant is also exercised synthetically, and the embedded schema's SHA-256 is
checked. The separate Python reference check still validates the preserved corpus.
S05 compares every serialized value in all five C# trees to the unchanged named
JSON baselines, with exact root names, spans, and total consumption. The test-only
comparator handles arrays, structs, choices, optionals, enum names/numbers, byte
representations, and scalars without regenerating reference output. Every visited
node's wire bytes match its payload slice. Separate sequence tests cover missing
mandatory roots, varying instance counts, invalid suffixes, truncation inside each
real root, and cumulative budgets. This establishes structural agreement for the
current corpus, not independent correctness of semantic views or unrepresented
historical/observer cases. See [full-decoding benchmarks](BENCHMARKS.md).
