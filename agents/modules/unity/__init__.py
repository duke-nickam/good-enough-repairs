"""Unity module: what the runner needs to know about a Unity project. The core asks it through the hooks listed in
modules/__init__.py; nothing here knows the game."""
import json
import os
import pathlib
import re
import tempfile

ASCII_ONLY = (".cs", ".asmdef", ".asmref")
CODE_FOLDERS = ("Assets/Scripts", "Assets/Editor", "Assets/GameData", "Assets/Prefabs")
INDEX_SUFFIXES = (".cs", ".asmdef")
UNITY_MADE = (".unity", ".prefab", ".asset", ".meta")  # files only Unity writes
HIDDEN = ("Assets/Settings/", "ProjectSettings/", "Packages/", "UserSettings/")
ROLES = pathlib.Path(__file__).resolve().parent / "roles"
SHOTS = "ger_shots"  # the builder's screenshot folder in the temp folder

PLAN_RULES = """Unity project rules: code is C#, and unit tests are EditMode tests. Every task that writes C# lists the
check "python agents/checks/editmode.py ." (Unity compiles the project and runs its EditMode tests), once that script
exists. The programmer's editor tools include the builder tool. The technical_artist's tasks are reviewed by the
ux_designer from screenshots. The technical_artist does not program: it writes specs (JSON) that the programmer's
builder tool turns into scenes and prefabs, and a check runs the tool in Unity; list the scene or prefab in no task's
files. Everything the player sees (panels, screens, every object in the world) is a prefab from a spec, never built in
code at runtime: the programmer writes the view script and extends the builder tool if the spec needs something new,
then a technical_artist task writes the spec, depending on it. A check that runs Unity prints "MADE: <path>" for each
file Unity made (the runner commits them). A screenshot name is the "screenshot" value of a spec (a spec the plan
writes may add one: <spec name>.png)."""


def project_info(root):
    """The project's Unity and package versions, read fresh each pass, so agents write for the versions in use."""
    root = pathlib.Path(root)
    parts = []
    pv = root / "ProjectSettings" / "ProjectVersion.txt"
    if pv.is_file():
        for line in pv.read_text(encoding="utf-8").splitlines():
            if line.startswith("m_EditorVersion:"):
                parts.append("Unity " + line.split(":", 1)[1].strip())
    manifest = root / "Packages" / "manifest.json"
    if manifest.is_file():
        deps = json.loads(manifest.read_text(encoding="utf-8")).get("dependencies", {})
        parts += [f"{k} {v}" for k, v in sorted(deps.items()) if not k.startswith("com.unity.modules.")]
    return ", ".join(parts)


def check_report(settings):
    unity = settings.get("unity_path") or ""
    if not unity:
        return [("Unity", None, "unity_path is empty in settings.json; the EditMode test check needs Unity.exe's path")]
    if pathlib.Path(unity).is_file():
        return [("Unity", True, unity)]
    return [("Unity", False, f"not found: {unity}")]


def editor_open(root):
    """True when a running Unity Editor holds the project's lock file (Temp/UnityLockfile). A lock file left by a
    crash is not held, so it does not count. Only Windows locks the file this way; elsewhere this returns False."""
    lock = pathlib.Path(root) / "Temp" / "UnityLockfile"
    if os.name != "nt" or not lock.is_file():
        return False
    try:
        with open(lock, "a"):
            return False
    except OSError:
        return True


def busy(root, script=None):
    if script is not None and "unity_common" not in script:
        return None  # a check that does not run Unity
    if editor_open(root):
        return "the Unity Editor has this project open, so no Unity check can run. Close Unity"
    return None


def check_env(settings):
    return {"UNITY_PATH": settings.get("unity_path", "")}  # for the EditMode test check


def check_line(key, value, ws):
    """MADE: a file Unity made in the check. SKIPPED: the builder kept this spec's current screenshot."""
    if key == "MADE" and value.startswith("Assets/") and ".." not in value:
        return ("made", value)
    if key in ("SKIPPED", "SKIPPED (unchanged)") and value.endswith(".spec.json"):
        name = spec_shot_name(ws.read(value))
        if name:
            return ("current", name, str(pathlib.Path(tempfile.gettempdir()) / SHOTS / name))
    return None


def metas(files):
    """The .meta of every written file under Assets/ and of its folders: Unity writes them when a check imports
    the files, so the designer never has to open Unity to make them. Missing ones are skipped at commit."""
    out = set()
    for path in files:
        if not path.startswith("Assets/"):
            continue
        out.add(path + ".meta")
        parts = path.split("/")
        for k in range(2, len(parts)):  # Assets/X, Assets/X/Y, ... (Assets itself has no .meta)
            out.add("/".join(parts[:k]) + ".meta")
    return sorted(out)


def commit_extras(written, made):
    """written: path -> content (None = deleted). A deleted file's .meta goes too; Unity's files get their .meta."""
    return ([p + ".meta" for p, c in written.items() if c is None] + [p + ".meta" for p in made]
            + metas(written))


def hidden(path):
    return path.endswith(".meta") or path.startswith(HIDDEN)


def companions(path):
    return [path + ".meta"]  # Unity's .meta goes with its file


def source_code(path):
    return path.endswith(".cs")


def describe_code(path, text):
    if not path.endswith(".cs"):
        return None
    types = re.findall(r"\b(?:class|struct|enum|interface)\s+(\w+)", text)
    methods = sorted(set(re.findall(r"\bpublic\s+(?:static\s+)?[\w<>\[\],. ]+?\s+(\w+)\s*\(", text)))
    return f"{path}: {', '.join(dict.fromkeys(types))}" + (f" - {', '.join(methods)}" if methods else "")


def file_problems(f, repo_files):
    if f.endswith(UNITY_MADE):
        return [f"may not write {f!r}: Unity scene, prefab, asset and .meta files come from Unity (the editor, an "
                "editor script or MCP), never from an agent writing them by hand"]
    if not f.endswith(".asmdef") or not repo_files or f in repo_files:
        return []
    # a new file that duplicates an existing one: a second .asmdef in a folder stops the whole Unity compile
    folder = f.rsplit("/", 1)[0] if "/" in f else ""
    same = sorted(x for x in repo_files if x.endswith(".asmdef") and (x.rsplit("/", 1)[0] if "/" in x else "") == folder)
    if same:
        return [f"{f} is a new assembly definition, but its folder already has {same[0]}: one folder holds one "
                "assembly, so change that file instead"]
    return []


def task_problems(k, t, repo_files):
    p = []
    files = t.get("files") or []
    if t.get("agent") == "technical_artist" and any(not f.endswith(".json") for f in files):
        p.append(f"{k}: the technical_artist does not program: it writes only specs (.json); code such as "
                 "the builder tool is a programmer task")
    for f in files:
        if f.startswith("Assets/") and f not in (repo_files or ()) and \
                any(x.endswith(".asmdef") for x in repo_files or ()):  # new file: one new folder level at most
            parent = f.rsplit("/", 1)[0] if "/" in f else ""
            grand = parent.rsplit("/", 1)[0] if "/" in parent else ""
            known = {x.rsplit("/", 1)[0] for x in repo_files if "/" in x}
            while True:  # every folder above a file is a folder too
                more = {d.rsplit("/", 1)[0] for d in known if "/" in d} - known
                if not more:
                    break
                known |= more
            if parent and parent not in known and grand not in known:
                p.append(f"{k}: {f} is a new file in a folder that does not exist ({parent}); check the "
                         "folder against the repo's file list")
    for f in files:  # a spec with its own measure check must run it, so a change cannot shift the look
        m = re.search(r"([^/]+)\.spec\.json$", f)
        script = f"agents/checks/measure_{m.group(1)}.py" if m else None
        if script and script in (repo_files or ()) and \
                not any(c.split()[1:2] == [script] for c in t.get("checks") or []):
            p.append(f"{k}: it writes {f}, so it must also run `python {script} {f}`")
    return p


def expected_reviewer(task):
    return "ux_designer" if task.get("agent") == "technical_artist" else None


def spec_shot_name(text):
    """The "screenshot" file name in a spec's JSON text (it may sit inside the prefab object), or None."""
    try:
        stack = [json.loads(text or "")]
    except ValueError:
        return None
    while stack:
        node = stack.pop()
        if isinstance(node, dict):
            value = node.get("screenshot")
            if isinstance(value, str) and value.endswith(".png") and "/" not in value and "\\" not in value:
                return value
            stack.extend(node.values())
        elif isinstance(node, list):
            stack.extend(node)
    return None


def screenshot_names(ws):
    """The "screenshot" names in the repo's specs."""
    names = set()
    for f in ws.list_files().splitlines():
        if f.endswith(".spec.json"):
            name = spec_shot_name(ws.read(f))
            if name:
                names.add(name)
    return names


def planned_screenshots(paths):
    """A spec a plan writes may add a screenshot: <spec name>.png."""
    return {f"{m.group(1)}.png" for f in paths for m in [re.search(r"([^/]+)\.spec\.json$", str(f))] if m}


def role_notes(agent):
    p = ROLES / f"{agent}.md"
    return p.read_text(encoding="utf-8").strip() if p.is_file() else ""


def plan_rules():
    return PLAN_RULES
