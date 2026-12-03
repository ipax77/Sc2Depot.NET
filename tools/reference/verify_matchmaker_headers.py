"""Verify preserved S2QH inputs and structural baselines offline with the pinned reference."""

import argparse
import hashlib
import json
from pathlib import PurePosixPath
import sys

from run import ROOT, UPSTREAM, json_bytes, require, verify_upstream


CATALOG = "Battlenet_Client"
ROOT_TYPE = "Battlenet::MatchMaker::Header"
LABELS = {"eu-smallest", "us-large-map-pool", "commander-settings", "eu-tournament"}


def reference_identity(lock):
    files = {entry["path"]: entry["gitBlobSha"] for entry in lock["files"]}
    return dict(repository=lock["repository"], revision=lock["revision"], schemaBuild=lock["schemaBuild"],
                catalog=CATALOG, rootType=ROOT_TYPE,
                decoderGitBlobSha=files["scripts/bsn_versioned.py"],
                schemaGitBlobSha=files["data/bsn-versioned-schema-96921.json"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--update", action="store_true", help="Explicitly write only this corpus's reference baselines.")
    args = parser.parse_args()
    identity = reference_identity(verify_upstream())
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(UPSTREAM / "scripts"))
    import bsn_versioned as bsn

    directory = ROOT / "samples" / "matchmaker-headers"
    manifest = json.loads((directory / "manifest.json").read_text(encoding="utf-8"))
    require(manifest["formatVersion"] == 1 and manifest["reference"] == identity, "S15 manifest identity")
    samples = manifest["samples"]
    require(len(samples) == len(LABELS) and {s["label"] for s in samples} == LABELS, "S15 inventory")
    require(len({s["file"] for s in samples}) == len(samples), "S15 duplicate file")
    require({p.name for p in directory.glob("*.s2qh")} == {s["file"] for s in samples}, "S15 binary inventory")
    schema = bsn.schema_for(identity["schemaBuild"], CATALOG)
    tid = schema.type_id(ROOT_TYPE)
    outputs, records = {}, []
    for sample in samples:
        filename, sha = sample["file"], sample["sha256"]
        require(len(sha) == 64 and all(c in "0123456789abcdef" for c in sha)
                and filename == sha + ".s2qh", "S15 hash-addressed filename")
        require(sample["sourceRelativePath"] == str(PurePosixPath(sha[:2], sha[2:4], filename)), "S15 cache path")
        data = (directory / filename).read_bytes()
        require(len(data) == sample["bytes"] and hashlib.sha256(data).hexdigest() == sha, "S15 input integrity")
        require(sample["encoding"] == "plain-bsn" and data[:1] == b"\x05", "S15 encoding")
        node, end = bsn.parse_typed(schema, data, tid)
        suffix = data[end:]
        require(not suffix, "S15 complete root consumption")
        value = bsn.to_json(schema, node, tid)
        require(bsn.emit(node) == data, "S15 raw roundtrip")
        require(bsn.from_json(schema, value, tid) == data, "S15 named roundtrip")
        observed = dict(handle=value["m_handle"], mapCount=len(value["m_maps"]))
        require(observed == sample["observed"], "S15 embedded metadata")
        output_name = sha + ".structure.json"
        content = json_bytes({"$roots": [{"$type": ROOT_TYPE, "value": value}]})
        outputs[output_name] = content
        records.append(dict(label=sample["label"], file=filename, sha256=sha, bytes=len(data), consumedBytes=end,
                            trailingHex=suffix.hex(), roots=[dict(type=ROOT_TYPE, offset=0, end=end)],
                            rawRoundtrip=True, namedJsonRoundtrip=True,
                            structure=dict(file=output_name, bytes=len(content), sha256=hashlib.sha256(content).hexdigest())))

    outputs["reference.json"] = json_bytes(dict(formatVersion=1, reference=identity, samples=records))
    present = {p.name for p in directory.glob("*.json")}
    allowed = set(outputs) | {"manifest.json"}
    require(present <= allowed if args.update else present == allowed, "S15 JSON inventory")
    actual = ROOT / "artifacts" / "reference" / "matchmaker-headers"
    actual.mkdir(parents=True, exist_ok=True)
    for filename, content in outputs.items():
        (actual / filename).write_bytes(content)
        if args.update:
            (directory / filename).write_bytes(content)
        else:
            require((directory / filename).read_bytes() == content, "S15 reference changed: " + filename)
    print("S15: four S2QH fixtures verified, including exact root consumption and both roundtrips.")


if __name__ == "__main__":
    main()
