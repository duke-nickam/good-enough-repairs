# Aide manual

Dec 7, 2026 · @Nikola Bulog

## How to use this manual

This manual describes Aide (command `aide`): an AI agent studio that turns a designer's requests into reviewed, merged work on a GitHub board. It is written for the designer and for an LLM chat that helps the designer; give it to a new chat as its first read.

- **Exists today:** the runner, the board flow, the Unity checks, the prefab builder and the working rules, all inside the Good Enough Repairs repo.
- **Planned:** a separate runner repo with modules, project templates, and the `aide new` and `aide init` commands. Sections that describe planned parts say so.
- **For a chat assistant:** follow the rules in "Rules for the designer and the chat assistant"; when a planned command does not exist yet, say so and use today's way.

## The parts

The system has one runner, modules that plug into it by project type, general agent roles, and each project's own `.aide/` folder: a hidden tool folder, like `.github/`, so nothing else in the project names the tool.

| Part | What it holds | Where it lives |
| --- | --- | --- |
| Core runner | Requests, epics and tasks on the board; agent calls through `claude -p`; reviews, attempts, budgets and stops; the working rules | Runner repo (planned: `aide`); today `agents/` in Good Enough Repairs |
| Modules | One per project type. The Unity module: the prefab builder and layout saver (a Unity package), Unity checks, plan rules such as one `.asmdef` per folder, Unity conventions for prompts, the Editor-open stop, its project template | Runner repo, `modules/<name>/` (planned) |
| Roles | General agent roles (Director, Programmer, Lead Programmer, QA Automation Engineer, UX Designer, Economy Balancer); a module may add its own (Technical Artist for specs) | Runner repo, `roles/` (planned) |
| Project | The game: GDD, plans, data, art, specs; the `.aide/` folder with `settings.json` (runner source, modules, roles, budgets), role notes and project-only checks | The project's own repo |

The runner knows which modules a project enables from `.aide/settings.json` and asks each enabled module at fixed points: before a pass, when it validates a plan, when it builds an agent's prompt, and when it reads a check's output. A disabled module is never asked.

There is one runner repo and one local clone. Every project uses that clone in editable mode, so all projects run the latest runner code.

## One-time setup per PC

Each PC needs the tools once; after that the `aide` command works in any project folder.

1. Install Git (GitHub Desktop and Git for Windows), Python 3, Unity Hub with the Unity version you use, and the GitHub CLI (`gh auth login`).
2. Install the Claude Code CLI and sign in with `claude auth login`. The runner calls `claude -p` with this login; no API key.
3. Clone the runner repo and install it in editable mode: `pip install -e <clone folder>` (planned; today the runner is run as `python agents/crew.py` inside the project).
4. Claude desktop app: sign in, and use "Add folder" in a chat for each project folder, so the chat can read and write its files.
5. Optional: set `UNITY_PATH` to the Unity editor, for checks run by hand.

## Starting a new project

A new project takes six steps; after them, the first request can go on the board.

1. **Create the project.** For Unity, create it in Unity Hub, then make the folder a Git repo and publish it to GitHub (GitHub Desktop). Unity must create its own folders first.
2. **Install the system into it (planned: `aide init --modules unity`).** Run inside the project folder. It reads the Unity version, the Unity path, the GitHub repo and the project name, and asks only for what it cannot find. It creates only project files and never overwrites an existing one:

| File | Filled with |
| --- | --- |
| `.aide/settings.json` | Runner source (repo, local clone, branch), modules, project name, GitHub repo, Unity version and path, default budgets, enabled roles |
| `.aide/roles/`, `.aide/checks/` | Empty, for project-only role notes and checks |
| `docs/GDD.md`, `docs/production-plan.md`, `docs/handoff.md` | Skeletons with section headings |
| `docs/technical-design.md` | The module's conventions (Unity: assemblies, Logic without engine references, sample views for screenshots, TextMeshPro, Input System) |
| `.github/ISSUE_TEMPLATE/` | Request and task templates for the board |
| `.gitattributes`, `.gitignore` | LF line endings; the module's ignore list |
| Unity: `Assets/Scripts/Logic`, `Data`, `UX`, `Tests/EditMode` | Folders with their assembly definitions |
| Unity: `Packages/manifest.json` | One line: the Aide Unity package (prefab builder, layout saver) by Git URL |

3. **Create the board:** `aide setup` (today: `python agents/crew.py setup`) makes the GitHub labels, statuses and project board.
4. **Write the GDD and the production plan** with a chat assistant. The plan's MVP scope becomes the Director's standing goal.
5. **Write the project part of the technical design:** the systems, the game data files, the screens. An early version saves the agents guessing.
6. **Create a Claude Project for the game** with its description (who you are, how you work) and the handoff.

Decide on day one: the UI system (sprites or uGUI), TextMeshPro for all text, where hand-made art lives (`Assets/Art`), and which prefabs are built from specs and which are hand-made.

## The work loop

Every change goes through the same loop: you post it, the agents plan and build it with reviews, and you play-test and merge it.

&#91;embedded content: the work loop · 9 steps, 4 of them yours\]

A task gets up to three attempts; a reviewer's rejection sends it back to the agent, and the same rejection twice sends it to you. Answer on the issue and run `todo N`, or accept the result with `crew.py done N`. When every task of an epic is done, the runner opens one pull request; you play-test the epic branch, squash-merge, and close the request (or let the Director close it).

## Rules for the designer and the chat assistant

These rules come from weeks of real runs; most of them exist because breaking them once cost hours or millions of tokens.

**Requests**

- A request is a goal plus "Done when": what the player sees, the tests, the screenshot, and "I play a day and …". The GDD says what must be clear; agents decide how.
- Say what is out of scope, and what the reviewers must not reject for (layout outside the task, art choices).
- Two requests that change the same file run one after the other: two open tasks may not write one file.

**Card review before `todo`** (the chat assistant checks every planned card against the code)

- Files: every file that must change is listed, new ones marked "(new)"; no guessed paths.
- The one piece that owns a job does it (for example one spawner makes Part objects); no second lookup.
- Tools and check arguments are right (a wrong folder in a check cost three attempts).
- What lives in code and what lives in specs is right: specs set objects, sprites, positions, sorting, links and `hidden`; they cannot set script values.
- No builder change unless truly needed; the current Unity API, no legacy (TextMeshPro, Input System, SortingGroup for sprites).
- Explain each proposed edit in game terms first; check how the code really does a thing before copying it.

**Working rules for agents** (in the runner's prompts)

- Capabilities follow need, never a named agent; a tool knows its job, not the game.
- Misleading information is a problem whoever wrote it, the designer and the card included: name it and propose the fix.
- Changes that need the designer first (packages, project settings, licensed assets, upgrades, weaker tests) are asked, and a rejection is a valid answer.

**Costs**

- A small epic run by the agents costs about 1 to 3 million tokens (planning about 0.7M, code status about 0.6M after each merge to main). A number or spec change is cheaper by hand.
- Close a play-tested request yourself on GitHub instead of a runner pass only for closing.

**Stops** (the runner stops without counting an attempt)

- Usage limit, expired Claude login, the Unity Editor open on the project. Close Unity before every run.
- Uncommitted changes: commit new `.meta` files, discard prefabs and scenes a check rebuilt.

**Files and Git**

- Specs are the source of built prefabs: after a hand change, run Save layout to specs (positions and scales only); sorting and `hidden` go into the spec by hand.
- LF line endings, plain "-" dashes, dates with time zone.
- Commits: summary and description given separately; unrelated changes in separate commits; runner fixes on main.
- The chat assistant delivers files only while the runner is stopped, checks the branch first, and verifies each file after writing.
- Logs: paste the runner log only when it ends with "Stopped:" and an error; otherwise "check" is enough.

## Changing the runner

All projects run the same live runner code from one local clone, so a runner fix made while working on one project reaches every project at once.

- Each project names its runner in `.aide/settings.json`, for example `"runner": {"repo": "https://github.com/duke-nickam/aide", "local": "C:/Rad/aide", "ref": "dev"}`. `aide setup` installs from there, and the runner prints its repo and commit at start.
- Commit (or undo) runner changes before switching projects, so the shared code is never half done.
- A change that takes days gets its own Git worktree on a branch; the project doing it points `local` there until the change is merged.
- Tag a known-good state now and then (`v1`, `v2`). A project that needs stability, for example near a deadline, sets `ref` to a tag and reinstalls.
- The Unity package pins the same way: its Git URL in `Packages/manifest.json` ends with `#dev` or a tag.
- To separate a project: fork the runner repo, clone it, point that project's `repo` and `local` at the fork, and run `aide setup` again. The other projects change nothing.

## Moving to another Claude account

Everything a project needs lives in its Git repo except its Claude Project, which is rebuilt from one import file. Claude files stay out of the project's repo, as if only people worked on it.

Each project keeps one import file in a shared folder outside every repo, named after the project followed by IMPORT (for example `Good Enough Repairs IMPORT.md`). It holds the Project description first, then the handoff. The Project holds only this file; the GDD, plans and README are read from the repo through the folder added in the desktop app, so no copy goes out of date.

1. Before the switch: Claude refreshes the import file from the Project's description and handoff, and anything worth keeping from chats and artifacts (such as this manual) is saved as a file.
2. On the new account: create the Project, paste the file's description part into the Project description, and add the whole file to the Project knowledge.
3. On the PC: `claude auth logout`, then `claude auth login` with the new account, never while the runner works; check it with one real call: `claude -p "Say ok"`.
4. In the Claude desktop app: sign in, add the project's folder (the + menu in a chat, "Add folder"), and check that the built-in browser is signed in to GitHub.
5. Start the first chat with "Read the handoff."

Chat history and artifacts stay in the old account.

## From today's repo to this system

The split happens in three steps, and the runner is extracted only when a second project starts, because a reusable part is proven only once something else uses it.

1. **Inventory:** list every file and rule in Good Enough Repairs and mark it core, Unity module, role or project.
2. **Fix the leaks inside this repo:** the Unity things that sit in the core today become the Unity module's first contents.
   - the Editor-open stop (the `Temp/UnityLockfile` check);
   - the one-`.asmdef`-per-folder plan rule;
   - the legacy-API table and Unity wording in agent prompts;
   - screenshot reading that expects the builder's "SCREENSHOT:" lines (the general idea, a check that produces images for review, stays in the core).
3. **Extract:** move the core, the Unity module, the roles and the templates to the runner repo; Good Enough Repairs keeps only its `.aide/` folder and becomes the first project that uses it.

Open runner improvements to carry along: reset files that checks rebuilt at the start of a run, commit new `.meta` files with each task, let a UX review treat problems outside the task as notes, let the Director's answer change a check line, save sorting and `hidden` in Save layout to specs, and cut planning and code status costs.


# Inventory

Every file of today's agent system in Good Enough Repairs, and where it goes when Aide is split out (step 1 of "From today's repo to this system"). "Split" means the file mixes kinds and is divided first, in step 2. As of Dec 10, 2026 (CET).

## Runner (`agents/`)

| File | Goes to | What to split or change |
| --- | --- | --- |
| `crew.py` | Core, split | Becomes the `aide` command. To the Unity module: reading the Unity and package versions, the Unity path check, the Editor-open stop. Its header names the game. |
| `board/runner.py` | Core, split | To the Unity module: `.meta` files for `Assets/`, the Editor-open stop (`Temp/UnityLockfile`), screenshot names from `.spec.json`, `.cs` and `.asmdef` in the plain-text rule. The paths `docs/crew/` and `agents/checks/` become settings. |
| `board/agents.py` | Core, split | The Director's planning prompt explains Unity work (EditMode check, specs and the builder, the Technical Artist's flow, `MADE:` and `SCREENSHOT:` lines): it becomes the module's plan rules. The list of files only Unity writes goes to the module. |
| `board/model.py` | Core | The fixed list of ten agents becomes the roles enabled in settings. |
| `board/github.py`, `board/local.py`, `board/priority.py` | Core | No Unity or game references. |
| `board/workspace.py` | Core, split | To the Unity module: the Unity folders left out of the file list and the `.meta` handling. The mock file list names game files. |
| `board/mock.py` | Core | The scripted demo; its sample tasks are game-themed and use Unity paths. |
| `style_loop.py` | Project | Generator, Evaluator and Refiner for the mechanic's lines; the loop itself could become a general tool later. |

## Settings (`agents/board/settings.json`)

| Values | Goes to |
| --- | --- |
| `repo`, `project_owner`, `project_title`, `gdd`, `production_plan`, `reads` (GDD section names per role), `token_budget` | Project (`.aide/settings.json`) |
| `unity_path` | Project, read by the Unity module |
| `director_autoplan`, `autoapprove_tasks`, `design_note_review`, `note_revise_rounds`, `max_attempts`, `check_retries`, `poll_minutes`, `sound`, `goal_epic_limit`, `check_timeout`, `models`, `retry_models` | Core defaults; a project overrides only what it needs |

## Roles (`agents/board/roles/`)

| File | General role | Unity module | Project note |
| --- | --- | --- | --- |
| `_rules.md` | The five rules, writing style | Never write scene, prefab, asset or `.meta` files | "Good Enough Repairs, Unity 6, ten agents" |
| `director.md` | Planning, goals, questions, reviews, design notes | - | "The ten agents in the GDD"; the `docs/crew/` path |
| `programmer.md` | Logic, design note first, current APIs, numbers and text from data | Unity 6, EditMode tests, the builder tool, `JsonUtility` limits | Namespace `GoodEnoughRepairs`; bays, parts, inventory, junkyard; the technical design path |
| `lead_programmer.md` | Reviews code against the task and the design | Logic without engine references, assemblies | The technical design path |
| `qa_automation_engineer.md` | Bots, tests, rules for check scripts | `UNITY_PATH`, `MADE:` and `SCREENSHOT:` lines | The buyer/swapper simulation; the `agents/checks/` path |
| `qa_playtester.md` | Tests as a player, reports | - | Lost parts, stuck ships |
| `ux_designer.md` | Layouts, screenshot reviews, player text | - | The mechanic's voice, the swap trick, no economy numbers in text, the required levels |
| `economy_balancer.md` | Changes numbers, never rules | - | Prices, payments, scrap, the 7-day ramp; buying loses, swapping wins |
| `technical_artist.md` | - | The whole role: specs for the builder | The technical design path |
| `artist.md`, `sound_designer.md` | Text specs for images and sounds | - | Ships, station, junkyard; clunks and rings |

## Checks (`agents/checks/`)

| Check | Goes to | Note |
| --- | --- | --- |
| `build_unity.py`, `editmode.py`, `unity_common.py`, `no_ongui.py` | Unity module | `unity_common.py` should also read `unity_path` from settings |
| `check_builder_generic.py`, `check_builder_in_place.py`, `check_builder_no_diff.py`, `check_screenshot_skip.py` | Unity module (builder tests) | They take the game's specs as examples |
| `build_webgl.py` | Unity module, split | Calls the game's own `GoodEnoughRepairs.EditorTools.WebGlBuild` |
| `content.py` | Project | Mechanic lines, day briefs, part catalog |
| `simulate.py` | Project | The buyer/swapper economy simulation |
| `check_bay_anchors.py`, `measure_ship_in_bay.py` | Project | Bays and ships; `check_bay_anchors.py` fails today |

## Unity editor tools and tests (`Assets/`)

| File | Goes to | What to split or change |
| --- | --- | --- |
| `Editor/PrefabSpecBuilder.cs` | Unity package, split | Not game-neutral yet: loads `balance.json` and the content files, knows the bays (`Bay1`-`Bay3`, `GameRules.DockingBays`), makes a game `Run` for samples. The biggest piece of step 2. |
| `Editor/SpecLayoutSaver.cs` | Unity package, split | Menu "Tools/Good Enough Repairs/...", the main scene path, `StationView` |
| `Scripts/UX/ISampleView.cs` | Unity package, split | The builder's sample interface takes the game's `Run` and `BalanceData` |
| `Editor/BuilderInPlaceCheck.cs` | Unity package (test tool) | Uses the game's ship spec as its example |
| `Editor/WebGlBuild.cs` | Unity module, split | The WebGL build is general; the main scene, `StationView` and `GameData` are the game's |
| `Editor/ShipInBayMeasure.cs` | Project |  |
| `Editor/GoodEnoughRepairs.Editor.asmdef` | Split | The package gets its own assembly, without the game's references |
| `Tests/EditMode/GenericBuilderTests.cs`, `ScreenshotChangeTests.cs` | Unity package tests |  |
| Other EditMode tests | Project |  |

## Docs and templates

| File | Goes to | Note |
| --- | --- | --- |
| `docs/agent-board-plan.md` | Core, into this manual | Board, statuses, task flow |
| `docs/crew/technical-design.md` | Project, split | Its Unity conventions (assemblies, section 9 Technology choices) become the module's template; the file becomes `docs/technical-design.md` |
| `.github/ISSUE_TEMPLATE/request.yml` | Core template |  |
| `.gitattributes`, `.gitignore` | Templates | LF endings (core); the Unity ignore list (module) |
| `docs/style-guide.md`, the GDD, the production plan, `docs/how-it-was-built.md`, assignment docs | Project |  |
