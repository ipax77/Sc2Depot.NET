# Repository guidance for coding agents

## Start here

- Repository: `Sc2Depot.NET` at `https://github.com/ipax77/Sc2Depot.NET`.
  Library package/namespace: `Sc2Depot`. CLI package: `Sc2Depot.Cli`;
  command: `sc2depot`. The solution is `Sc2Depot.NET.slnx`.
- Read [CONTRIBUTING.md](CONTRIBUTING.md) for the project layout and validation commands.
- Use [docs/roadmap.md](docs/roadmap.md) for implementation progress; keep slice IDs
  stable and mark work complete only when its completion criteria pass.
- Consult the relevant API/format contract in `docs/` before changing parser behavior.
  Keep the GitHub README focused on users; put engineering details in the contributor
  guide and research or evidence in the appropriate document under `docs/`.

## Architecture and data fidelity

- Keep the runtime library offline and independent of Python, dsstats, network
  access, credentials, databases, and an installed StarCraft II client.
- Keep JSON export in the separate CLI. Network fetching and authentication are
  caller responsibilities.
- Preserve original slots, raw clocks, unknown values, repeated statistic keys,
  and complete raw data. Do not silently infer labels, units, identities, or commanders.
- Keep schema strictness separate from mandatory resource limits. The embedded
  build-96921 schema is the current policy; broader support needs evidence.
- Preserve caller stream ownership on success and failure.

## Quality and verification

- Follow `.editorconfig` and `Directory.Build.props`: .NET 10, nullable references,
  analyzers, style enforcement, and warnings as errors. Document public APIs with
  XML comments. Analyzer exceptions must be narrow and explained.
- Implementation changes require a clean Release build and relevant MSTest tests.
  Use the full validation commands in [CONTRIBUTING.md](CONTRIBUTING.md#build-and-validate)
  when the change affects the wider solution or packaging. For documentation-only
  edits, verify links and examples against the implementation.
- Compare benchmarks when changing parsing paths. Keep generated output under
  ignored artifacts and avoid performance claims unsupported by repeatable results.
- Keep .NET tests offline: do not download fixtures, invoke Python, or regenerate
  expectations as part of tests. Run Python reference verification separately.
- Preserve fixture bytes, hashes, provenance, pinned reference sources, and licenses.
  Baseline regeneration is an explicit, reviewed reference-tooling operation.
- Distinguish structural agreement, independent implementation checks, and semantic
  evidence. Synthetic tests do not establish compatibility with untested real games.
- Update API documentation and relevant roadmap evidence with behavior changes.

## Packaging

- The library package uses `docs/PACKAGE_README.md`; the CLI package uses
  `docs/CLI.md`. The root README is the GitHub landing page.
- Follow [release readiness and policy](docs/RELEASE_READINESS.md). Package checks
  build local artifacts; publication is a separate manual decision.
