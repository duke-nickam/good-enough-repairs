"""Modules: one per project type, switched on in agents/board/settings.json, e.g. "modules": ["unity"].

The runner core knows no engine or tool. It asks the enabled modules at fixed points; a module is a package in this
folder that defines any of these hooks (one it does not define is skipped):

  project_info(root)            -> text: versions the agents write for ("Unity 6000.4.0f1, ...")
  check_report(settings)        -> [(name, ok, text)] for `crew.py check`; ok None is a note
  busy(root, script)            -> text or None: a tool the designer has open blocks the checks (script None: the
                                   pass start; else the check script's text, before it runs)
  check_env(settings)           -> dict of environment variables for the check scripts
  check_line(key, value, ws)    -> ("made", path) or ("current", screenshot name, path) or None, for a check's
                                   "KEY: value" output lines the core does not read itself
  commit_extras(written, made)  -> files the tool made next to the written ones, committed with the task
  hidden(path)                  -> True: left out of the repo's file list for agents
  companions(path)              -> files deleted together with this one
  source_code(path)             -> True: the project's source code (reviewed by the Lead Programmer)
  describe_code(path, text)     -> one line about a code file for the code index, or None
  file_problems(path, files)    -> why no agent may write this file
  task_problems(key, task, files) -> plan rules for one task
  expected_reviewer(task)       -> the fixed reviewer of a task, or None
  screenshot_names(ws)          -> the screenshot names the repo's files make
  planned_screenshots(paths)    -> the screenshot names new files in a plan will make
  role_notes(agent)             -> extra role text ("_rules" for every agent)
  plan_rules()                  -> extra rules for the Director's plans

and these values (tuples, added to the core's): ASCII_ONLY (code suffixes that must be plain ASCII), CODE_FOLDERS and
INDEX_SUFFIXES (what the code index lists)."""
import importlib

ENABLED = []


def enable(names):
    ENABLED[:] = [importlib.import_module(f"{__name__}.{n}") for n in names or []]


def each(hook, *args):
    return [getattr(m, hook)(*args) for m in ENABLED if hasattr(m, hook)]


def first(hook, *args):
    return next((r for r in each(hook, *args) if r is not None), None)


def any_true(hook, *args):
    return any(each(hook, *args))


def text(hook, *args):
    return "\n\n".join(r for r in each(hook, *args) if r)


def items(hook, *args):
    return [x for r in each(hook, *args) for x in r or []]


def values(name):
    return tuple(x for m in ENABLED for x in getattr(m, name, ()))
