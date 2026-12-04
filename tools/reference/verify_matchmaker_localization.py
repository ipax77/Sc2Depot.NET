"""Verify S16 S2QL bytes, header links and XML text offline; never rewrites expectations."""

import hashlib
import json
import sys
import xml.etree.ElementTree as ET

from run import ROOT, UPSTREAM, require, verify_upstream


def main():
    lock = verify_upstream()
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(UPSTREAM / "scripts"))
    from s2gs_summary import load_s2ml

    directory = ROOT / "samples" / "matchmaker-localization"
    manifest = json.loads((directory / "manifest.json").read_text(encoding="utf-8"))
    identity = dict(repository=lock["repository"], revision=lock["revision"],
                    textDecoderGitBlobSha=next(f["gitBlobSha"] for f in lock["files"] if f["path"] == "scripts/s2gs_summary.py"))
    require(manifest["formatVersion"] == 1 and manifest["reference"] == identity, "S16 pinned reference identity")
    expected_bytes = (directory / "expected.json").read_bytes()
    require(hashlib.sha256(expected_bytes).hexdigest() == manifest["expectedSha256"], "S16 baseline integrity")
    expected = json.loads(expected_bytes)
    files = manifest["files"]
    require(len(files) == 8 and len({f["sha256"] for f in files}) == 8, "S16 inventory")
    require({p.stem for p in directory.glob("*.s2ql")} == {f["sha256"] for f in files}, "S16 file inventory")
    for entry in files:
        sha = entry["sha256"]
        data = (directory / (sha + ".s2ql")).read_bytes()
        require(hashlib.sha256(data).hexdigest() == sha and len(data) == entry["bytes"], "S16 input integrity")
        header = ROOT / "samples" / "matchmaker-headers" / entry["header"].replace(".s2qh", ".structure.json")
        base = json.loads(header.read_text(encoding="utf-8"))["$roots"][0]["value"]["HeaderBase"]
        locale = base["m_locales"][entry["localeIndex"]]
        require(locale["m_locale"] == entry["locale"], "S16 locale position")
        require(locale["m_stringFileTable"][entry["fileIndex"]]["$hex"] == entry["handle"], "S16 header link")
        require(entry["handle"][:8] == "7332716c" and entry["handle"][16:] == sha, "S16 usage/hash")
        require(entry["sourceRelativePath"] == f"{sha[:2]}/{sha[2:4]}/{sha}.s2ql", "S16 cache path")
        root = ET.fromstring(data)
        require(root.tag == "locale" and root.attrib["locale"] == entry["locale"], "S16 XML dialect")
        strings = {int(child.attrib["id"]): child.text or "" for child in root}
        require(len(strings) == len(root) and all(child.tag == "e" for child in root), "S16 XML structure")
        require(strings == load_s2ml(data.decode("utf-8")), "S16 pinned text-decoder agreement")
        require({str(k): v for k, v in strings.items()} == expected[sha], "S16 text baseline")
        for field in ("m_name", "m_shortName", "m_description"):
            require(base[field]["m_fileIndex"] == entry["fileIndex"] and base[field]["m_id"] in strings, "S16 reference coverage")
    print("S16: eight S2QL files, header links, XML strings and pinned text decoding verified.")


if __name__ == "__main__":
    main()
