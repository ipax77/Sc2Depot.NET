# CLI formatVersion 1 contracts

These are application output snapshots reviewed for the 1.0 candidate on
3 December 2026. They are not independent reference-decoder expectations and
do not establish new game/schema compatibility. Original fixtures, provenance,
licenses and Python reference baselines remain unchanged under `samples/`.

`JsonContractTests` drives the CLI through binary stdin in ordinary/raw and
compact/indented modes. Complete JSON trees are compared: object property order
and whitespace are ignored; properties, values, scalar kinds, nulls and array
positions must match. Expected files are read-only during tests. On mismatch,
actual output is written to the ignored test build's `ContractActual/` directory.

| Snapshot stem | Input / purpose |
| --- | --- |
| `summary` | `SummaryWireFixture.Payload`: large/signed integers, FourCCs, missing/unknown data, player slots and raw roots |
| `statistics` | `StatisticsWireFixture.Create`: duplicate definitions/instances, empty slots, missing values and sample ordering |
| `map-header` | Preserved `b6e6d841…s2mh`: typed metadata, handles, structured sections and complete root |
| `map-info` | Preserved `0004e8a9…s2mi`: typed metadata, clocks, flags and input preservation |
| `legacy-map-info` | Preserved `5c16721e…s2mi`: explicit suffix byte `74`, raw root and whole-input reconstruction |
| `matchmaker` | Preserved `114b22a8…s2qh`: queue metadata, maps, floats and raw sections |
| `localized` | Same queue plus original hash-linked `enUS` S2QL: text and provenance |
| `unresolved` | Same queue with unavailable `zzZZ`: references retained, null text/provenance |

Each has an ordinary `.json` and `.raw.json` expectation. The test names contain
the complete original filenames. Initial outputs came from the existing CLI;
the scalar, raw-inclusion, suffix and localization facts were reviewed against
the documented contracts and existing reference/semantic tests. Future changes
require an explicit compatibility review; never refresh these to conceal a
failure. See [the workflow](../../../CONTRIBUTING.md#compatibility-review) and
[policy](../../../docs/COMPATIBILITY.md).
