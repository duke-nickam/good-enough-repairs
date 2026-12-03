#!/usr/bin/env python3
"""Check that no C# script uses OnGUI (the game's UI is built from scenes and prefabs).

Usage:
    python no_ongui.py PATH [PATH ...]
    python no_ongui.py --self-test

PATH is a .cs file or a folder. Folders are scanned recursively, and only
files ending in .cs are read. Prints "FAIL <file>:<line>: <text>" for each hit.
A path that does not exist, cannot be read, or an explicit file that is not a
.cs file is a failure. Scanning zero .cs files is also a failure, so a wrong
folder name cannot pass quietly.
Exits 1 on any failure, 0 when all pass.

--self-test makes a temporary .cs file with OnGUI in the system temp folder
(outside the project), checks that the scan fails on it and prints its file
and line, checks that a missing path fails, and checks that a clean file and
a non-.cs file with OnGUI pass. It removes the temp folder afterwards.
"""
import os
import re
import shutil
import sys
import tempfile

WORD = re.compile(r"\bOnGUI\b")


def scan_file(path, failures):
    """Scan one .cs file. Returns True when it was read."""
    try:
        with open(path, "rb") as f:
            raw = f.read()
    except OSError as e:
        failures.append("FAIL %s: cannot read file (%s)" % (path, e))
        return False
    text = raw.decode("utf-8-sig", errors="replace")
    for n, line in enumerate(text.splitlines(), 1):
        if WORD.search(line):
            failures.append("FAIL %s:%d: %s" % (path, n, line.strip()))
    return True


def run(paths):
    """Returns (failures list, number of .cs files scanned)."""
    failures = []
    scanned = 0
    for p in paths:
        if os.path.isdir(p):
            def on_error(e):
                failures.append("FAIL %s: cannot read folder (%s)" % (e.filename, e))
            for root, dirs, files in os.walk(p, onerror=on_error):
                dirs.sort()
                for name in sorted(files):
                    if name.endswith(".cs"):
                        if scan_file(os.path.join(root, name), failures):
                            scanned += 1
        elif os.path.isfile(p):
            if not p.endswith(".cs"):
                failures.append("FAIL %s: not a .cs file" % p)
            elif scan_file(p, failures):
                scanned += 1
        else:
            failures.append("FAIL %s: path does not exist or is not readable" % p)
    if scanned == 0 and not failures:
        failures.append("FAIL no .cs files found in the given paths")
    return failures, scanned


def self_test():
    problems = []
    tmp = tempfile.mkdtemp(prefix="no_ongui_selftest_")
    try:
        bad = os.path.join(tmp, "sub", "Bad.cs")
        good = os.path.join(tmp, "Good.cs")
        other = os.path.join(tmp, "notes.txt")
        os.makedirs(os.path.dirname(bad))
        with open(bad, "w", newline="\n") as f:
            f.write("class Bad\n{\n    void OnGUI() { }\n}\n")
        with open(good, "w", newline="\n") as f:
            f.write("class Good\n{\n    void Update() { }\n}\n")
        with open(other, "w", newline="\n") as f:
            f.write("OnGUI\n")

        fails, _ = run([bad])
        print("self-test, file with OnGUI:")
        for x in fails:
            print("  " + x)
        if not any(x.startswith("FAIL %s:3:" % bad) for x in fails):
            problems.append("OnGUI in a file was not reported with file and line")

        fails, _ = run([tmp])
        if not any(x.startswith("FAIL %s:3:" % bad) for x in fails):
            problems.append("folder scan did not find OnGUI in a subfolder")
        if any(other in x for x in fails):
            problems.append("a non-.cs file was scanned")

        fails, scanned = run([good])
        if fails or scanned != 1:
            problems.append("a clean file did not pass")

        fails, _ = run([os.path.join(tmp, "missing")])
        if not fails:
            problems.append("a missing path did not fail")
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    if problems:
        for p in problems:
            print("SELF-TEST FAIL " + p)
        return 1
    print("self-test: all pass")
    return 0


def main(argv):
    if not argv:
        print("usage: no_ongui.py PATH [PATH ...]")
        return 1
    if argv == ["--self-test"]:
        return self_test()
    failures, scanned = run(argv)
    if failures:
        for f in failures:
            print(f)
        print("%d failure(s)" % len(failures))
        return 1
    print("no_ongui check: all pass (%d .cs files scanned)" % scanned)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
