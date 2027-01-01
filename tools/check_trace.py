#!/usr/bin/env python3
"""Every requirement in docs/traceability.csv must name an existing check and a threshold."""
import csv
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
COLUMNS = ["id", "requirement", "check", "threshold"]
REQUIRED_IDS = [f"R{i:02d}" for i in range(1, 31)]


def test_names():
    names = set()
    for source in (ROOT / "reference/Assets/Tests").rglob("*.cs"):
        text = source.read_text(encoding="utf-8")
        for match in re.finditer(r"public void (\w+)\(", text):
            names.add(f"{source.stem}.{match.group(1)}")
    return names


def main():
    errors = []
    table = ROOT / "docs/traceability.csv"
    with table.open(encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle)
        if reader.fieldnames != COLUMNS:
            errors.append(f"header must be {COLUMNS}")
        rows = list(reader)

    known = test_names()
    seen = []
    for row in rows:
        seen.append(row.get("id"))
        for column in COLUMNS:
            if not (row.get(column) or "").strip():
                errors.append(f"{row.get('id')}: empty {column}")
        # A check is either Class.TestMethod or a script path, several joined by ';'.
        for check in filter(None, (c.strip() for c in (row.get("check") or "").split(";"))):
            if "/" in check:
                if not (ROOT / check).is_file():
                    errors.append(f"{row.get('id')}: script not found {check}")
            elif check not in known:
                errors.append(f"{row.get('id')}: test not found {check}")

    errors += [f"requirement {i} has no row" for i in REQUIRED_IDS if i not in seen]
    errors += [f"duplicate id {i}" for i in set(seen) if seen.count(i) > 1]

    for error in errors:
        print("ERROR", error)
    print(f"rows={len(rows)} testsInSource={len(known)}")
    print("check_trace", "FAIL" if errors else "PASS")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
