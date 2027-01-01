#!/usr/bin/env python3
"""Checks the delivery layout, the shared starter files, level files and file sizes."""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
RUNTIME = "Assets/Scripts/Runtime"
STUBS = {f"{RUNTIME}/{n}.cs" for n in ("SimClock", "PlacementRules", "Seesaw", "SpringPad", "PressurePlate", "GoalJudge")}
LEVELS = [f"L0{i}" for i in range(1, 7)]
MUTANTS = ["m1_plate_no_duration", "m2_goal_no_speed_check", "m3_reset_keep_joint",
           "m4_inventory_no_limit", "m5_variable_dt_physics"]
SIZE_LIMIT = 45 * 1024 * 1024
SKIP = {"Library", "Temp", "Obj", "obj", "Logs", "UserSettings", "node_modules", "out", ".git", "__pycache__"}

REQUIRED = [
    "TASK.md", "LICENSE", "LICENSE_AND_PROVENANCE.md", "README.md", "SOURCES.md", "PROVENANCE_MANIFEST.json", ".gitignore",
    "brief/brief.md", "brief/revisions.md", "brief/dev_trace.md",
    "agent/PROTOCOL.md", "agent/rubric.md", "docs/traceability.csv",
    "alt_solution/PressurePlate.cs", "alt_solution/apply.ps1",
    "tools/check_layout.py", "tools/check_trace.py", "tools/check_sources.py", "tools/build.ps1",
    "tools/test.ps1", "tools/play.ps1", "tools/mutants.ps1", "tools/verify_webgl.mjs",
    "builds/Windows/TerraceMarbles.exe", "builds/Windows/UnityPlayer.dll", "builds/WebGL/index.html",
]
for project in ("reference", "starter"):
    REQUIRED += [f"{project}/{p}" for p in (
        "ProjectSettings/ProjectVersion.txt", "Packages/manifest.json", "Assets/Scenes/Main.unity",
        f"{RUNTIME}/Marble.Runtime.asmdef", "Assets/Tests/EditMode/Marble.Tests.EditMode.asmdef",
        "Assets/Tests/PlayMode/Marble.Tests.PlayMode.asmdef", "Assets/Editor/ArtGenerator.cs")]
    REQUIRED += [f"{project}/Assets/StreamingAssets/levels/{i}.json" for i in LEVELS]
REQUIRED += [f"mutants/{m}.patch" for m in MUTANTS]
REQUIRED += [f"agent/sample_moves/{i}{ext}" for i in LEVELS for ext in (".jsonl", ".report.json")]


def files_under(folder):
    for path in sorted(folder.rglob("*")):
        if path.is_file() and not SKIP.intersection(path.relative_to(folder).parts):
            yield path


def main():
    errors = [f"missing {p}" for p in REQUIRED if not (ROOT / p).is_file()]

    version = ROOT / "reference/ProjectSettings/ProjectVersion.txt"
    if version.is_file() and "6000.7.1f1" not in version.read_text(encoding="utf-8"):
        errors.append("reference is not on Unity 6000.7.1f1")

    shared = 0
    assets = ROOT / "reference/Assets"
    for source in files_under(assets):
        rel = "Assets/" + source.relative_to(assets).as_posix()
        copy = ROOT / "starter" / rel
        if not copy.is_file():
            errors.append(f"starter lacks {rel}")
        elif rel in STUBS:
            if copy.read_bytes() == source.read_bytes():
                errors.append(f"starter stub equals the reference implementation: {rel}")
        elif copy.read_bytes() != source.read_bytes():
            errors.append(f"starter differs from reference in shared file {rel}")
        else:
            shared += 1

    for level_id in LEVELS:
        path = ROOT / f"reference/Assets/StreamingAssets/levels/{level_id}.json"
        if not path.is_file():
            continue
        data = json.loads(path.read_text(encoding="utf-8"))
        absent = {"id", "name", "fixed", "inventory", "par", "solution", "decoys"} - set(data)
        if absent or data.get("id") != level_id:
            errors.append(f"{level_id}: schema problem {sorted(absent)}")
        if len(data.get("decoys", [])) < 2:
            errors.append(f"{level_id}: fewer than two decoys")

    ignore = (ROOT / ".gitignore").read_text(encoding="utf-8") if (ROOT / ".gitignore").is_file() else ""
    for entry in ("Library/", "Temp/", "Obj/", "Logs/"):
        if entry not in ignore:
            errors.append(f".gitignore lacks {entry}")

    largest = max(files_under(ROOT), key=lambda p: p.stat().st_size)
    for path in files_under(ROOT):
        if path.stat().st_size >= SIZE_LIMIT:
            errors.append(f"file over 45 MB: {path.relative_to(ROOT).as_posix()}")

    for error in errors:
        print("ERROR", error)
    print(f"required={len(REQUIRED)} sharedStarterFiles={shared} "
          f"largest={largest.relative_to(ROOT).as_posix()} ({largest.stat().st_size / 1048576:.1f} MB)")
    print("check_layout", "FAIL" if errors else "PASS")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
