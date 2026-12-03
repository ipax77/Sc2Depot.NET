# S08 localization fixtures

These four files are exact public EU-depot responses retrieved on 3 December
2026. [manifest.json](manifest.json) records their URLs, sizes, SHA-256s, complete
handles, and original locale/file indices in the existing summary
`25639752cdd284290d9178e4ea1cc5f037c8356c1f24a407140780ce01e35cbd.s2gs`.

The selected files cover English slots 0, 3, 12 and German slot 0. They include
built-in score labels, unit/event labels, and the Direct Strike map title. This
is a deliberately partial localization set: missing files and zero slots remain
unresolved or use caller-selected fallback. The files are third-party game data,
not project-authored content or relicensed under this repository's MIT license.
They are test inputs, not runtime resources or package content.

`.gitattributes` marks S2ML as binary so Git preserves depot line endings and
hashes. Do not reformat these files. Every string is compared with separately
recorded expectations in `../views/expected.json`. The offline command
`python -B tools/reference/verify_views.py` verifies hashes, source slots, and
agreement between Python ElementTree and the unchanged pinned reference loader.
