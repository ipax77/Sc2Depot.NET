# S08 richer-view evidence

`synthetic.s2gs` is project-authored test data, not a recorded game. Its readable
`synthetic.structure.json` contains four roots: a two-slot summary (empty slot 0,
computer slot 1), seven definitions, the result-player list, and four instances.
Two VALUE statistics have two points each; two EVENT statistics have one event
each. Source event order is ID 9 then 10, while packed sequence order is 10 then 9.
The second event time is 53,247: Q12 shifting yields 12, deliberately distinct
from the Python tool's rounded fractional display (13.0).

The binary was authored with the pinned Python `bsn_versioned.from_json` encoder,
ordering struct members by ascending schema tag before encoding, then wrapping
the 399-byte payload in ZpmC. The separate verification command decodes it and
compares the complete structure, byte consumption, and raw roundtrip. Its content
hash is recorded in `expected.json`.

`expected.json` records every entry from the four real localization files,
localized score/graph views for their source Direct Strike summary, and
score/graph/build views for the synthetic summary. It was generated with the
unchanged pinned Python reference after removing its inferred alias/layout
labels from the real analysis, keeping only direct S2ML resolution. Existing S00
reference files were not changed. Default verification writes actual results
only under ignored `artifacts/reference`; `--update` is the explicit regeneration
operation. MSTest reads the preserved expectations offline without Python.

Synthetic reference agreement establishes the implementation's conversion
rules; real-game validation is now provided separately by the
[Oblivion Express fixture](../build-order/README.md), with all 128 events checked
against an independent decoder and the original sc2reader build-order method.
