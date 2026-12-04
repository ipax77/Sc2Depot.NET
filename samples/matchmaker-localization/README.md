# S16 matchmaker localization evidence

Eight unchanged S2QL files were copied from the local Battle.net cache on
3 December 2026. Selection is deterministic: the `deDE` and `enUS` file slot zero
referenced by each of the four preserved [S15 headers](../matchmaker-headers/README.md).
Every file's SHA-256 matches the original header handle. Acquisition timestamps,
source-relative cache paths, byte sizes, handles, and locale/file positions are
recorded in [manifest.json](manifest.json).

The source root was `%ProgramData%\Blizzard Entertainment\Battle.net\Cache`.
No cache access, client installation, downloads or Python are required by .NET
tests or runtime parsing. Original bytes are Git-marked binary. These are
third-party game-data fixtures; the repository MIT license does not establish a
license for them. Preserve their provenance and the reference sources' existing
[MIT notice](../../tools/reference/upstream/LICENSE-MIT).

All eight use lowercase `<locale locale="…">`, with three entries (IDs 0–2)
linked to name, short name and description. They include escaped `<n/>`, quotes,
German Unicode and multiline tournament descriptions. [expected.json](expected.json)
records every string using Python ElementTree's XML decoding, independently of
the .NET reader; its SHA-256 is pinned in the manifest. These new expectations
were created once for S16. Existing fixtures and baselines were not regenerated.

```powershell
python -B tools/reference/verify_matchmaker_localization.py
```

The verifier checks input/baseline hashes, exact header links, XML dialect and all
strings against both ElementTree and `s2gs_summary.load_s2ml` from the unchanged
pinned upstream snapshot. That function's entry-text extraction also handles
these S2QL files; its S2ML resolver is not used as evidence for S2QL resolution.
The verifier never rewrites baselines. This establishes text and link agreement,
not rendered-client semantics, live queue state or universal dialect support.
