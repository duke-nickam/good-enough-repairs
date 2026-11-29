#!/usr/bin/env python3
"""Check that each ship in a bay sits at its anchor, and that moving one anchor moves one ship.

Usage: python agents/checks/check_bay_anchors.py <spec path>

The spec must be Assets/Prefabs/UX/ship_in_bay.spec.json, and each of its bays 1 to 3
must name an anchor (scene.bays[].anchor).

The script works in a temporary copy of the Unity project (Assets, Packages,
ProjectSettings and the Library cache, in the system temp folder), so the repo's files
are never changed. The Library cache is copied so that Unity opens the copy with the
same imported assets and resolved packages as the repo. A copy with no Library makes
Unity re-import everything and re-resolve the shader packages from scratch, which is
where the shadergraph GUID compile errors came from. Only machine-bound parts of
Library (Bee build cache, editor instance file, logs) are left out.
In the copy it:
  1. runs the builder (PrefabSpecBuilder.BuildAll) and measures every ship against its
     anchor with ShipInBayMeasure (position and scale);
  2. moves the Bay2 anchor in the copy of Main.unity (an override of the Station
     instance, the Station.prefab file stays as it is), rebuilds and measures again;
  3. checks that the Bay2 ship moved with its anchor, the other ships did not move,
     every ship is still on its anchor, and the copy's Station.prefab is unchanged.
It also checks that the repo's Main.unity and Station.prefab are byte for byte the same
after the run.

Prints the measured values and PASS or FAIL for each check. Unity's executable path
comes only from the UNITY_PATH environment variable. Logs are written to a temp folder
outside the project.

Exit 0 when every check passes. Exit 1 on any failure, a Unity crash or a start error.
"""

import hashlib
import json
import os
import re
import shutil
import sys
import tempfile

from unity_common import (ascii_text, fail, find_project, find_unity, read_log,
                          report_compile_errors, run_unity)

BUILD_METHOD = "GoodEnoughRepairs.EditorTools.PrefabSpecBuilder.BuildAll"
MEASURE_METHOD = "GoodEnoughRepairs.EditorTools.ShipInBayMeasure.Run"
TOOL_SPEC_PATH = "Assets/Prefabs/UX/ship_in_bay.spec.json"
SCENE_PATH = "Assets/Scenes/Main.unity"
STATION_NAME = "Station.prefab"
SKIP_TOP = ("Temp", "Logs", "obj", "UserSettings", ".git")
SKIP_LIBRARY = ("Bee", "EditorInstance.json")
MOVE_BAY = 2
MOVE_DELTA = 1.0
POS_TOLERANCE = 0.0025
DELTA_TOLERANCE = 0.01
MIN_MOVE = 0.05

POSITION_LINE = re.compile(
    r"^MEASURE ship position vs anchor (\S+) \(origin ([-\d.,]+), content center px x,y\): "
    r"(\S+) expected (\S+) \(anchor at ([-\d.,]+)\) (PASS|FAIL)\s*$")
SCALE_LINE = re.compile(
    r"^MEASURE ship scale vs anchor (\S+) \(x,y\): (\S+) expected (\S+) (PASS|FAIL)\s*$")
RESULT_LINE = re.compile(r"^RESULT: (PASS|FAIL)\s*$")


def sha(path):
    try:
        with open(path, "rb") as f:
            return hashlib.sha256(f.read()).hexdigest()
    except OSError:
        return None


def vec(text):
    return tuple(float(p) for p in text.split(","))


def fmt(v):
    return "(" + ", ".join("%.3f" % c for c in v) + ")"


def close(a, b, tol):
    return all(abs(x - y) <= tol for x, y in zip(a, b))


def find_station(project):
    for root, dirs, files in os.walk(os.path.join(project, "Assets")):
        if STATION_NAME in files:
            return os.path.join(root, STATION_NAME)
    return None


def copy_project(project, target):
    top = os.path.abspath(project)
    library = os.path.join(top, "Library")

    def ignore(directory, names):
        d = os.path.abspath(directory)
        if d == top:
            return [n for n in names if n in SKIP_TOP or n.endswith(".sln") or n.endswith(".csproj")]
        if d == library:
            return [n for n in names if n in SKIP_LIBRARY or n.endswith(".log")]
        return []

    shutil.copytree(project, target, ignore=ignore)


def run_step(unity, project, method, log_path, label):
    """Run one Unity method. Return (log lines, None) or (None, error text)."""
    exit_code, error = run_unity(unity, ["-quit"], project, ["-executeMethod", method], log_path)
    if error:
        return None, error
    lines = read_log(log_path)
    if not lines:
        return None, "Unity wrote no log for %s (exit code %d). Log: %s" % (label, exit_code, log_path)
    if report_compile_errors(lines, log_path):
        return None, "compile errors"
    return (lines, exit_code), None


# ---- Scene editing (text, in the copy only)

def read_text(path):
    with open(path, "rb") as f:
        raw = f.read().decode("utf-8")
    eol = "\r\n" if "\r\n" in raw else "\n"
    return raw.replace("\r\n", "\n"), eol


def write_text(path, text, eol):
    with open(path, "wb") as f:
        f.write(text.replace("\n", eol).encode("utf-8"))


def read_guid(meta_path):
    try:
        with open(meta_path, "r", encoding="utf-8") as f:
            for line in f:
                m = re.match(r"^guid: (\w+)", line)
                if m:
                    return m.group(1)
    except OSError:
        pass
    return None


def split_docs(text):
    return re.split(r"(?m)^(?=--- !u!)", text)


def find_anchor_transform(prefab_text, name):
    """Return (transform fileID, local x) of the object called name in a prefab file."""
    go_id = None
    for doc in split_docs(prefab_text):
        m = re.match(r"--- !u!1 &(-?\d+)", doc)
        if m and re.search(r"(?m)^  m_Name: " + re.escape(name) + r"\s*$", doc):
            go_id = m.group(1)
            break
    if go_id is None:
        return None, None
    for doc in split_docs(prefab_text):
        m = re.match(r"--- !u!(?:4|224) &(-?\d+)", doc)
        if m and re.search(r"(?m)^  m_GameObject: \{fileID: " + go_id + r"\}", doc):
            p = re.search(r"m_LocalPosition: \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}", doc)
            return m.group(1), (float(p.group(1)) if p else 0.0)
    return None, None


def move_anchor_in_scene(scene_text, station_guid, transform_id, base_x, delta):
    """Add or change an override of the anchor's local x in the Station instance.

    Returns (new text, new x) or (None, error text).
    """
    docs = split_docs(scene_text)
    found = []
    for i, doc in enumerate(docs):
        if doc.startswith("--- !u!1001 &") and re.search(
                r"m_SourcePrefab: \{fileID: 100100000, guid: " + station_guid + r",", doc):
            found.append(i)
    if len(found) != 1:
        return None, "expected one Station instance in the scene, found %d" % len(found)

    lines = docs[found[0]].split("\n")
    start = None
    for k, line in enumerate(lines):
        if line.startswith("    m_Modifications:"):
            start = k
            break
    if start is None:
        return None, "the Station instance has no m_Modifications block"

    new_x = base_x + delta
    if lines[start].rstrip().endswith("[]"):
        lines[start] = "    m_Modifications:"
    else:
        j = start + 1
        while j < len(lines) and (lines[j].startswith("    - ") or lines[j].startswith("      ")):
            if lines[j].startswith("    - target:"):
                t = re.search(r"fileID: (-?\d+), guid: (\w+)", lines[j])
                prop = lines[j + 1].strip() if j + 1 < len(lines) else ""
                if (t and t.group(1) == transform_id and t.group(2) == station_guid
                        and prop == "propertyPath: m_LocalPosition.x"):
                    old = float(lines[j + 2].split(":", 1)[1].strip())
                    new_x = old + delta
                    lines[j + 2] = "      value: " + repr(new_x)
                    docs[found[0]] = "\n".join(lines)
                    return "".join(docs), new_x
            j += 1

    entry = [
        "    - target: {fileID: %s, guid: %s, type: 3}" % (transform_id, station_guid),
        "      propertyPath: m_LocalPosition.x",
        "      value: " + repr(new_x),
        "      objectReference: {fileID: 0}",
    ]
    lines[start + 1:start + 1] = entry
    docs[found[0]] = "\n".join(lines)
    return "".join(docs), new_x


# ---- Reading the measure log

def parse_measure(lines, anchors):
    """Return (per-bay values, problems, printable lines)."""
    per_bay = {}
    problems = []
    shown = []
    for l in lines:
        l = l.rstrip()
        m = POSITION_LINE.match(l)
        s = SCALE_LINE.match(l)
        if m:
            shown.append(l)
            name = m.group(1)
            for bay, aname in anchors.items():
                if aname == name:
                    d = per_bay.setdefault(bay, {})
                    d["origin"] = vec(m.group(2))
                    d["anchor"] = vec(m.group(5))
                    d["pos_ok"] = m.group(6) == "PASS"
                    d["pos_line"] = l
        elif s:
            shown.append(l)
            name = s.group(1)
            for bay, aname in anchors.items():
                if aname == name:
                    d = per_bay.setdefault(bay, {})
                    d["scale_ok"] = s.group(4) == "PASS"
                    d["scale_line"] = l
        elif l.startswith("MEASURE ") and l.endswith("FAIL"):
            shown.append(l)
            problems.append("measurement failed: " + l)
    results = [RESULT_LINE.match(l).group(1) for l in lines if RESULT_LINE.match(l)]
    if not results:
        problems.append("RESULT line is missing")
    elif results[-1] != "PASS":
        problems.append("RESULT is FAIL")
    for bay in sorted(anchors):
        d = per_bay.get(bay, {})
        if "origin" not in d:
            problems.append("no position line for bay %d anchor %s" % (bay, anchors[bay]))
        elif not d["pos_ok"]:
            problems.append("bay %d ship is off anchor %s" % (bay, anchors[bay]))
        if "scale_ok" not in d:
            problems.append("no scale line for bay %d anchor %s" % (bay, anchors[bay]))
        elif not d["scale_ok"]:
            problems.append("bay %d ship scale differs from anchor %s" % (bay, anchors[bay]))
    return per_bay, problems, shown


def main(argv):
    if len(argv) != 2:
        return fail("usage: python agents/checks/check_bay_anchors.py <spec path>")

    spec = os.path.abspath(argv[1])
    if not os.path.isfile(spec):
        return fail("spec not found: " + spec)
    try:
        with open(spec, "r", encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError) as e:
        return fail("spec is not readable JSON: %s" % e)
    scene = data.get("scene") if isinstance(data, dict) else None
    if not isinstance(scene, dict) or not isinstance(scene.get("bays"), list):
        return fail("spec has no scene.bays: " + spec)

    anchors = {}
    for b in scene["bays"]:
        if isinstance(b, dict) and isinstance(b.get("bay"), int) and b.get("anchor"):
            anchors[b["bay"]] = b["anchor"]
    for bay in (1, 2, 3):
        if bay not in anchors:
            return fail("spec bay %d names no anchor" % bay)

    project = find_project(spec)
    if project is None:
        return fail("no Unity project above the spec: " + spec)
    rel = os.path.relpath(spec, project).replace(os.sep, "/")
    if os.path.normcase(rel) != os.path.normcase(TOOL_SPEC_PATH):
        return fail("the Unity tool uses only %s, but got %s" % (TOOL_SPEC_PATH, rel))

    scene_rel = scene.get("path") or SCENE_PATH
    repo_scene = os.path.join(project, scene_rel)
    repo_station = find_station(project)
    if repo_station is None:
        return fail("no " + STATION_NAME + " found under Assets")
    station_guid = read_guid(repo_station + ".meta")
    if station_guid is None:
        return fail("no guid in " + STATION_NAME + ".meta")
    if not os.path.isfile(repo_scene):
        return fail("scene not found: " + repo_scene)

    unity, error = find_unity()
    if error:
        return fail(error)

    repo_before = (sha(repo_scene), sha(repo_station))

    out_dir = tempfile.mkdtemp(prefix="ger_anchors_")
    work = os.path.join(out_dir, "project")
    try:
        copy_project(project, work)
    except (OSError, shutil.Error) as e:
        return fail("could not copy the project: %s" % e)

    copy_scene = os.path.join(work, scene_rel)
    copy_station = os.path.join(work, os.path.relpath(repo_station, project))
    station_before = sha(copy_station)

    problems = []
    try:
        # 1. Build, then measure.
        res, err = run_step(unity, work, BUILD_METHOD, os.path.join(out_dir, "build1.txt"), "build")
        if err:
            return fail(err) if err != "compile errors" else 1
        if res[1] != 0:
            return fail("the builder failed (exit code %d). Log: %s" % (res[1], os.path.join(out_dir, "build1.txt")))

        mlog1 = os.path.join(out_dir, "measure1.txt")
        res, err = run_step(unity, work, MEASURE_METHOD, mlog1, "measure")
        if err:
            return fail(err) if err != "compile errors" else 1
        before, probs, shown = parse_measure(res[0], anchors)
        print("-- before moving any anchor")
        for l in shown:
            print(ascii_text(l))
        for p in probs:
            problems.append("before: " + p)
        for bay in sorted(before):
            d = before[bay]
            if "origin" in d:
                print("bay %d: ship origin %s, anchor %s" % (bay, fmt(d["origin"]), fmt(d["anchor"])))

        if problems:
            print("FAIL: " + ascii_text("; ".join(problems)) + ". Log: " + ascii_text(mlog1))
            return 1

        # 2. Move the Bay2 anchor in the copy of the scene.
        moved_name = anchors[MOVE_BAY]
        station_text, _ = read_text(copy_station)
        tid, base_x = find_anchor_transform(station_text, moved_name)
        if tid is None:
            return fail("anchor %s not found in %s" % (moved_name, STATION_NAME))
        scene_text, eol = read_text(copy_scene)
        new_text, info = move_anchor_in_scene(scene_text, station_guid, tid, base_x, MOVE_DELTA)
        if new_text is None:
            return fail(info)
        write_text(copy_scene, new_text, eol)
        print("-- moved anchor %s local x to %s in the temporary copy of the scene" % (moved_name, info))

        res, err = run_step(unity, work, BUILD_METHOD, os.path.join(out_dir, "build2.txt"), "rebuild")
        if err:
            return fail(err) if err != "compile errors" else 1
        if res[1] != 0:
            return fail("the rebuild failed (exit code %d). Log: %s" % (res[1], os.path.join(out_dir, "build2.txt")))

        mlog2 = os.path.join(out_dir, "measure2.txt")
        res, err = run_step(unity, work, MEASURE_METHOD, mlog2, "measure after the move")
        if err:
            return fail(err) if err != "compile errors" else 1
        after, probs, shown = parse_measure(res[0], anchors)
        print("-- after moving anchor " + moved_name)
        for l in shown:
            print(ascii_text(l))
        for p in probs:
            problems.append("after: " + p)

        if not probs:
            for bay in sorted(anchors):
                b, a = before[bay], after[bay]
                if bay == MOVE_BAY:
                    anchor_delta = tuple(x - y for x, y in zip(a["anchor"], b["anchor"]))
                    ship_delta = tuple(x - y for x, y in zip(a["origin"], b["origin"]))
                    ok = (max(abs(c) for c in anchor_delta) >= MIN_MOVE
                          and close(anchor_delta, ship_delta, DELTA_TOLERANCE))
                    print("%s bay %d: anchor moved %s, ship moved %s"
                          % ("PASS" if ok else "FAIL", bay, fmt(anchor_delta), fmt(ship_delta)))
                    if not ok:
                        problems.append("the bay %d ship did not follow its anchor" % bay)
                else:
                    ok = close(a["origin"], b["origin"], POS_TOLERANCE) and \
                        close(a["anchor"], b["anchor"], POS_TOLERANCE)
                    print("%s bay %d: ship origin %s -> %s (must not move)"
                          % ("PASS" if ok else "FAIL", bay, fmt(b["origin"]), fmt(a["origin"])))
                    if not ok:
                        problems.append("the bay %d ship moved" % bay)

        station_after = sha(copy_station)
        ok = station_before is not None and station_before == station_after
        print("%s %s unchanged by the rebuild" % ("PASS" if ok else "FAIL", STATION_NAME))
        if not ok:
            problems.append(STATION_NAME + " changed")
    finally:
        shutil.rmtree(work, ignore_errors=True)

    repo_after = (sha(repo_scene), sha(repo_station))
    ok = repo_before == repo_after and None not in repo_after
    print("%s repo %s and %s unchanged" % ("PASS" if ok else "FAIL", os.path.basename(repo_scene), STATION_NAME))
    if not ok:
        problems.append("a repo file changed")

    if problems:
        print("FAIL: " + ascii_text("; ".join(problems)) + ". Logs: " + ascii_text(out_dir))
        return 1

    print("OK: every ship is on its anchor, and moving %s moved only the bay %d ship" % (anchors[MOVE_BAY], MOVE_BAY))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
