# Quick Python/.NET comparison

From the repository root on Windows, with development packages already restored:

```powershell
dotnet build benchmarks/Sc2GameSummary.Benchmarks -c Release --no-restore
python -B tools/performance/compare.py
```

This compares the unchanged pinned `bsn_versioned` / `s2gs_summary` Python
reference with the current Release library on the same Direct Strike and co-op
inputs. Source and fixture hashes are checked before measurement. No downloads
or Python packages are needed. Output is written to ignored
`artifacts/benchmarks/python-comparison/results.json`.

- `structure`: in-memory container inflation and schema-aware decoding of every
  root, with the entire structural tree retained until the operation returns.
  Python directly calls the reference `parse_typed`; it does not additionally
  convert nodes to JSON-shaped dictionaries in this mode.
- `views`: inflation, decoding and each implementation's score/graph/build views.
  Python uses the reference's required named dictionaries, `analyze`, `view_score`,
  `view_graphs`, and `view_build`. .NET uses the public parser and `CreateViews`.
  Neither serializes JSON text or loads S2ML. These are similar application
  workflows, not identical output contracts: .NET retains lossless typed models,
  while Python's semantic projection has different filtering and alias behavior.

Each runtime/mode/fixture runs in a separate process, verifies root consumption
and expected build-event counts before timing, then performs five warmups and
seven timed batches of five operations. Two passes reverse runtime and fixture
order; the result is the median of 14 per-batch means (70 timed operations).
Process startup, file I/O, imports and schema loading are excluded. Both runtimes
use their normal garbage collection; no forced collections or tracing are timed.

The orchestrator pins itself and child processes to the first allowed logical
CPU to reduce hybrid-core scheduling differences. .NET child affinity is checked.
`DOTNET_TieredCompilation=0` requests optimized JIT compilation from the start;
this short experiment is not a measurement of default-tiering startup behavior.
Workers run sequentially. Avoid builds, tests and other heavy work during timing.

This is a quick timing comparison, not BenchmarkDotNet/pyperf statistical analysis,
multi-core throughput, a memory comparison, or a regression threshold. Full
BenchmarkDotNet workloads remain available through the benchmark project's normal
CLI. See [recorded results](../../docs/BENCHMARKS.md#pythonnet-quick-comparison--3-december-2026).
