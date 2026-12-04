"""Verify preserved S2MI inputs and structural baselines offline with the pinned reference."""

import argparse
import hashlib
import json
from pathlib import PurePosixPath
import sys

from run import ROOT, UPSTREAM, json_bytes, require, verify_upstream


CATALOG = "Battlenet_Client"
ROOT_TYPE = "Battlenet::S2Map::Info"
LABELS = {"eu-official-mod", "cn-legacy-suffix", "eu-long-name", "eu-direct-strike"}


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

    directory = ROOT / "samples" / "map-info"
    manifest = json.loads((directory / "manifest.json").read_text(encoding="utf-8"))
    require(manifest["formatVersion"] == 1 and manifest["reference"] == identity, "S13 manifest identity")
    samples = manifest["samples"]
    require(len(samples) == len(LABELS) and {s["label"] for s in samples} == LABELS, "S13 inventory")
    require(len({s["file"] for s in samples}) == len(samples), "S13 duplicate file")
    require({p.name for p in directory.glob("*.s2mi")} == {s["file"] for s in samples}, "S13 binary inventory")
    schema = bsn.schema_for(identity["schemaBuild"], CATALOG)
    tid = schema.type_id(ROOT_TYPE)
    outputs, records = {}, []
    for sample in samples:
        filename, sha = sample["file"], sample["sha256"]
        require(len(sha) == 64 and all(c in "0123456789abcdef" for c in sha)
                and filename == sha + ".s2mi", "S13 hash-addressed filename")
        require(sample["sourceRelativePath"] == str(PurePosixPath(sha[:2], sha[2:4], filename)), "S13 cache path")
        data = (directory / filename).read_bytes()
        require(len(data) == sample["bytes"] and hashlib.sha256(data).hexdigest() == sha, "S13 input integrity")
        require(sample["encoding"] == "plain-bsn" and data[:1] == b"\x05", "S13 encoding")
        node, end = bsn.parse_typed(schema, data, tid)
        suffix = data[end:]
        require(suffix.hex() == sample["trailingHex"] and len(suffix) <= 1, "S13 exact suffix")
        value = bsn.to_json(schema, node, tid)
        require(bsn.emit(node) + suffix == data, "S13 raw roundtrip plus preserved suffix")
        require(bsn.from_json(schema, value, tid) + suffix == data, "S13 named roundtrip plus preserved suffix")
        info = value["InfoBase"]
        observed = dict(name=info["m_name"], mapId=info["m_handle"]["m_id"], rawVersion=info["m_handle"]["m_version"])
        require(observed == sample["observed"], "S13 embedded metadata")
        output_name = sha + ".structure.json"
        content = json_bytes({"$roots": [{"$type": ROOT_TYPE, "value": value}]})
        outputs[output_name] = content
        records.append(dict(label=sample["label"], file=filename, sha256=sha, bytes=len(data), consumedBytes=end,
                            trailingHex=suffix.hex(), roots=[dict(type=ROOT_TYPE, offset=0, end=end)],
                            rawRoundtripWithSuffix=True, namedJsonRoundtripWithSuffix=True,
                            structure=dict(file=output_name, bytes=len(content), sha256=hashlib.sha256(content).hexdigest())))

    outputs["reference.json"] = json_bytes(dict(formatVersion=1, reference=identity, samples=records))
    present = {p.name for p in directory.glob("*.json")}
    allowed = set(outputs) | {"manifest.json"}
    require(present <= allowed if args.update else present == allowed, "S13 JSON inventory")
    actual = ROOT / "artifacts" / "reference" / "map-info"
    actual.mkdir(parents=True, exist_ok=True)
    for filename, content in outputs.items():
        (actual / filename).write_bytes(content)
        if args.update:
            (directory / filename).write_bytes(content)
        else:
            require((directory / filename).read_bytes() == content, "S13 reference changed: " + filename)
    print("S13: four S2MI fixtures verified, including exact root consumption, retained legacy suffix and both roundtrips.")


if __name__ == "__main__":
    main()
