# Good Enough Repairs IMPORT

One file to set up the Claude Project for Good Enough Repairs on any Claude account. Refreshed Dec 11, 2026 (CET).

1. Create the Project and paste PART 1 (everything between the two PART lines) into the Project description.
2. Add this whole file to the Project knowledge: PART 2 is the handoff.
3. Start the first chat with "Read the handoff."

===== PART 1: Project description =====

# Good Enough Repairs - capstone project (ELVTR AI game dev course)

## Me
Nikola Bulog. Designer and solo developer, years of Unity experience. Course host: Joshua Burdick. Graders sign comments (e.g. Avery Shelley).

## The game
Good Enough Repairs: 2D management/repair puzzle in Unity 6 (URP 2D). The player is a space mechanic; ships dock with weak parts and the winning move is swapping parts between ships instead of buying new ones. GDD v1.6 in the repo (docs/); the whole game runs as code alone, how is in docs/crew/technical-design.md. Assignments 1-7 and the capstone submitted. Current state: the handoff in this Project (read it first).

## Repo
- GitHub: https://github.com/duke-nickam/good-enough-repairs (public)
- Local: C:\Rad\Juniti\__Learn\good-enough-repairs
- The repo root is the Unity project. Agents in agents/ (outside Assets/), GDD, plans and crew docs in docs/.
- The GDD, plans, README and crew docs are read from the repo when needed; they are not copied into this Project.
- Code: Assets/Scripts/Logic (noEngineReferences), Data, UX, Bots, Tests/EditMode, one assembly each.
- Each assignment is submitted as a tag link: .../tree/assignment-N (the final game: capstone) on the last commit before submitting. Tags are never moved after submitting.
- Tools: GitHub Desktop and Git for Windows (Notepad++ as Git editor). Claude Code CLI for running real agents.

## Agent system
Agent board: runner `python agents/crew.py` (setup | check | run | --watch | --mock | todo | done | triage), agents run through `claude -p` with my Claude login, no API key. Plan: docs/agent-board-plan.md. Board: https://github.com/users/duke-nickam/projects/1. Every request is a goal with a "done when" the designer confirms; the Director keeps the standing goal (MVP scope in docs/production-plan.md) and plans epics by priority.

## How to work with me
- Ask before creating new files or making changes I did not request. When unsure, ask.
- Keep text short; don't grow documents. Only needed changes.
- Plain "-" dashes, never long dashes.
- Dates with timezone, e.g. "Oct 22, 2026 (CEST)"; I'm in Central European Time. Course deadlines are in ET.
- LF line endings for all files.
- The GDD says WHAT must be clear; agents (UX Designer, Economy Balancer) decide HOW and which numbers.
- Out-of-scope and post-release items get one line, not sections.
- For assignments: treat each one as if it were just posted; address the previous grader feedback in the next assignment's work.

===== PART 2: Handoff =====

# Handoff - state after Assignment 7, studio crew

Written Nov 19, 2026 (CET), updated Dec 11, 2026 (CET). Read this first in a new chat.

Account move: one import file, `Good Enough Repairs IMPORT.md`, in `C:\Rad\Juniti\__Learn\Claude imports` (was "Claude account move", renamed by the designer; it holds the Claude import files of all projects, other AIs may need different ones). It holds the Project description first, then the handoff; it replaces the old IMPORT.md, project description and handoff copies. Claude refreshes it before a switch, not on every update. Last day to switch: Dec 12, 2026 (CET), when the current subscription ends. Saved there as files on Dec 11 (artifacts stay in the old account): `Aide manual.md` (both tabs, without the work loop diagram), `Aide manual.pdf` (the manual tab with the diagram) and `Good Enough Repairs - AI Pipeline Audit and Cost Analysis.md` (the A7 audit source; the PDF with its charts is `docs/assignment-7/audit.pdf`). The general steps are in the Aide manual, "Moving to another Claude account".

## Capstone (final playable game) - SUBMITTED Dec 7, 00:20 (CET)
- Submitted with the itch.io secret link and a cut gameplay video. Tag `capstone` is on the submitted commit; never move it. Later builds are uploaded separately or clearly marked (graders may play later).
- Dec 6 evening, all merged on main: ship pictures (request #258, epic #259, PR #262: ShipView fighterPicture/freighterPicture, sorting -15), ships fly in and out (request #263, epic #264, PR #267: ShipFlight, ship UI grouped under ShipUI, next ship waits for the previous to leave; designer tuned the motion with animation curves as ShipView code defaults), empty bay draws nothing (Frame and Inside removed, label hidden), art in Assets/Art (Station: backdrop from Leonardo, DockingClamp.png by Claude in a Bay prefab child Clamp, scale 0.75; Ships: Fighter.png, Freighter.png from Leonardo with Image Ref of the jam ships, 144 px/unit), README credit to Luka Tilinger (jam ship designs), Leonardo.Ai and Claude.
- A6 feedback (style guide): record a bankruptcy run (the hardest rule, taking the loss without self-pity); Director scores wobbled (R2 n/a vs a number).
- Done (all play-tested by the designer): OnGUI removed (epic #109); day shown (epic #194); generic prefab builder (epic #202); fallback hint (epic #64); day start screen (epic #60); run end screen (epic #62); hint marks a working move (epic #218) and the part that looks worthless (epic #227); hint banner in TextMeshPro (epic #231); inventory part names (epic #236, PartLabelView). Dec 6: one part look and a dragged part (request #244, epic #245, PR #250: Part prefab with PartView, PartSpawner makes and removes Part objects from game events, slots only hold a part, SortingGroup for the drag, builder links to a prefab file and builds specs in dependency order); the hint marks the part itself (request #251, epic #252, PR #256: the marker is on the Part, set through PartSpawner; slot markers and MarkerFrame removed).
- Designer layout (Dec 6, by hand on main): bay anchors moved in Station.prefab so the third ship fits on screen.
- Done by hand (Dec 6): request #257 "Inventory slots are the size of a part", closed: inventory_panel.spec.json written on the PC (slot area 3.25 x 0.525 = the Part at the slot's 1.25 anchor scale; column centers +-1.825, row pitch 0.625 from 1.6875 down, gaps kept: 0.4 between columns, 0.1 between rows, 0.2 to the panel side; panel back 7.3 x 4.725 at y 0.0375, top edge unchanged; bin 6.7 wide at y -1.825, its texts moved with it).
- README (Dec 5): title, play link, How to play, About; earlier sections moved unchanged to `docs/how-it-was-built.md`.
- After the deadline: migrate all text to TextMeshPro (designer Dec 5); new work uses TMP already.
- Busy days: cut item 4 of the production plan, applied in epic #59 (every day quiet). They wait in epic #61 (needs a run clock). Designer Dec 4: ignore the busy wording for now.
- Upkeep stays at the start of the day (designer Dec 4); credits may go below 0 during the day, bankruptcy only at day end.
- Unity CLI (Unity Hub installs it): could run checks in the open Editor. It would not replace the builder: specs stay the source.

## Assignment 7 - submitted Nov 30, 03:43 (CET)
- Tag `assignment-7` at `dbc4e68` (README: play link on top, pipeline audit page). Never move it again.
- Submitted in Google Classroom: the course's Google Doc (all fields filled, https://docs.google.com/document/d/1Grz7Bx9Zf5DHMuTuqlqynvVfKcbJnKFlnmjLucv3xRQ) plus link attachments: tag link, itch.io secret link (also at the top of the README), three videos (run 1 https://youtu.be/HbIsbui5tnc, run 2 at 8x with chapters https://youtu.be/USGO1s9Bbm8, Unity https://youtu.be/bL-P8gceRUA), audit PDF `docs/assignment-7/audit.pdf` (22 pages; source Doc https://claude.ai/artifact/KLCroYkq7yLcFmMtz2L2GV, saved as a file in Claude imports).
- A5 feedback answered: code status report in the gap pass; A5 run log `docs/assignment-5/goal-run.md`.
- Rubric lesson for next time: read the course's Google Doc template early; it asked for a playable link on top of the README and a ~1 page audit in the README, which the assignment text did not say.
- Next: wait for the A7 grade and address its feedback in the next assignment.

## Where things stand
- GDD v1.6 at `docs/Good Enough Repairs - GDD.md`. Technical design `docs/crew/technical-design.md` (no run clock yet, StartDay docks at once; section 9 Technology choices). Game data: `Assets/GameData/` via GameDataAsset (TextAssets) on StationView. How it was built: `docs/how-it-was-built.md`.
- The game's UI is world-space sprites (SpriteRenderer, sorting order, SortingGroup) and TextMeshPro (MeshRenderer), not uGUI/Canvas. Moving to uGUI would be a full UI rewrite: an after-submission question.
- Rule (designer, Nov 18): copy the human organization before AI: roles, reviews and handoffs work the way a real studio does them.
- Rule (designer, Dec 3): never tie a capability to a specific agent. The runner gives what the task or its review asks for (pictures, files, reads), whoever the agent is; a new agent with a similar job must just work. Same for tools: a tool knows how to do its job, not what the game has (the builder names no view).
- Rule (designer, Dec 5): agents choose the component or API Unity currently recommends; new work never adds legacy (technical design section 9: TextMesh -> TextMeshPro, OnGUI/IMGUI for game UI -> uGUI, old Input Manager -> Input System). Design notes name the Unity components they add; any review rejects new legacy use.
- Rule (designer, Dec 5): misleading information is a problem whoever wrote it, the designer and the card included; agents name it and propose the fix (in agents.py since Dec 5; it caught real problems in #246 at once).
- Rule (designer, Dec 5-6): a part is one object (Part prefab) that slots hold and hand over; it looks the same everywhere and is what you drag. A ship slot's fixed name sits under the part and shows when the slot is empty. The hint's marker belongs to the part. The part's name may later become an image (PartLabelView is the one place).
- Rule (designer, Dec 6): grouping repeated things is the right way (ship slot parts under one Slot object, like the inventory); use prefabs for repeated things.
- Agent system: runner `python agents/crew.py` (setup | check | run | --watch | --mock | todo N.. | done N.. | triage N..). Plan: `docs/agent-board-plan.md`. Board: https://github.com/users/duke-nickam/projects/1.
- Done and merged (latest): #246-#249 (epic #245, PR #250); #253-#255 (epic #252, PR #256). Earlier: see the board. Closed as not planned: #187-#189; #239-#242 (replaced by #244).
- Web build: `python agents/checks/build_webgl.py .` (Unity closed, UNITY_PATH set), zip `Build/WebGL`, upload to https://dukenickam.itch.io/good-enough-repairs (restricted, secret link in the README).
- Open requests: none since #263 (closed Dec 6); standing goal #54 is next when the runner runs.
- Prefabs: `Prefabs/UX/` built from `.spec.json`; `Prefabs/World/Station.prefab` is the designer's (Bay1-3 anchors). Layout tool: Tools > Good Enough Repairs > Save layout to specs / Build prefabs from specs. Save layout writes positions, scales and TextMesh sizes only (not TextMeshPro sizes); with several instances (ships) it reads the prefab asset. Spec links can point at a prefab file (targetPrefab); the builder cannot put a prefab inside a prefab.

## Runner (all on main)
- Goals with code status (Lead Programmer, read-only, once per main commit); the code decides, each gap quotes evidence. Triage can add files to write. Closed epics report once. Sounds: two high beeps = waits for you, rising = PR open, low = stopped.
- Tasks in Needs designer: `crew.py done N` accepts after the designer checked the result (used for #247).
- Screenshots: the builder skips unchanged specs whose shot in temp `ger_shots` is current (build_unity.py prints "SKIPPED: <spec>"); the card's Screenshots line decides what the review sees. Checks declare "Produces screenshots:".
- Runner changes Dec 3-6 on main: usage limit, expired Claude login (SignedOut) and an open Unity Editor (Temp/UnityLockfile held; checked at each pass start and before each Unity check) all stop the runner without counting attempts; GitHub connect errors are retried, and GitHub server errors (502-504, "Something went wrong") only on calls safe to repeat; misleading-information rule in notes and reviews; triage that gives up posts the reason; the Director asks the designer only after 3 epics in a row the crew did alone; check_builder_generic.py takes the builder and the UX script folder (`Assets/Scripts/UX`, not the prefab folder) and always allows the building blocks.
- Two open tasks may not write one file: requests that touch the same file go one after the other.
- Budget warnings after each pass are warnings only (all far over the GDD budgets by Dec 6).

## Crew (GDD v1.6)
- Director (Sonnet): plans, triage; no code. Programmer. Lead Programmer (Opus): reviews code, code status. Technical Artist: specs only. QA Automation Engineer: checks. Economy Balancer. UX Designer.

## How to work (practical)
- Time estimates: Claude's own work takes minutes; estimate it in minutes. Small spec or number changes: Claude (or the designer) does them by hand; a crew epic costs about 1-3M tokens even when small.
- Logs: the designer pastes the runner log only when it ends with "Stopped:" and an error; otherwise "check" is enough (Claude reads the board).
- Deliver files to the PC: fresh outputs folder, `device_commit_files` with the staged mtime, stage back and `cmp`. Never while the runner runs (Claude may prepare changes meanwhile). No C# compiler in the sandbox. Check which branch the PC is on (stage `.git/HEAD`) and that the staged file equals origin before writing. Test runner changes with `python agents/crew.py --mock`, and test against the real output format of a check.
- Before approving planned tasks, Claude checks the cards against the code (files that must change, the one piece that owns a job, tools and check arguments, the tech the game really uses, what lives in code vs specs such as screenshot samples) and proposes edits. Explain proposals in game terms first; check how the existing code really does a thing before proposing to copy it; double-check check arguments (a wrong folder cost #246 three attempts).
- Runner or tool fixes go on main, then the epic branch gets Branch > Update from main.
- Unity closed whenever `crew.py` or `build_webgl.py` runs. Checks by hand need `set "UNITY_PATH=C:/Program Files/Unity/Hub/Editor/6000.4.0f1/Editor/Unity.exe"` in the same window.
- After an epic: commit any untracked .meta files on the epic branch before merging (PartSpawner.cs.meta was missing, Dec 6).
- GitHub: no GitHub API in these sessions (gh is 403). Claude reads issues, posts comments, opens requests and edits cards itself in the built-in browser (signed in as duke-nickam), after the designer approves the exact text. Card edits: the "..." next to the "Owner" badge on the body (about x 502, y 225 in an 800-wide frame) > Edit, change the textarea with the native value setter plus an input event, Save, verify. New issue: set title and body with the native value setter, click the button whose text starts with "Create", verify. Close as completed: "Close issue" button. Close as not planned: type the comment, open the menu button next to "Close with comment" (aria-haspopup), pick "Not planned", click "Close as not planned with comment". A designer comment on a request wakes the Director after it gave up.
- Anything the designer copies: one item per code block, one click each. Commands: one command per block. Commits: Summary in one block, Description in a separate block; unrelated changes in separate commits.
- Text for Google Docs: plain lines, not code blocks, paste with Ctrl+Shift+V.

## Aide plan (Dec 7-11)
- The system is called Aide, command `aide` (designer Dec 10). Today's runner keeps `python agents/crew.py` until it is extracted.
- Rule (designer, Dec 10): nothing in a project names the tool, except its hidden `.aide/` folder (settings, project-only role notes and checks); project docs are plain (`docs/technical-design.md`).
- Plan to split today's repo into a reusable runner (core + modules such as Unity, chosen per project in `.aide/settings.json`), general roles, and per-project files; one runner repo, all projects on its live code. Described in the Aide manual: https://claude.ai/artifact/Kt92pNyrcsuVtkHztd2vCp (marks what exists today vs planned; saved as files in Claude imports). The manual moves into the runner repo when it is created.
- Step 1, the inventory: done Dec 11, the manual's Inventory tab (every runner file, setting, role, check and editor tool marked core, Unity module, role or project).
- Next, step 2, fix the leaks inside the game repo: move the Unity parts of the runner core behind a module (the Director's planning prompt on specs, builder, EditMode and MADE:/SCREENSHOT: lines; `.meta` and Unity lock file handling in runner.py and workspace.py), and make the prefab builder game-neutral (it loads balance.json and the content files, knows the bays and GameRules.DockingBays, makes a game Run for samples; ISampleView takes Run and BalanceData). Step 3 (extract) waits for a second project.

## Open items (one line each)
- After the last grades: rewrite the Project description and handoff for an independent project; the course becomes a short history note (designer Dec 8).
- Runner: record the Claude account at the start of a run and stop if it changes mid-run (switching `claude auth login` while the runner works would silently continue on the other account) (designer Dec 8).
- Runner start: reset files Unity checks left behind (MADE lines) and commit new .meta files with the task; only the designer's own changes stop the run (Dec 6).
- UX review: problems outside the task's files are notes, not rejections, as in the code review (#261 was rejected for the designer's inventory layout).
- Save layout to specs should also save sortingOrder and hidden; a spec "values" feature to set script fields (flight times).
- check_bay_anchors.py fails since the bays are Bay prefab instances (names stored as overrides); removed from #266, fix the script.
- Ships fly in high, then land (designer Dec 6). Day summary opening while the last ship flies out is liked.
- InventoryView holds all drag code (ship to ship too): misleading name, move later. #265 bay-lock test passes for the wrong reason.
- WebGL fullscreen keeps 1280x720 with black borders: try Unity's fullscreen icon, WebGL template Default, itch viewport 1280x720 with fullscreen button.
- Inventory panel covers bay 3's pad (designer layout).
- Improve planning and code status costs (designer Dec 6): the Director's plan reads the whole GDD, crew docs and code report (about 0.7M tokens for a small request); code status re-reads the code after every main commit (about 0.6M). Ideas: send only the GDD sections and files the request touches, cache code status per file hash, skip code status for spec-only or runner-only commits.
- Runner: when the Director's answer changes a card's check line, the runner applies it (or asks the designer); today the Director said "the card's check is now X" and nothing changed (#246, Dec 5).
- Runner: commit the .meta of every file a task wrote on its branch, not only in the last attempt (#203, #245).
- Slot prefab for repeated slots, and ship slot parts grouped under one Slot object (designer Dec 6); needs the builder to place a prefab inside a prefab.
- GDD UI table: inventory panel shows "Stored parts with type and condition".
- Screenshot reviews get a player check: for each Player action done on that screen, can the player see everything needed to decide it? Tied to the screenshot, not to an agent. Also: the reviewer must know what a sample shows on purpose (the hint marker on slot 1 was judged a bug in #247).
- Migrate all text from TextMesh to TextMeshPro (TextKeyView, builder, SpecLayoutSaver, tests, every prefab, the ship slots' fixed names) right after submitting.
- day_briefs.json still says busy (days 2, 4, 6, 7) while balance.json is all quiet; replacement lines drafted Dec 4.
- Graphics pass: the day start backdrop should dim the whole station; a proper marker look (the Part's marker is a small yellow strip); hint banner color; the Part's name above a thin bar (Technical Artist's choice, designer may change it in part_view.spec.json).
- Builder: an instance placed at a bay anchor should become the anchor's child (designer: later).
- Technical design asmdef table misses Unity.TextMeshPro.
- Audit recommendations: prompt cache reuse (stable prefix), triage can add Reads, token cap per task, split `PrefabSpecBuilder.cs`, Play mode UI tests, butler push to itch.io.
- Review notes: PointerInputTests (global log ignore, reflection calls, magic drop point); #195, #203, #199, #210, #228, #237 notes as before; #253 (MarkOnAPartThatIsBinnedIsDropped does not assert the bin succeeded); #246 tests compare against the literal "Engine".
- `todo N` on a task already in Todo resets its attempts. Director plan can fail on a title over 80 characters.
- `unity_common.py` should fall back to settings.json's unity_path. GameDataAsset.Current is a temporary global.
- Code status findings: junkyard (#58), run clock and ship travel (#61), C# bots, plan says economy.json.
- Private repo: add Joshua Burdick and Avery Shelley as collaborators before switching.
