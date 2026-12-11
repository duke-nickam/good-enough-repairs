"""Check that the prefab builder stays game-neutral.

Usage:
    python agents/checks/check_builder_generic.py <builder source path> <UX folder> [extra allowed type]...

Example:
    python agents/checks/check_builder_generic.py Assets/Editor/SpecBuilder/PrefabSpecBuilder.cs Assets/Scripts/UX

The builder may always name the UX building blocks it builds with (BUILDING_BLOCKS below:
ISampleView, SampleRequest, SampleValue, TextKeyView, UiParts). Game logic and data types it
cannot name at all: its assembly (SpecBuilder.Editor) does not reference them. Extra type names after the UX folder are
allowed too; a new building block belongs in BUILDING_BLOCKS, with the designer's approval.

What it does:
    - Collects the type names declared (class, struct, enum, interface, record)
      in the C# files under the UX folder. Private nested types are skipped,
      since no other file can name them.
    - Fails and prints each hit (file, line, name, line text) when the builder
      source names any of those types, comments included, other than the
      building blocks and the extra allowed types.
    - Fails when the builder source or the UX folder is missing, or when
      the arguments are incomplete.

Exit code: 0 when all pass, 1 on any failure. Uses only the standard library.
"""

import os
import re
import sys

BUILDING_BLOCKS = {"ISampleView", "SampleRequest", "SampleValue", "TextKeyView", "UiParts"}

DECL = re.compile(
    r"^[ \t]*((?:(?:public|internal|private|protected|static|sealed|abstract|partial|readonly|unsafe|new)[ \t]+)*)"
    r"(?:class|struct|enum|interface|record)[ \t]+([A-Za-z_]\w*)",
    re.MULTILINE,
)


def read(path):
    with open(path, "r", encoding="utf-8-sig", errors="replace") as f:
        return f.read()


def collect_types(ux_folder):
    names = set()
    for root, _dirs, files in os.walk(ux_folder):
        for name in files:
            if not name.endswith(".cs"):
                continue
            text = read(os.path.join(root, name))
            for m in DECL.finditer(text):
                modifiers = m.group(1).split()
                if "private" in modifiers:
                    continue
                names.add(m.group(2))
    return names


def main(argv):
    if len(argv) < 3:
        print("FAIL: missing arguments")
        print("Usage: check_builder_generic.py <builder source path> <UX folder> [extra allowed type]...")
        return 1
    builder, ux_folder = argv[1], argv[2]
    allowed = BUILDING_BLOCKS | set(argv[3:])

    failed = False
    if not os.path.isfile(builder):
        print("FAIL: builder source not found: " + builder)
        failed = True
    if not os.path.isdir(ux_folder):
        print("FAIL: UX folder not found: " + ux_folder)
        failed = True
    if failed:
        return 1

    types = collect_types(ux_folder)
    if not types:
        print("FAIL: no type declarations found in the UX folder: " + ux_folder)
        return 1

    banned = sorted(types - allowed)
    hits = 0
    if banned:
        pattern = re.compile(r"\b(" + "|".join(re.escape(n) for n in banned) + r")\b")
        for number, line in enumerate(read(builder).splitlines(), 1):
            for m in pattern.finditer(line):
                print("FAIL: %s:%d: names UX type %s: %s" % (builder, number, m.group(1), line.strip()))
                hits += 1

    if hits:
        print("%d hit(s). The builder may name only: %s" % (hits, ", ".join(sorted(allowed)) or "(nothing)"))
        return 1
    print("OK: builder names no UX type besides the allowed ones (%d UX types checked)" % len(types))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
