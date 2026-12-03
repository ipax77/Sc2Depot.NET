"""Verify S08 localization and semantic evidence offline; --update explicitly records new expectations."""

import argparse
import hashlib
import json
import sys
import xml.etree.ElementTree as ET
import zlib

from run import ROOT, UPSTREAM, json_bytes, require, verify_upstream


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--update", action="store_true")
    args = parser.parse_args()
    verify_upstream()
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(UPSTREAM / "scripts"))
    import bsn_versioned as bsn
    import s2gs_summary as summary

    directory = ROOT / "samples" / "localization"
    manifest = json.loads((directory / "manifest.json").read_text(encoding="utf-8"))
    files, tables = {}, {}
    for entry in manifest["files"]:
        sha = entry["sha256"]
        data = (directory / (sha + ".s2ml")).read_bytes()
        require(hashlib.sha256(data).hexdigest() == sha and len(data) == entry["bytes"], "S2ML integrity: " + sha)
        require(entry["handle"][16:] == sha, "S2ML handle mismatch")
        # Text-mode universal newline handling matches the upstream CLI's string data.
        text = (directory / (sha + ".s2ml")).read_text(encoding="utf-8")
        tables[sha] = summary.load_s2ml(text)
        xml = ET.fromstring(data)
        independent = {int(child.attrib["id"]): child.text or "" for child in xml}
        require(len(independent) == len(xml) and independent == tables[sha], "XML/reference disagreement: " + sha)
        files[sha] = data

    class Store:
        def read(self, sha, usage, region):
            return files.get(sha)

    real = json.loads((ROOT / "samples" / "reference" / (manifest["sourceSummary"] + ".structure.json")).read_text(encoding="utf-8"))
    locales = real["$roots"][0]["value"]["m_workingSet"]["m_locales"]
    for entry in manifest["files"]:
        locale = next(value for value in locales if value["m_locale"] == entry["locale"])
        require(locale["m_stringFileTable"][entry["fileIndex"]]["$hex"] == entry["handle"], "Source slot mismatch")
    strings = summary.Strings(locales, Store(), ("deDE", "enUS"))
    real_analysis = summary.analyze(real["$roots"], strings)
    # Exclude upstream's inferred alias/layout labels from the localization contract.
    for definition in real["$roots"][1]["value"]["m_definitionList"]:
        key = (definition["m_handle"]["m_nameSpace"], definition["m_handle"]["m_id"])
        real_analysis["defs"][key]["name"] = strings.get((definition.get("m_visual") or {}).get("m_text"))
    synthetic_path = ROOT / "samples" / "views" / "synthetic.s2gs"
    synthetic = bsn.decode_file(str(synthetic_path), strict=True)
    require(synthetic == json.loads(synthetic_path.with_suffix(".structure.json").read_text(encoding="utf-8")),
            "Synthetic structural fixture mismatch")
    payload = zlib.decompress(synthetic_path.read_bytes()[16:])
    schema = bsn.schema_for(bsn.DEFAULT_BUILD, "Battlenet_Client")
    position = 0
    for root in synthetic["$roots"]:
        node, end = bsn.parse_typed(schema, payload, schema.type_id(root["$type"]), position)
        require(bsn.emit(node) == payload[position:end], "Synthetic raw roundtrip mismatch")
        position = end
    require(position == len(payload) == 399, "Synthetic consumption mismatch")
    analysis = summary.analyze(synthetic["$roots"], summary.Strings([], Store(), ()))
    result = dict(
        tables=tables,
        real=dict(map=real_analysis["map"], score=summary.view_score(real_analysis), graphs=summary.view_graphs(real_analysis)),
        synthetic=dict(sha256=hashlib.sha256(synthetic_path.read_bytes()).hexdigest(),
                       score=summary.view_score(analysis), graphs=summary.view_graphs(analysis), build=summary.view_build(analysis)))
    data = json_bytes(result)
    expected = ROOT / "samples" / "views" / "expected.json"
    actual = ROOT / "artifacts" / "reference" / "s08-views.json"
    actual.parent.mkdir(parents=True, exist_ok=True)
    actual.write_bytes(data)
    if args.update:
        expected.write_bytes(data)
    else:
        require(expected.read_bytes() == data, "S08 reference changed; inspect artifacts/reference/s08-views.json")
    print("Verified four hash-addressed S2ML files against XML and pinned Python; real score/graphs and synthetic build views agree.")
    from verify_build_order import verify
    verify()


if __name__ == "__main__":
    main()
