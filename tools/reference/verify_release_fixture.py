"""Verify the S09 historical melee/observer fixture offline with the pinned schema reference."""

import argparse
from collections import defaultdict
import hashlib
import json
import struct
import sys
import zlib

from run import ROOT, UPSTREAM, json_bytes, require, verify_upstream
from verify_build_order import load_independent_reader


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--update", action="store_true")
    args = parser.parse_args()
    verify_upstream()
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(UPSTREAM / "scripts"))
    import bsn_versioned as bsn
    import s2gs_summary as summary

    directory = ROOT / "samples" / "release-readiness"
    manifest = json.loads((directory / "manifest.json").read_text(encoding="utf-8"))
    source = directory / manifest["file"]
    data = source.read_bytes()
    require(len(data) == manifest["bytes"] and hashlib.sha256(data).hexdigest() == manifest["sha256"], "S09 source integrity")
    require(hashlib.sha1(("blob %d\0" % len(data)).encode("ascii") + data).hexdigest() == manifest["gitBlobSha"], "S09 original Git blob")
    magic, version, size = struct.unpack("<4sIQ", data[:16])
    require(magic == b"ZpmC" and version == 0 and size == 42089, "S09 container")
    inflater = zlib.decompressobj()
    payload = inflater.decompress(data[16:], size + 1)
    require(inflater.eof and not inflater.unused_data and not inflater.unconsumed_tail and len(payload) == size, "S09 inflation")
    decoded = bsn.decode_file(str(source), strict=True)
    schema = bsn.schema_for(bsn.DEFAULT_BUILD, "Battlenet_Client")
    position, spans = 0, []
    for root in decoded["$roots"]:
        tid = schema.type_id(root["$type"])
        node, end = bsn.parse_typed(schema, payload, tid, position)
        require(bsn.emit(node) == payload[position:end], "S09 raw roundtrip")
        require(bsn.from_json(schema, root["value"], tid) == payload[position:end], "S09 named roundtrip")
        spans.append(dict(type=root["$type"], offset=position, end=end))
        position = end
    require(len(spans) == 9 and position == len(payload), "S09 exact root consumption")
    players = decoded["$roots"][0]["value"]["m_playerList"]
    watchers = [index for index, player in enumerate(players) if "Watcher" in player.get("m_role", {})]
    require(watchers == [2, 8, 9, 12, 13, 14], "S09 real observer slots")
    analysis = summary.analyze(decoded["$roots"], summary.Strings([], None, ()))
    reference_build = summary.view_build(analysis)
    require({slot: len(events) for slot, events in reference_build.items()} == {10: 32, 11: 64}, "Pinned lossy reference behavior changed")
    # The semantic reference overwrites repeated keys. Preserve every source instance,
    # independently checking instance-root bytes with sc2reader's schema-free decoder.
    decoder_type, _, _ = load_independent_reader()
    definitions = {(item["m_handle"]["m_nameSpace"], item["m_handle"]["m_id"]): item
                   for item in decoded["$roots"][1]["value"]["m_definitionList"]}
    build = defaultdict(list)
    repeated = []
    for root_index in range(3, len(spans)):
        span = spans[root_index]
        decoder = decoder_type(payload[span["offset"]:span["end"]])
        independent = decoder.read_struct()
        require(decoder.done(), "Independent instance root consumption")
        for instance_index, item in enumerate(decoded["$roots"][root_index]["value"]["m_instanceList"]):
            key = (item["m_handle"]["m_nameSpace"], item["m_handle"]["m_id"])
            if definitions.get(key, {}).get("m_form", {}).get("$enum") != "EVENT":
                continue
            require(any(definitions[(parent["m_handle"]["m_nameSpace"], parent["m_handle"]["m_id"])]["m_form"]["$enum"] == "BUILD_ORDER_TEMPLATE"
                        for parent in definitions[key]["m_containers"]), "Unexpected event parent")
            raw_item = independent[0][instance_index]
            require(raw_item[0] == {0: key[0], 1: key[1]}, "Independent event key")
            if key == (999, 16777328):
                repeated.append(dict(rootIndex=root_index, instanceIndex=instance_index, slot=10, count=len(item["m_values"][10])))
            for slot, samples in enumerate(item["m_values"]):
                for sample_index, sample in enumerate(samples):
                    raw = raw_item[1][slot][sample_index]
                    require((raw[0], raw[1], raw[2]) == (sample["m_value"], sample["m_maxValue"], sample["m_time"]), "Independent event sample")
                    build[slot].append(dict(handle=list(key), supply=raw[0], maximum=raw[1], time=raw[2],
                                            cap=raw[1] & 65535, order=raw[1] >> 16, clock=raw[2] >> 12,
                                            rootIndex=root_index, instanceIndex=instance_index, sampleIndex=sample_index))
    for events in build.values():
        events.sort(key=lambda event: (event["order"], event["time"]))
    require({slot: len(events) for slot, events in build.items()} == {10: 64, 11: 64}, "Lossless participant build slots")
    require(repeated == [dict(rootIndex=4, instanceIndex=3, slot=10, count=32),
                         dict(rootIndex=5, instanceIndex=0, slot=10, count=1)], "Real repeated-instance regression evidence")
    outputs = {"structure.json": json_bytes(decoded), "expected.json": json_bytes(dict(
        roots=spans, inflatedBytes=len(payload), inflatedSha256=hashlib.sha256(payload).hexdigest(),
        watchers=watchers, endTime=analysis["endTime"], build=build, referenceBuild=reference_build, repeatedInstances=repeated))}
    actual = ROOT / "artifacts" / "reference" / "release-readiness"
    actual.mkdir(parents=True, exist_ok=True)
    for filename, content in outputs.items():
        (actual / filename).write_bytes(content)
        if args.update:
            (directory / filename).write_bytes(content)
        else:
            require((directory / filename).read_bytes() == content, "S09 reference changed: " + filename)
    print("S09 historical fixture: nine roots / 42089 bytes, six real Watcher roles, all 128 events retained at slots 10/11; independent raw checks and both roundtrips pass (lossy reference view has 96 events).")


if __name__ == "__main__":
    main()
