# Third-party notices

The runtime assembly embeds the unchanged BSN schema
`tools/reference/upstream/data/bsn-versioned-schema-96921.json` from
sc2-arcade-watcher/sc2-file-format-docs, revision
`47a4ad3951e36a66ecd78c12b98e0fd24a61e49f`, build 96921. Its original license is
also embedded as `Sc2GameSummary.SchemaLicense.txt`. The pinned Python tooling
uses the same upstream license but is not part of the runtime library.

## Upstream schema and reference tooling

MIT License

Copyright (c) 2026 Talv <talv@sc2arcade.com> & sc2arcade.com contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

Game-data fixtures have separate provenance; see `samples/README.md`.

## Independent sc2reader verification sources

Development-only copies of `sc2reader/decoders.py`, `sc2reader/resources.py`, and
`test_s2gs/test_all.py` come from ggtracker/sc2reader revision
`382b19359d9031ffbc1efe3cda211c8a91fabd09`, under the MIT license,
Copyright (c) 2011–2013 Graylin Kim. The full unchanged notice is preserved in
[LICENSE.txt](tools/reference/sc2reader/LICENSE.txt), with Git blob hashes in
[the source lock](tools/reference/sc2reader/upstream.lock.json). These files are
not runtime dependencies and are not shipped in the library assembly/package.
The real summary and S2ML game-data provenance and limits are recorded in
[samples/build-order/README.md](samples/build-order/README.md) and
[samples/release-readiness/README.md](samples/release-readiness/README.md).
