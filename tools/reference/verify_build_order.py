"""Verify the real S08 build fixture with two independently implemented Python decoders."""

import argparse
import ast
from collections import defaultdict, namedtuple
import hashlib
import importlib.util
import json
import logging
import struct
import sys
from types import SimpleNamespace
import xml.etree.ElementTree as ET
import zlib

from run import ROOT, UPSTREAM, json_bytes, require, verify_upstream


DIRECTORY = ROOT / "samples" / "build-order"
ORACLE = ROOT / "tools" / "reference" / "sc2reader"


def load_independent_reader():
    lock = json.loads((ORACLE / "upstream.lock.json").read_text(encoding="utf-8"))
    for entry in lock["files"]:
        data = (ORACLE / entry["file"]).read_bytes().replace(b"\r\n", b"\n")
        digest = hashlib.sha1(("blob %d\0" % len(data)).encode("ascii") + data).hexdigest()
        require(digest == entry["gitBlobSha"], "Independent source changed: " + entry["file"])
    spec = importlib.util.spec_from_file_location("sc2reader_decoder", ORACLE / "decoders.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    # Execute the original method unchanged, without importing unrelated replay/network dependencies.
    source = ast.parse((ORACLE / "resources.py").read_text(encoding="utf-8"))
    summary_class = next(node for node in source.body if isinstance(node, ast.ClassDef) and node.name == "GameSummary")
    method = next(node for node in summary_class.body if isinstance(node, ast.FunctionDef) and node.name == "load_player_stats")
    namespace = {"BuildEntry": namedtuple("BuildEntry", "supply total_supply time order build_index")}
    exec(compile(ast.Module(body=[method], type_ignores=[]), str(ORACLE / "resources.py"), "exec"), namespace)
    return module.BitPackedDecoder, namespace["load_player_stats"], lock


def verify(update=False):
    upstream = verify_upstream()
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(UPSTREAM / "scripts"))
    import bsn_versioned as bsn
    import s2gs_summary as summary

    manifest = json.loads((DIRECTORY / "manifest.json").read_text(encoding="utf-8"))
    source = DIRECTORY / manifest["file"]
    data = source.read_bytes()
    require(len(data) == manifest["bytes"] and hashlib.sha256(data).hexdigest() == manifest["sha256"], "Real summary integrity")
    require(hashlib.sha1(("blob %d\0" % len(data)).encode("ascii") + data).hexdigest() == manifest["gitBlobSha"], "Original Git blob mismatch")
    magic, version, declared = struct.unpack("<4sIQ", data[:16])
    require(magic == b"ZpmC" and version == 0 and declared == 219213, "Real summary container header")
    inflater = zlib.decompressobj()
    payload = inflater.decompress(data[16:], declared + 1)
    require(inflater.eof and not inflater.unused_data and not inflater.unconsumed_tail and len(payload) == declared, "Real summary inflation")

    decoded = bsn.decode_file(str(source), strict=True)
    schema = bsn.schema_for(bsn.DEFAULT_BUILD, "Battlenet_Client")
    position, spans = 0, []
    for root in decoded["$roots"]:
        tid = schema.type_id(root["$type"])
        node, end = bsn.parse_typed(schema, payload, tid, position)
        require(bsn.emit(node) == payload[position:end], "Real raw roundtrip")
        require(bsn.from_json(schema, root["value"], tid) == payload[position:end], "Real named roundtrip")
        spans.append(dict(type=root["$type"], offset=position, end=end))
        position = end
    require(position == len(payload) and len(spans) == 17, "Real summary root consumption")

    decoder_type, load_player_stats, independent_lock = load_independent_reader()
    require(independent_lock["revision"] == manifest["revision"], "Independent revision mismatch")
    decoder = decoder_type(payload)
    parts = []
    while not decoder.done():
        start = decoder.tell()
        parts.append(decoder.read_struct())
        require(start == spans[len(parts) - 1]["offset"] and decoder.tell() == spans[len(parts) - 1]["end"], "Independent root boundary")
    require(len(parts) == len(spans) and decoder.tell() == len(payload), "Independent root consumption")

    locales = decoded["$roots"][0]["value"]["m_workingSet"]["m_locales"]
    english = next(locale for locale in locales if locale["m_locale"] == "enUS")
    independent_english = next(locale for locale in parts[0][6][8] if locale[0] == b"enUS")
    tables, files = {}, {}
    for entry in manifest["stringFiles"]:
        raw = (DIRECTORY / entry["file"]).read_bytes()
        require(hashlib.sha256(raw).hexdigest() == entry["sha256"] and len(raw) == entry["bytes"], "Real S2ML integrity")
        index = entry["fileIndex"]
        require(english["m_stringFileTable"][index]["$hex"] == entry["handle"], "Real S2ML source slot")
        require(independent_english[1][index].hex() == entry["handle"], "Independent S2ML source slot")
        require(entry["handle"][16:] == entry["sha256"], "Real S2ML handle hash")
        xml = ET.fromstring(raw)
        require(xml.attrib["region"] == "enUS", "Real S2ML region")
        tables[index] = {int(child.attrib["id"]): child.text or "" for child in xml}
        require(len(tables[index]) == len(xml), "Duplicate real S2ML ID")
        files[entry["sha256"]] = raw

    class Store:
        def read(self, sha, usage, region):
            return files.get(sha)

    strings = summary.Strings(locales, Store(), ("enUS",))
    analysis = summary.analyze(decoded["$roots"], strings)
    reference = summary.view_build(analysis)
    require(analysis["map"] == "Oblivion Express", "Real map label")

    # Resolve labels from the independently decoded numeric field tree and ElementTree,
    # not from the schema decoder, the C# parser, or the reference semantic output.
    translation = {}
    for definition in parts[1][0]:
        require(definition[1][0] == 999, "Legacy oracle cannot distinguish namespace collisions")
        ref = (definition.get(2) or {}).get(0)
        if definition[1][1] >= 1000000 and ref:
            label = tables.get(ref[1], {}).get(ref[2])
            if label is not None:
                translation[definition[1][1]] = label
    logger = logging.getLogger("s08-independent")
    logger.addHandler(logging.NullHandler())
    logger.propagate = False
    independent = SimpleNamespace(parts=parts, translations={"enUS": translation}, opt={"lang": "enUS"},
                                  build_orders=defaultdict(list), player_stats={}, logger=logger)
    load_player_stats(independent)
    require(set(reference) == set(independent.build_orders) == {0, 1}, "Real build slots")
    for slot in (0, 1):
        require(len(reference[slot]) == len(independent.build_orders[slot]) == 64, "Real event count")
        for expected, actual in zip(reference[slot], independent.build_orders[slot]):
            require(expected["name"] is not None, "Missing real event label")
            require((expected["supply"], expected["cap"], expected["clock"], expected["name"], expected["order"])
                    == (actual.supply, actual.total_supply, actual.time, actual.order, actual.build_index), "Independent build event mismatch")
    # This assertion is also present in the pinned sc2reader test_a_LotV_s2gs test.
    require(independent.build_orders[0][0].order == "Probe", "Existing upstream first-event assertion")

    events = []
    for root_index, root in enumerate(decoded["$roots"][3:], 3):
        for instance_index, instance in enumerate(root["value"]["m_instanceList"]):
            key = (instance["m_handle"]["m_nameSpace"], instance["m_handle"]["m_id"])
            if analysis["defs"].get(key, {}).get("form") != "EVENT":
                continue
            independent_instance = parts[root_index][0][instance_index]
            require(independent_instance[0] == {0: key[0], 1: key[1]}, "Independent raw event key")
            for slot, samples in enumerate(instance["m_values"]):
                for sample_index, sample in enumerate(samples):
                    raw = independent_instance[1][slot][sample_index]
                    require((raw[0], raw[1], raw[2]) == (sample["m_value"], sample["m_maxValue"], sample["m_time"]), "Independent raw event sample")
                    sequence, cap = divmod(sample["m_maxValue"], 65536)
                    require(0 <= cap <= 255 and sample["m_time"] >= 0, "Legacy oracle interpretation scope")
                    events.append(dict(slot=slot, namespace=key[0], id=key[1], rootIndex=root_index,
                                       instanceIndex=instance_index, sampleIndex=sample_index,
                                       value=sample["m_value"], maximum=sample["m_maxValue"], time=sample["m_time"],
                                       supplyCap=cap, sequence=sequence, wholeGameSeconds=sample["m_time"] // 4096,
                                       name=translation[key[1]]))
    require(len(events) == 128, "All raw real events must be checked")
    for slot in (0, 1):
        ordered = sorted((event for event in events if event["slot"] == slot), key=lambda event: event["sequence"])
        require(len({event["sequence"] for event in ordered}) == 64, "Real sequence uniqueness")
        require([(event["id"], event["sequence"]) for event in ordered]
                == [(event["handle"][1], event["order"]) for event in reference[slot]], "Real selected event order")

    expected = dict(map=analysis["map"], endTime=parts[0][8], roots=spans, inflatedBytes=len(payload),
                    consumedBytes=position, inflatedSha256=hashlib.sha256(payload).hexdigest(),
                    schemaReference=upstream["revision"], independentReference=independent_lock["revision"],
                    build=reference, events=events)
    outputs = {"structure.json": json_bytes(decoded), "expected.json": json_bytes(expected)}
    actual_directory = ROOT / "artifacts" / "reference" / "build-order"
    actual_directory.mkdir(parents=True, exist_ok=True)
    for filename, content in outputs.items():
        (actual_directory / filename).write_bytes(content)
        if update:
            (DIRECTORY / filename).write_bytes(content)
        else:
            require((DIRECTORY / filename).read_bytes() == content, "Real build baseline mismatch: " + filename)
    print("Real S08 fixture: 17 roots / 219213 bytes; all 128 labeled build events agree with independent sc2reader decoding and semantics.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--update", action="store_true", help="explicitly record real build fixture expectations")
    verify(parser.parse_args().update)
