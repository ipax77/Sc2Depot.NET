"""Verify the S10 map-header corpus offline using the unchanged pinned BSN reference."""

import argparse
import hashlib
import json
from pathlib import PurePosixPath
import sys

from run import ROOT, UPSTREAM, json_bytes, require, verify_upstream


CATALOG = "Battlenet"
ROOT_TYPE = "Battlenet::S2Map::Header"
LABELS = {"eu-multiple-variants", "eu-small-mod", "us-large-result-table", "eu-small-mod-optionals"}


def reference_identity(lock):
    files = {entry["path"]: entry["gitBlobSha"] for entry in lock["files"]}
    return dict(repository=lock["repository"], revision=lock["revision"], schemaBuild=lock["schemaBuild"],
                catalog=CATALOG, rootType=ROOT_TYPE,
                decoderGitBlobSha=files["scripts/bsn_versioned.py"],
                schemaGitBlobSha=files["data/bsn-versioned-schema-96921.json"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--update", action="store_true",
                        help="Explicitly replace only this corpus's structural JSON and reference.json.")
    args = parser.parse_args()
    identity = reference_identity(verify_upstream())
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(UPSTREAM / "scripts"))
    import bsn_versioned as bsn

    directory = ROOT / "samples" / "map-headers"
    manifest = json.loads((directory / "manifest.json").read_text(encoding="utf-8"))
    require(manifest["formatVersion"] == 1, "S10 manifest version")
    require(manifest["reference"] == identity, "S10 reference provenance differs from pinned sources")
    samples = manifest["samples"]
    require(len(samples) == len(LABELS) and {s["label"] for s in samples} == LABELS, "S10 sample inventory")
    require(len({s["file"] for s in samples}) == len(samples), "S10 duplicate input file")
    require({p.name for p in directory.glob("*.s2mh")} == {s["file"] for s in samples}, "S10 binary inventory")
    schema = bsn.schema_for(identity["schemaBuild"], CATALOG)
    tid = schema.type_id(ROOT_TYPE)
    outputs, records = {}, []
    for sample in samples:
        filename, sha = sample["file"], sample["sha256"]
        require(len(sha) == 64 and all(c in "0123456789abcdef" for c in sha)
                and filename == sha + ".s2mh", "S10 hash-addressed filename")
        require(sample["sourceRelativePath"] == str(PurePosixPath(sha[:2], sha[2:4], filename)),
                "S10 cache source path: " + filename)
        payload = (directory / filename).read_bytes()
        require(len(payload) == sample["bytes"] and hashlib.sha256(payload).hexdigest() == sha,
                "S10 source integrity: " + filename)
        # These four preserved files are plain BSN. This is a corpus constraint,
        # not a claim that every S2MH file must be unwrapped.
        require(sample["encoding"] == "plain-bsn" and payload[:1] == b"\x05"
                and not payload.startswith(b"ZpmC"), "S10 observed encoding: " + filename)
        node, end = bsn.parse_typed(schema, payload, tid)
        require(end == len(payload), "S10 exact single-root consumption: " + filename)
        value = bsn.to_json(schema, node, tid)
        require(bsn.emit(node) == payload, "S10 raw roundtrip: " + filename)
        require(bsn.from_json(schema, value, tid) == payload, "S10 named JSON roundtrip: " + filename)
        bnet = value["m_bnet"]
        observed = dict(filename=bnet["m_name"], mapId=bnet["m_handle"]["m_id"],
                        rawVersion=bnet["m_handle"]["m_version"],
                        variantCount=len(bnet["m_variants"]), localeCount=len(bnet["m_locales"]),
                        resultDefinitionCount=len(bnet["m_resultDefinitions"]))
        require(observed == sample["observed"], "S10 embedded metadata: " + filename)
        output_name = sha + ".structure.json"
        content = json_bytes({"$roots": [{"$type": ROOT_TYPE, "value": value}]})
        outputs[output_name] = content
        records.append(dict(label=sample["label"], file=filename, sha256=sha, bytes=len(payload),
                            payloadBytes=len(payload), payloadSha256=sha, consumedBytes=end,
                            roots=[dict(type=ROOT_TYPE, offset=0, end=end)],
                            rawRoundtrip=True, namedJsonRoundtrip=True,
                            structure=dict(file=output_name, bytes=len(content),
                                           sha256=hashlib.sha256(content).hexdigest())))

    outputs["reference.json"] = json_bytes(dict(formatVersion=1, reference=identity, samples=records))
    allowed_json = set(outputs) | {"manifest.json"}
    present_json = {p.name for p in directory.glob("*.json")}
    require(present_json <= allowed_json if args.update else present_json == allowed_json,
            "S10 JSON inventory")
    # Validate the entire corpus before writing any baselines, even in update mode.
    actual = ROOT / "artifacts" / "reference" / "map-headers"
    actual.mkdir(parents=True, exist_ok=True)
    for filename, content in outputs.items():
        (actual / filename).write_bytes(content)
        if args.update:
            (directory / filename).write_bytes(content)
        else:
            require((directory / filename).read_bytes() == content, "S10 reference changed: " + filename)
    print("S10: four hash-verified plain-BSN map headers; complete single roots, embedded metadata, "
          "and both byte-exact roundtrips pass. Structural agreement only; no .NET S2MH support claimed.")


if __name__ == "__main__":
    main()
