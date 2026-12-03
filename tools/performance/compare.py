"""Quick paired warm-process Python/.NET comparison; run after a Release benchmark build."""

import argparse
import ctypes
import gc
import hashlib
import json
import os
from pathlib import Path
import platform
import statistics
import subprocess
import sys
import time
import zlib

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "reference"))
from run import UPSTREAM, verify_upstream


def pin_cpu():
    # Pin this orchestrator; Windows child processes inherit its affinity mask.
    if sys.platform != "win32":
        raise RuntimeError("This quick comparison currently requires Windows affinity control.")
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.GetCurrentProcess.restype = ctypes.c_void_p
    kernel.GetProcessAffinityMask.argtypes = [ctypes.c_void_p, ctypes.POINTER(ctypes.c_size_t), ctypes.POINTER(ctypes.c_size_t)]
    kernel.SetProcessAffinityMask.argtypes = [ctypes.c_void_p, ctypes.c_size_t]
    process, system = ctypes.c_size_t(), ctypes.c_size_t()
    handle = kernel.GetCurrentProcess()
    if not kernel.GetProcessAffinityMask(handle, ctypes.byref(process), ctypes.byref(system)):
        raise ctypes.WinError(ctypes.get_last_error())
    mask = process.value & -process.value
    if not kernel.SetProcessAffinityMask(handle, mask):
        raise ctypes.WinError(ctypes.get_last_error())
    return mask


def worker(args):
    verify_upstream()
    sys.path.insert(0, str(UPSTREAM / "scripts"))
    import bsn_versioned as bsn
    import s2gs_summary as summary

    data = Path(args.worker).read_bytes()
    schema = bsn.schema_for(bsn.DEFAULT_BUILD, "Battlenet_Client")
    types = bsn.MULTI_ROOT["s2gs"][1]
    strings = summary.Strings([], None, ())

    def decode(named=False):
        payload = zlib.decompress(data[16:])
        roots, position = [], 0
        while position < len(payload):
            name = types[min(len(roots), len(types) - 1)]
            tid = schema.type_id(name)
            node, position = bsn.parse_typed(schema, payload, tid, position)
            roots.append({"$type": name, "value": bsn.to_json(schema, node, tid)} if named else node)
        if position != len(payload):
            raise ValueError("Incomplete input consumption")
        return roots

    def views():
        roots = decode(named=True)
        analysis = summary.analyze(roots, strings)
        return roots, analysis, summary.view_score(analysis), summary.view_graphs(analysis), summary.view_build(analysis)

    assert len(decode()) == args.roots
    assert sum(map(len, views()[-1].values())) == args.events
    operation = decode if args.mode == "structure" else views
    for _ in range(5):
        operation()
    milliseconds = []
    for _ in range(7):
        start = time.perf_counter_ns()
        for _ in range(5):
            operation()
        milliseconds.append((time.perf_counter_ns() - start) / 5e6)
    return dict(runtime=platform.python_implementation() + " " + platform.python_version(),
                mode=args.mode, milliseconds=milliseconds, roots=args.roots, events=args.events,
                gcEnabled=gc.isenabled())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--worker")
    parser.add_argument("--mode", choices=["structure", "views"])
    parser.add_argument("--roots", type=int)
    parser.add_argument("--events", type=int)
    args = parser.parse_args()
    if args.worker:
        print(json.dumps(worker(args)))
        return

    affinity = pin_cpu()
    lock = verify_upstream()
    direct = json.loads((ROOT / "samples/manifest.json").read_text())["samples"]
    direct = next(item for item in direct if item["label"] == "eu-talv-example")
    coop = json.loads((ROOT / "samples/build-order/manifest.json").read_text())
    fixtures = [("Direct Strike", ROOT / "samples" / direct["file"], 15, 0, direct["sha256"]),
                ("Co-op", ROOT / "samples/build-order" / coop["file"], 17, 128, coop["sha256"])]
    dll = ROOT / "benchmarks/Sc2GameSummary.Benchmarks/bin/Release/net10.0/Sc2GameSummary.Benchmarks.dll"
    env = dict(os.environ, DOTNET_TieredCompilation="0", PYTHONDONTWRITEBYTECODE="1")
    runs = []
    for pass_index in range(2):
        for label, path, roots, events, digest in fixtures[::1 if pass_index == 0 else -1]:
            if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise ValueError("Changed fixture: " + label)
            for mode in ["structure", "views"]:
                for runtime in (["dotnet", "python"] if pass_index == 0 else ["python", "dotnet"]):
                    command = (["dotnet", str(dll), "--compare-python", str(path), mode, str(roots), str(events)]
                               if runtime == "dotnet" else [sys.executable, "-B", str(Path(__file__).resolve()),
                                   "--worker", str(path), "--mode", mode, "--roots", str(roots), "--events", str(events)])
                    result = json.loads(subprocess.run(command, env=env, cwd=ROOT, check=True, capture_output=True, text=True).stdout)
                    if runtime == "dotnet" and result["affinity"] != affinity:
                        raise ValueError("Child affinity differs")
                    result.update(fixture=label, implementation=runtime, passIndex=pass_index, sha256=digest)
                    runs.append(result)
                    print(f"Pass {pass_index + 1}: {label} {mode} {runtime}: {statistics.median(result['milliseconds']):.3f} ms", flush=True)
    rows = []
    for label, *_ in fixtures:
        for mode in ["structure", "views"]:
            row = dict(fixture=label, mode=mode)
            for runtime in ["python", "dotnet"]:
                values = [value for run in runs if run["fixture"] == label and run["mode"] == mode
                          and run["implementation"] == runtime for value in run["milliseconds"]]
                row[runtime] = dict(medianMs=statistics.median(values), minMs=min(values), maxMs=max(values))
            row["pythonOverDotnet"] = row["python"]["medianMs"] / row["dotnet"]["medianMs"]
            rows.append(row)
    output = ROOT / "artifacts/benchmarks/python-comparison"
    output.mkdir(parents=True, exist_ok=True)
    report = dict(platform=platform.platform(), affinityMask=affinity, tieredCompilation=False,
                  warmupOperations=5, batchesPerPass=7, operationsPerBatch=5, passes=2,
                  reference=lock, rows=rows, runs=runs)
    (output / "results.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(rows, indent=2))
    print("Report:", output / "results.json")


if __name__ == "__main__":
    main()
