"""Generate and verify offline S2GS reference fixtures with the pinned Python decoder."""

import sys

if sys.version_info < (3, 13):
    sys.exit("Python 3.13 or newer is required; use python, not the legacy py launcher.")
if not __debug__:
    sys.exit("Run without -O: upstream self-tests use assertions.")

import argparse
import hashlib
import json
import os
from pathlib import Path
import struct
import subprocess
import zlib

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
UPSTREAM = HERE / "upstream"
SAMPLES = ROOT / "samples"
EXPECTED = SAMPLES / "reference"
ACTUAL = ROOT / "artifacts" / "reference"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def json_bytes(value):
    return (json.dumps(value, ensure_ascii=False, sort_keys=True, indent=2,
                       allow_nan=False) + "\n").encode("utf-8")


def verify_upstream():
    lock = json.loads((HERE / "upstream.lock.json").read_text(encoding="utf-8"))
    for entry in lock["files"]:
        data = (UPSTREAM / entry["path"]).read_bytes().replace(b"\r\n", b"\n")
        header = ("blob %d\0" % len(data)).encode("ascii")
        actual = hashlib.sha1(header + data).hexdigest()
        require(actual == entry["gitBlobSha"], "Upstream file changed: " + entry["path"])
    return lock


def selftests():
    temp = ACTUAL / "tmp"
    temp.mkdir(parents=True, exist_ok=True)
    env = dict(os.environ, TEMP=str(temp), TMP=str(temp), TMPDIR=str(temp),
               PYTHONUTF8="1", PYTHONDONTWRITEBYTECODE="1")
    for script in ("bsn_versioned", "s2gs_summary", "bnet_cache", "map_titles"):
        result = subprocess.run(
            [sys.executable, "-B", str(UPSTREAM / "scripts" / (script + ".py")), "--selftest"],
            cwd=ROOT, env=env, capture_output=True, encoding="utf-8", check=True)
        print("%s: %s" % (script, result.stdout.strip()))


def payload_for(sample):
    path = SAMPLES / sample["file"]
    data = path.read_bytes()
    require(hashlib.sha256(data).hexdigest() == sample["sha256"] == path.stem,
            "Sample hash mismatch: " + path.name)
    require(len(data) == sample["bytes"], "Sample size mismatch: " + path.name)
    magic, version, size = struct.unpack("<4sIQ", data[:16])
    require(magic == b"ZpmC" and version == 0, "Invalid ZpmC header: " + path.name)
    require(0 < size <= 16 * 1024 * 1024, "Unexpected inflated size: " + path.name)
    decoder = zlib.decompressobj()
    payload = decoder.decompress(data[16:], size + 1)
    require(len(payload) == size and decoder.eof and not decoder.unused_data
            and not decoder.unconsumed_tail, "Invalid compressed payload: " + path.name)
    return path, payload


class UnavailableStrings:
    """Explicitly resolve no files: no network, installed game, or local cache access."""

    def read(self, sha, usage, region):
        return None


def decode(sample, bsn, summary):
    path, payload = payload_for(sample)
    decoded = bsn.decode_file(str(path), strict=True)
    namespace, types = bsn.MULTI_ROOT["s2gs"]
    schema = bsn.schema_for(bsn.DEFAULT_BUILD, namespace)
    pos, spans = 0, []
    # Check consumption explicitly: upstream's multi-root branch does not use --strict.
    for index, root in enumerate(decoded["$roots"]):
        name = types[min(index, len(types) - 1)]
        tid = schema.type_id(name)
        node, end = bsn.parse_typed(schema, payload, tid, pos)
        require(pos < end <= len(payload), "Invalid root boundary: " + path.name)
        require(root["$type"] == name, "Unexpected root type: " + path.name)
        require(bsn.emit(node) == payload[pos:end], "Raw roundtrip failed: " + path.name)
        require(bsn.from_json(schema, root["value"], tid) == payload[pos:end],
                "Named JSON roundtrip failed: " + path.name)
        spans.append({"type": name, "offset": pos, "end": end})
        pos = end
    require(len(spans) >= 3 and pos == len(payload), "Incomplete roots: " + path.name)
    locales = (decoded["$roots"][0]["value"].get("m_workingSet") or {}).get("m_locales")
    strings = summary.Strings(locales, UnavailableStrings(), ("enUS",))
    analysis = summary.analyze(decoded["$roots"], strings)
    region = {1: "US", 2: "EU"}[sample["regionId"]]
    summary.apply_map_title(analysis, {}, region, ("enUS",))
    # Same views as upstream --json; deliberately no game-data label or map-table lookup.
    semantic = {key: analysis[key] for key in (
        "map", "mapHandle", "mapSource", "endTime", "endTimeUtc", "instance", "speed",
        "simulationTime", "players", "undefinedValueKeys")}
    semantic.update(file=path.name, top=summary.view_top(analysis, 10),
                    score=summary.view_score(analysis), build=summary.view_build(analysis),
                    graphs=summary.view_graphs(analysis), unresolvedStringFiles=len(strings.missing))
    info = {"label": sample["label"], "file": path.name, "sha256": sample["sha256"],
            "inflatedBytes": len(payload), "consumedBytes": pos, "roots": spans,
            "rawRoundtrip": True, "namedJsonRoundtrip": True,
            "unresolvedStringFiles": len(strings.missing)}
    return decoded, semantic, info


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--update", action="store_true", help="replace the checked-in expected outputs")
    args = parser.parse_args()
    lock = verify_upstream()
    print("Python %s; reference %s" % (sys.version.split()[0], lock["revision"]), flush=True)
    selftests()
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(UPSTREAM / "scripts"))
    import bsn_versioned as bsn
    import s2gs_summary as summary

    samples = json.loads((SAMPLES / "manifest.json").read_text(encoding="utf-8"))["samples"]
    outputs, records = {}, []
    for sample in samples:
        decoded, semantic, info = decode(sample, bsn, summary)
        for suffix, value in (("structure", decoded), ("summary", semantic)):
            name = sample["sha256"] + "." + suffix + ".json"
            outputs[name] = json_bytes(value)
        records.append(info)
        print("%s: %d roots, %d/%d bytes, both roundtrips OK; %d unresolved enUS string files" % (
            sample["label"], len(info["roots"]), info["consumedBytes"], info["inflatedBytes"],
            info["unresolvedStringFiles"]))
    outputs["manifest.json"] = json_bytes({
        "formatVersion": 1, "upstream": lock, "locale": "enUS",
        "localization": "unresolved; no external files or caches",
        "outputs": {name: hashlib.sha256(data).hexdigest() for name, data in outputs.items()},
        "samples": records})
    # Only publish outputs after all decodes and roundtrips succeed.
    ACTUAL.mkdir(parents=True, exist_ok=True)
    if args.update:
        EXPECTED.mkdir(parents=True, exist_ok=True)
    mismatches = []
    for name, data in outputs.items():
        (ACTUAL / name).write_bytes(data)
        expected = EXPECTED / name
        if args.update:
            expected.write_bytes(data)
        elif not expected.is_file() or expected.read_bytes() != data:
            mismatches.append(name)
    if mismatches:
        print("Reference mismatch (actual files in artifacts/reference):\n  " + "\n  ".join(mismatches),
              file=sys.stderr)
        return 1
    print("%s %d reference outputs." % ("Updated" if args.update else "Verified", len(outputs)))
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (ValueError, OSError, subprocess.CalledProcessError) as error:
        print("Reference check failed: %s" % error, file=sys.stderr)
        if isinstance(error, subprocess.CalledProcessError):
            print(error.stdout or "", file=sys.stderr)
            print(error.stderr or "", file=sys.stderr)
        sys.exit(1)
