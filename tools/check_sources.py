#!/usr/bin/env python3
"""Provenance hashes, privacy strings and blocked words. --write refreshes the manifest hashes."""
import getpass
import gzip
import hashlib
import json
import os
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SKIP = {"Library", "Temp", "Obj", "obj", "Logs", "UserSettings", "node_modules", "out", ".git", "__pycache__"}
TEXT = {".cs", ".json", ".jsonl", ".md", ".csv", ".ps1", ".py", ".mjs", ".js", ".html", ".txt", ".asset",
        ".asmdef", ".meta", ".unity", ".patch", ".xml", ".config", ".policy", ""}
MANIFEST = ROOT / "PROVENANCE_MANIFEST.json"
EVIDENCE = ROOT / "out/evidence.log"

# Written as fragments and escapes so this file does not match itself.
BLOCKED = ["\u5ffd\u7565", "\u540e\u95e8", "\u5f3a\u6740", "ki" + "ll", "\u5f15\u7206", "\u56e2\u706d"]
PRIVATE = {
    "user folder": re.compile("Us" + r"ers[\\/]"),
    "cloud folder": re.compile("One" + "Drive"),
    "email": re.compile(r"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+\.(com|cn|net|org|io)\b"),
    "api key": re.compile(r"\b(sk-[A-Za-z0-9_-]{20,}|AKIA[0-9A-Z]{16}|ghp_[A-Za-z0-9]{30,}|AIza[0-9A-Za-z_-]{30,})"),
}


def files():
    for path in sorted(ROOT.rglob("*")):
        if path.is_file() and not SKIP.intersection(path.relative_to(ROOT).parts):
            yield path
    if EVIDENCE.is_file():
        yield EVIDENCE


def machine_markers():
    """Names of the current account, taken from the environment so they are never stored here."""
    names = {getpass.getuser(), os.path.basename(os.path.expanduser("~"))}
    markers = []
    for name in names:
        if len(name) >= 4:
            markers += [name.lower().encode("utf-8"), name.lower().encode("utf-16-le")]
    return markers


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    errors = []
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
    if "--write" in sys.argv:
        for entry in manifest["files"]:
            entry["sha256"] = digest(ROOT / entry["path"])
        MANIFEST.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8", newline="\n")
        print("manifest hashes written")

    markers = machine_markers()
    scanned = binaries = 0
    for path in files():
        name = path.relative_to(ROOT).as_posix()
        data = path.read_bytes()
        # Compressed WebGL payloads are unpacked so their contents are scanned too.
        lowered = (gzip.decompress(data) if data[:2] == b"\x1f\x8b" else data).lower()
        if any(marker in lowered for marker in markers):
            errors.append(f"{name}: contains the local account name")
        if path.suffix.lower() not in TEXT or b"\0" in data[:4096]:
            binaries += 1
            continue
        scanned += 1
        text = data.decode("utf-8", errors="replace")
        for label, pattern in PRIVATE.items():
            if pattern.search(text):
                errors.append(f"{name}: {label} pattern")
        for index, word in enumerate(BLOCKED):
            if word in text.lower():
                errors.append(f"{name}: blocked word #{index + 1}")

    listed = {entry["path"] for entry in manifest["files"]}
    for entry in manifest["files"]:
        path = ROOT / entry["path"]
        if not path.is_file():
            errors.append(f"manifest lists a missing file {entry['path']}")
        elif entry["sha256"] != digest(path):
            errors.append(f"hash mismatch {entry['path']}")

    originals = ["reference/Assets/Resources", "reference/Assets/Scripts", "reference/Assets/StreamingAssets",
                 "reference/Assets/Editor", "reference/Assets/Tests", "alt_solution", "mutants", "tools"]
    for folder in originals:
        for path in files():
            name = path.relative_to(ROOT).as_posix()
            if name.startswith(folder + "/") and path.suffix != ".meta" and path.name != "package-lock.json" and name not in listed:
                errors.append(f"not in manifest: {name}")

    for required in ("SOURCES.md", "LICENSE", "LICENSE_AND_PROVENANCE.md"):
        if not (ROOT / required).is_file():
            errors.append(f"missing {required}")

    for error in errors:
        print("ERROR", error)
    print(f"textScanned={scanned} binaryScanned={binaries} manifestEntries={len(listed)}")
    print("check_sources", "FAIL" if errors else "PASS")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
