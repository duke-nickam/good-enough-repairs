# Good Enough Repairs - AI Pipeline Audit and Cost Analysis

Nov 29, 2026 · @Nikola Bulog

## Summary

The crew of nine Claude agents built the playable MVP core of Good Enough Repairs in three weeks for about 22.9 million tokens, roughly 87 USD at today's API prices. One designer approved every plan, answered 27 escalations and left 54 comments; the crew wrote the game code, apart from three small hand fixes.

What the pipeline produced (Nov 8-29, 2026):

- 14 requests, 32 epics, 86 tasks and 23 merged pull requests on a GitHub board.
- A 7-day run in Unity: three docking bays, swapping parts, buy, bin and release, credits, upkeep, a day summary and bankruptcy, with 139+ EditMode tests.
- A one-command WebGL build that plays on itch.io, and a builder that turns JSON specs into prefabs.

Main findings:

1. **75% of finished tasks passed on the first attempt** with no rejection (53 of 71). The failures cluster in two places: screenshot reviews and problems that sit outside a task's files.
2. **The Technical Artist is the most expensive role per task:** 6.5M tokens over 12 tasks, 14 rejections. Most of it went to loops the agent could not fix from its own files.
3. **Two epics took 40% of all task tokens:** text in prefabs (#107) and the day cycle (#59).
4. **83% of tokens are prompt-cache writes and about 2% cache reads.** Every agent call starts a fresh session, so the cache is paid for and almost never reused. This is the largest saving available.
5. **Since Nov 27 gaps are found in the code, not on the board:** the Lead Programmer reports what the code really has, and the Director plans from it.

Top recommendations: reuse a stable prompt prefix across calls, let a reviewer force a fresh screenshot, and let triage add files to read as well as to write. Together they would cut roughly half of the spend (section 13).

## The pipeline at a glance

The pipeline copies a small game studio: a designer asks, a director plans, specialists build, a second specialist reviews, and the designer accepts. One Python runner (`agents/crew.py`) moves the work; a GitHub Projects board is the only source of truth.

How a request becomes a merged feature:

1. **Request.** The designer opens a GitHub issue from the "Request to the Director" template: a goal and a "done when" list.
2. **Code status.** The Lead Programmer reads the code (read only) and reports each production-plan feature as done, partial or missing, with file evidence.
3. **Plan.** The Director turns the gaps between the goal and the code into ranked epics, and the top epic into tasks. Each task names one agent, one reviewer, the files it may write, the files it reads and the checks it must pass.
4. **Approval.** Tasks wait in Backlog until the designer moves them to Todo (`crew.py todo <epic>`).
5. **Work.** The runner calls the agent through `claude -p` with the designer's Claude subscription. The agent writes only its card's files, may first post a design note for the Director, then runs its checks (Unity in batch mode) and gets up to three self-check tries.
6. **Review.** The reviewer gets the diff, the check output and screenshots. Approve moves the task to Done; reject sends it back to Todo, at most three attempts.
7. **Triage.** A question, or a problem outside the task's files, goes to the Director: it answers, adds a file to the card, plans one missing task, or asks the designer.
8. **Merge.** When every task of an epic is Done, the runner opens a pull request. The designer merges it, and the next run checks the goal again.

| Role | Model | Writes | Reviewed by |
| --- | --- | --- | --- |
| Director | Sonnet | Goals, epics, tasks, triage answers | Designer |
| Programmer | Sonnet | C# logic, view scripts, editor tools, EditMode tests | Lead Programmer (early tasks: QA Playtester) |
| Lead Programmer | Opus | Code reviews, code status report, technical design | Director (design doc), designer |
| Technical Artist | Sonnet | Prefab specs (JSON) | UX Designer, from screenshots |
| UX Designer | Haiku | Player text, layouts, screenshot reviews | Director |
| QA Automation Engineer | Sonnet | Check scripts (Python, Unity batch) | Lead Programmer |
| Economy Balancer | Haiku | `balance.json`, run through `simulate.py` | Director or QA Playtester |
| QA Playtester | Sonnet | Simulation and balance reports | Programmer or Economy Balancer |

The Artist and Sound Designer roles exist in the GDD but had no work in this period. Hard rules keep roles apart: only the Programmer and the QA Automation Engineer write code, the Director never reads code, and no task may write a file that another open task writes.

## Unity integration

Every agent output is a file Unity reads as it is: C# it compiles, JSON it imports, and specs an editor tool turns into prefabs. Nobody reformats anything by hand; the designer only approves, merges and uploads the web build.

Target: Unity 6 (6000.4), URP 2D, played as a WebGL build on itch.io at 1280x720.

| Output | Written by | Lands in Unity as | Proven by |
| --- | --- | --- | --- |
| Game rules (C#, `Assets/Scripts/Logic`, no engine references) | Programmer | Compiled assembly, called by the views | EditMode tests (`editmode.py`) |
| Views and editor tools (C#) | Programmer | Scripts on the station objects; menu and batch tools | Lead Programmer review, tests |
| Balance and content (JSON in `Assets/GameData`) | Economy Balancer, UX Designer | TextAssets held by `GameDataAsset`, set on `StationView`, loaded the same way on every platform | `simulate.py`, style and content checks |
| Prefab specs (`*.spec.json`) | Technical Artist | Prefabs built or patched in place by `PrefabSpecBuilder`, placed in `Main.unity` and wired to `StationView` | Builder run, screenshots, measurement and no-diff checks |
| Bay positions | Designer (`Prefabs/World/Station.prefab`) | Anchors `Bay1`-`Bay3` that the builder centers each ship on | `check_bay_anchors.py` |
| Web build | QA Automation Engineer (`build_webgl.py`) | `Build/WebGL`, made with the designer's Web build profile | File and log checks; the designer plays it |

The builder is the bridge for anything visual. The Technical Artist cannot open Unity, so it writes a spec; the builder makes the prefab match the spec, keeps object GUIDs, and leaves a byte-identical file when nothing changed. Prefabs in `Prefabs/UX/` belong to the builder; prefabs in `Prefabs/World/` belong to the designer and have no spec.

The only manual steps are the designer's: moving tasks to Todo, merging the pull request, zipping `Build/WebGL` and uploading it.

## Method and data

All numbers come from the project's own GitHub record, read through the API on Nov 29, 2026: 14 requests, 32 epics, 86 tasks, 23 pull requests and 634 comments, of which 580 carry the runner's machine-readable marker.

What is counted:

- **Task tokens:** the runner's "Task total" on each task card. It sums every attempt, self-check try, design note, review and triage round charged to that task.
- **Director tokens:** the token figures in the Director's planning, gap and goal comments.
- **Code status tokens:** the Lead Programmer's code status reports (three so far).
- **Token types:** split from the runner's per-call lines (input, cache write, cache read, output). The split covers 78% of task tokens; older comments only give one "cached" figure.
- **Quality:** attempts, rejections, escalations ("Needs designer") and triage events, counted from the markers.

Limits:

- Hours an epic stayed open include nights and waiting for the designer, so they say nothing about agent speed.
- Cost in USD is an API-equivalent estimate. The crew actually ran on the designer's Claude subscription, where the limit is usage, not money.
- Assignments 3 and 4 (economy and content, Nov 8) used an earlier runner whose comments are less detailed; they are included in the totals.

## Totals and cost

The pipeline used 22.9 million tokens from Nov 8 to Nov 29, 2026, worth about 87 USD at today's API prices. Building things (tasks) took 82% of it; planning and the code status reports took the rest.

| Part | Tokens | Share | API-equivalent cost |
| --- | --- | --- | --- |
| Tasks: work, self-checks, design notes, reviews, triage | 18.70M | 82% | about 65 USD |
| Director: goals, gaps, plans | 3.06M | 13% | about 12 USD |
| Lead Programmer: code status reports (3) | 1.16M | 5% | about 9 USD |
| **Total** | **22.92M** | **100%** | **about 87 USD** |

What kind of tokens they are (the 14.5M task tokens with a split):

- **Cache writes: 83%.** Each `claude -p` call starts a new session and stores its whole prompt in the prompt cache.
- **Output: 15%.** The code, specs, texts and reviews the agents actually write.
- **Cache reads: 1.7%.** The stored prompts are almost never read again, so the extra cost of writing them buys nothing.
- **Plain input: under 0.1%.**

How the estimate is made: each call's token types are priced at the list price of the model its agent runs on, Opus 5.5, Sonnet 5.5 or Haiku 5.5 ([source](https://platform.claude.com/docs/en/about-claude/pricing)). For example, Sonnet 5.5 costs 2 USD per million input tokens, 2.50 for 5-minute cache writes, 0.10 for cache reads and 10 for output. Haiku is priced at its higher rate for prompts over 100,000 tokens, to stay on the safe side. Calls without a split, the Director and the code status reports are priced with the Programmer's mix of token types.

The real cost was a Claude subscription, not a bill. What the spend cost in practice was time: on Nov 20 the Director hit the subscription's usage limit and the board stood still until the next day.

## Cost by agent

A Technical Artist task cost 540k tokens on average, 2.6 times a Programmer task. Only the Economy Balancer's two early tasks were more expensive, and both of those were tuning loops.

&#91;embedded content: GitHub task cards, "Task total" per task, Nov 8-29, 2026 · Lead Programmer left out (1 task; its reviews are charged to the tasks it reviewed)\]

The chart counts what each task cost, so a review is charged to the task it reviewed. That is why the UX Designer's own tasks look cheap: most of its tokens are spent reviewing the Technical Artist's screenshots.

| Agent | Model | Rejections | Needs designer | Budget (GDD) | Spent of budget |
| --- | --- | --- | --- | --- | --- |
| Programmer | Sonnet | 3 | 11 | 12.0M | 76% |
| Technical Artist | Sonnet | 14 | 9 | 1.6M | 405% |
| Economy Balancer | Haiku | 5 | 5 | 1.6M | 71% |
| QA Automation Engineer | Sonnet | 0 | 0 | 2.0M | 42% |
| QA Playtester | Sonnet | 2 | 1 | 2.0M | 25% |
| UX Designer | Haiku | 0 | 0 | 2.4M | 17% |
| Director | Sonnet | - | - | 1.2M | 255% |

Two roles broke their GDD budget. The Technical Artist spent four times its share, and the Director two and a half times (3.06M against 1.2M). The runner warns about both on every run, but a warning does not stop work: the budget is information for the designer, not a limit.

## Cost by epic and feature

More than half of all epic spend (11.4M of 20.8M tokens) went into the prefab pipeline: the builder, the specs, the screenshots and the anchors. The game features themselves took 5.8M.

&#91;embedded content: GitHub epics and their tasks, Nov 8-29, 2026 · grouping by theme is the author's · epic #109 (planned, 0.08M) left out\]

That ratio is the price of the project's main rule: the crew never touches the Unity editor, so every visual change goes through a spec, a builder run and a screenshot review. Each new kind of prefab first needed builder support. Once that support existed, later spec changes were cheap.

The ten most expensive tasks:

| Task | Agent | Tokens | Attempts | Rejected | Needs designer |
| --- | --- | --- | --- | --- | --- |
| #115 Add text elements with text keys to the three specs | Technical Artist | 2.05M | 10 | 5 | 4 |
| #168 Credits and day summary specs, prove the WebGL build | Technical Artist | 1.78M | 7 | 1 | 1 |
| #13 Write and tune the balance file | Economy Balancer | 1.02M | 6 | 5 | 5 |
| #178 Place the ship views at the anchors in the spec | Technical Artist | 0.80M | 2 | 0 | 1 |
| #121 Hidden objects in the builder, one release path | Programmer | 0.65M | 1 | 1 | 1 |
| #117 Builder: sample ship on every bay | Programmer | 0.62M | 2 | 1 | 1 |
| #149 TextAsset data asset, StationView field, loaders | Programmer | 0.53M | 2 | 0 | 0 |
| #116 Warning message as text elements | Programmer | 0.52M | 1 | 0 | 1 |
| #138 Screenshots only for changed specs | Programmer | 0.51M | 1 | 1 | 0 |
| #179 Builder finds or adds the Station instance | Programmer | 0.47M | 1 | 0 | 0 |

Three of the top four are spec or balance tasks that looped. #178 is the clearest case: its six-line change was right on the first attempt, and the remaining 0.8M went to checks and a screenshot outside its control (section 10).

## Quality

Three of four tasks pass on the first try, and the quarter that does not costs as much as all the others together. The 18 finished tasks that reached "Needs designer" averaged 553k tokens, against 165k for the rest, and took 53% of all finished-task tokens.

| Measure | Count | Note |
| --- | --- | --- |
| Finished tasks | 71 | 13 more closed as not planned, 2 open |
| Passed on the first attempt, no rejection | 53 | 75% |
| Finished after at least one rejection | 12 | 46% of finished-task tokens |
| Reached "Needs designer" at least once | 18 | 27 escalations in all |
| Reviews: approved / rejected | 66 / 24 |  |
| Design notes posted / approved / sent back | 35 / 26 / 2 | before any code is written |
| Triage: answered / new task planned | 11 / 22 | a question or a problem outside the task's files |
| Agent questions to the Director | 22 |  |

What keeps quality up:

- **Checks before review.** Every card lists its checks; the agent gets three self-check tries, and the reviewer sees the check output. No task reached a reviewer with a failing build unless the failure sat outside its files.
- **Design notes.** For larger tasks the agent first states its approach, and the Director approves it or sends it back. Two of 35 notes were sent back, and 29 of the 32 finished tasks with a note were never rejected.
- **A second agent reviews.** Code goes to the Lead Programmer (Opus), visuals to the UX Designer, who judges from screenshots. The Lead Programmer's notes on approved work feed later tasks.

What lets problems through:

- **Tests that call code instead of clicking.** The warning dialog's Buy and Cancel passed review in #108 because its tests called the confirm method directly. In the game the buttons never received a click, and nobody noticed until the designer played the web build on Nov 27 (section 10).
- **Reviews of pictures.** A screenshot shows the look, not whether the parts are wired. The dialog looked right in every shot.

## Where tokens are wasted

Five patterns account for most of the waste. The first is a matter of how calls are made; the other four are loops the agents could not leave on their own.

| Pattern | Size | Example |
| --- | --- | --- |
| Prompt cache written, never read | 83% of split task tokens are cache writes, 1.7% reads; perfect reuse would cut the cost of those calls by up to 59% (50 to 21 USD) | every call |
| Problem outside the task's files | 18 escalated tasks took 53% of finished-task tokens | #168: 1.78M, the builder could not fill texts in its screenshots |
| Screenshot rule against review rule | 2 rejections each on #168 and #178 | #178: 0.8M for a six-line change that was right on the first try |
| Large files sent in full | `PrefabSpecBuilder.cs` is over 100,000 characters and goes into every builder task, retry and review | #138, #170, #176, #179 |
| Plans made more than once | #140 was planned three times: 284k planning tokens for 726k of task work | Resources folder, then an editor tool, then TextAssets |

**Cache.** The runner starts each agent call as a fresh `claude -p` session. The prompt (role, rules, card, files) is written to the cache and then thrown away, because the next call starts a new session with a slightly different prompt. Cache writes cost 1.25 times plain input, so the cache makes each call more expensive, not cheaper.

**Outside the task's files.** A Technical Artist may only write its spec. When the real fault was in the builder, it could only retry, and the reviewer could only reject again. Since Nov 25 the Director can add a missing file to a task or plan a fix task, which shortened these loops (#169, #170, #179-#181 were planned that way) but did not remove them.

**Screenshots.** Since #125 the builder photographs only specs that changed, to save review tokens. A reviewer who wants a picture of an unchanged spec gets none, and the agent cannot force one. Both #168 and #178 were stuck on that conflict until the designer stepped in.

**Large files.** Agents receive their own files in full so they can edit them safely. The builder has grown into one file of 100k+ characters, so every task near it starts with a large prompt.

**Replanning.** When the designer rejected a plan (#140: a Resources folder, then a one-off editor tool), the Director planned the epic again from scratch. Each replan cost 60k-100k tokens.

## Failure case studies

Most failures had one root: an agent saw only its own files, while the cause sat in a tool, a setting or the runner. The designer or the Director had to find that cause; the agent could not.

| Date | What failed | Cause | Cost | Fix |
| --- | --- | --- | --- | --- |
| Nov 28 | #178 stuck after a correct spec change | Builder skips screenshots of unchanged specs; the reviewer insisted on one | 0.80M | Designer accepted the task |
| Nov 27 | Warning dialog Buy and Cancel never worked in the game | Spec had no UI buttons since #108 (Nov 20); tests called the methods directly | found only by playing | Designer fix in the spec, ten lines |
| Nov 27 | #168 screenshots showed raw text keys | Texts get their content only in play mode; the builder works in edit mode | 1.78M plus #169-#171 | Director planned three builder tasks |
| Nov 26 | Requests #119 and #137 waited for days | The board's automation set closed epics to Done, so the runner never told the request | 2 stalled goals | Runner reports each closed epic once |
| Nov 25 | #138 rejected for following the Director's answer | Triage could grant a file, but the runner refused writes outside the card | one wasted attempt and an extra task | Triage answers can add files to the card |
| Nov 25 | #140 planned three times | Plans used a Resources folder, then a one-off editor tool with tasks in the wrong order | 284k planning tokens | Designer moved the files and gave the approach |
| Nov 24 | First web build loaded no data | Loaders read StreamingAssets with File.ReadAllText, which fails in a browser | found by a manual build | Epic #140: TextAsset references |
| Nov 20 | Board stood still | Director calls hit the subscription's usage limit | about 4 days for #125 | Replanned after the limit reset |

Three lessons:

1. **Play the build early.** Two of the worst failures (data not loading, dialog buttons dead) passed every check and were found within minutes of playing the web build.
2. **Give the reviewer what it asks for, or change the rule.** A reviewer that may demand a screenshot the agent cannot produce creates a dead end by design.
3. **Watch the runner, not only the agents.** Two stalls (the board automation, the usage limit) had nothing to do with any agent's work.

## Human in the loop

The designer made every decision that could not be undone cheaply: what to build, which plan to start, what to merge. Most interventions were short; the expensive ones were the times a plan or a review was heading the wrong way.

| Kind of intervention | Count (Nov 8-29) | Examples |
| --- | --- | --- |
| Start a plan (Backlog to Todo) | every epic | `crew.py todo 59` |
| Merge a pull request | 23 | PR #172 day cycle, PR #182 bay anchors |
| Answer an escalation ("Needs designer") | 27 | #169 missing files to read, #168 raw keys in screenshots |
| Accept a task over the reviewer | 6 | #178, all checks green, screenshot impossible |
| Correct a plan before it ran | 3 epics | #140 no Resources folder; #59 busy days still in `balance.json`; #141 solved by two settings |
| Edit a task card | 5 | #156 build with the Web profile; #157 no browser check; #176 "the anchor marks the center" |
| Fix by hand | 3 | dialog buttons spec; builder text fill (`0eeef69`); old path comments |
| Settings only a human can set | 3 | Web build profile, 1280x720 frame, itch.io page |

Three things only the designer did, and should keep doing:

1. **Playing the game.** No check caught the dead dialog buttons or the missing data in the browser.
2. **Judging the approach.** The Director twice proposed a working but wrong approach (a Resources folder, a one-off editor tool); the designer's studio experience caught both.
3. **Breaking dead ends.** When rules conflicted (screenshot skip against screenshot review), only the designer could accept the work.

The cost of the human loop is waiting time. A task in "Needs designer" waits until the designer reads the thread; several times that meant overnight. Shorter loops for the common cases (section 13) would also shorten those waits.

## Gap detection from the code

Since Nov 27 the Director finds gaps from what the code really has, not from what the board says. This answers the Assignment 5 feedback that missing features were tracked on the board rather than detected in the code.

How it works, as in a studio where the director asks the lead programmer what is in the build:

1. Before the Director ranks gaps, the runner asks the Lead Programmer (Opus) for a code status report on the current commit of main.
2. The Lead Programmer gets the GDD sections, the production plan, the technical design and an index of every code and data file with its classes and methods. It opens files itself with Read, Grep and Glob, read only.
3. For each production-plan feature it reports done, partial or missing, with evidence: the files, classes and tests that prove it, or what it searched for and did not find. It also lists code that no feature covers.
4. The report is posted once on the goal and cached by commit, so it is only made again when main changes.
5. The Director's rule is "the code decides": a Done epic whose feature the report finds missing is a gap again, a feature the report finds done is not a gap, and every gap must quote its evidence. The runner rejects a gap without evidence.

| Report | Commit | Tokens | What it led to |
| --- | --- | --- | --- |
| Nov 27, request #159 | `6aae990` | 406k | Goal met, closed, citing the report: credits, upkeep, bankruptcy and the summary were found in Logic with tests |
| Nov 28, request #173 | `b8e561e` | 361k | Two gaps with evidence: ships placed by pixel rectangles in `StationView` and the ship spec, nothing reads anchors |
| Nov 29, request #173 | `e81ed48` | 393k | One gap left, the game side (#175), after the builder side merged |

The reports also found what the board had lost track of: the junkyard, the run clock with ships travelling in and out, the day start screen and C# bots for the simulation are missing, and the production plan still names `economy.json` while the code uses `balance.json`.

Cost: about 390k tokens a report, the price of one large review. Made once per commit, it adds about 5% to the total spend.

## Recommendations and next steps

Reusing the prompt cache is the single largest saving; the next three stop the loops behind the most expensive tasks. Each is a change to the runner or the tools, not to the agents.

| # | Change | Saving | Effort | Owner |
| --- | --- | --- | --- | --- |
| 1 | Keep a stable prompt prefix (role, rules, GDD sections) first in every call and reuse it within the cache's lifetime | up to 59% of the cost of split calls, about 30 of 50 USD | M | Runner |
| 2 | Let a reviewer force a fresh screenshot: the runner clears the spec's saved shot before the review checks | the screenshot dead ends, 0.8M on #178 alone | S | Runner |
| 3 | Let triage add files to read, not only files to write | one escalation each time, as on #169 | S | Runner |
| 4 | Stop a task at a token cap (for example 600k) and ask the designer, instead of only warning | caps loops like #115 (2.05M) and #168 (1.78M) | S | Runner |
| 5 | Split `PrefabSpecBuilder.cs` (100k+ characters) into smaller files | smaller prompts on every builder task and review | M | Lead Programmer |
| 6 | Add Play mode tests that click the UI | catches dead buttons like the dialog's before review | M | QA Automation Engineer |
| 7 | Make "play the web build" a step after each merged epic | found the two worst failures in minutes | S | Designer |
| 8 | Drive an open editor with the Unity CLI and pipeline package | faster checks; Unity need not stay closed during runs | L | Runner, Technical Artist |

Next game work, from the latest code status report: the junkyard (#58), ships travelling to and from the bay anchors, the day start screen (#60) and the fallback hint (#64). The OnGUI input in the views should move to the Input System before #109 removes OnGUI.

## Appendix

All figures come from the board's issues and the runner's comments, collected on Nov 29, 2026 (CET). Tokens are per task, summed over all attempts.

### Epics

| Epic | State | Tasks | Task tokens | Planning tokens | Rejected | Needs designer |
| --- | --- | --- | --- | --- | --- | --- |
| #175 Ships dock at the bay anchors in the game | open | 0 | - | - | 0 | 0 |
| #174 Builder puts ship views at the bay anchors | done | 6 | 1.92M | 414k | 0 | 1 |
| #142 One-command WebGL build ready for itch.io | done | 2 | 393k | 53k | 0 | 0 |
| #141 Station screen fits the itch.io frame | done | 3 | - | 83k | 0 | 0 |
| #140 JSON loading that works on every platform | done | 7 | 726k | 284k | 0 | 1 |
| #125 Screenshots only for changed specs | done | 3 | 689k | 67k | 1 | 2 |
| #124 No-change build leaves no Git diff | done | 2 | 340k | 46k | 0 | 0 |
| #123 Builder updates existing prefabs and scenes in place | done | 2 | 489k | 44k | 0 | 0 |
| #109 Remove OnGUI and add a check against it | open | 2 | - | 79k | 0 | 0 |
| #108 Hidden warning dialogs: release and buy | done | 5 | 1.18M | 49k | 2 | 1 |
| #107 Player text from ui\_text.json in prefab text elements | done | 5 | 3.55M | 119k | 6 | 6 |
| #106 Ship prefab view in all three bays | done | 2 | 386k | 68k | 0 | 0 |
| #92 Shared Unity check helpers | done | 1 | 82k | 40k | 0 | 0 |
| #86 Unity measurement check for the ship-in-bay spec | done | 2 | 269k | 40k | 0 | 1 |
| #82 Pilot polish round 2: builder fixes and screen-position placement | done | 2 | 455k | 84k | 2 | 1 |
| #77 Pilot polish: generic builder tool and ship-in-bay spec | done | 3 | 709k | 42k | 2 | 1 |
| #71 Ship-in-bay prefab (pilot) | done | 3 | 256k | 67k | 0 | 1 |
| #64 Fallback swapping hint | open | 0 | - | - | 0 | 0 |
| #63 Guided tutorial (day 0) | open | 0 | - | - | 0 | 0 |
| #62 Run end screen | open | 0 | - | - | 0 | 0 |
| #61 Busy days with countdown | open | 0 | - | - | 0 | 0 |
| #60 Day start screen | open | 0 | - | - | 0 | 0 |
| #59 Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary | done | 12 | 3.86M | 98k | 1 | 2 |
| #58 Junkyard | open | 0 | - | - | 0 | 0 |
| #57 Buy and release with penalty fill | done | 3 | 595k | 85k | 1 | 1 |
| #56 Inventory, move and bin | done | 5 | 646k | 151k | 2 | 0 |
| #55 Docking bays, ships and parts | done | 4 | 316k | 95k | 0 | 1 |
| #48 EditMode test check | done | 2 | 79k | 31k | 0 | 0 |
| #47 Technical design for a code-only game | done | 1 | 116k | 30k | 0 | 2 |
| #43 Content polish after epic #35 | done | 1 | 38k | 14k | 0 | 0 |
| #35 Game content from the GDD | done | 5 | 118k | 17k | 0 | 0 |
| #11 Economy for the 7-day run | done | 3 | 1.49M | 30k | 7 | 6 |

### Tasks

| Task | Agent | Epic | State | Tokens | Attempts | Rejected | Needs designer |
| --- | --- | --- | --- | --- | --- | --- | --- |
| #181 Fix the shadergraph GUID compile error in check\_bay\_anchors.py's pr... | QA Automation Engineer | #174 | done | 93k | 1 | 0 | 0 |
| #180 Measure tool finds the Station instance like the builder does | Programmer | #174 | done | 142k | 1 | 0 | 0 |
| #179 Builder finds or adds the Station instance so the bay anchors can b... | Programmer | #174 | done | 466k | 1 | 0 | 0 |
| #178 Place the ship views at the anchors in the spec | Technical Artist | #174 | done | 801k | 2 | 0 | 1 |
| #177 Write the bay anchor check and update the centering check | QA Automation Engineer | #174 | done | 118k | 1 | 0 | 0 |
| #176 Builder places instances at named anchors and leaves Station alone | Programmer | #174 | done | 296k | 1 | 0 | 0 |
| #171 Fill the credits counter in the builder's summary sample screenshot | Programmer | #59 | done | 215k | 1 | 0 | 0 |
| #170 Make the builder resolve text keys in the credits and summary scree... | Programmer | #59 | done | 425k | 1 | 0 | 0 |
| #169 Builder samples and screenshots for CreditsView and DaySummaryView | Programmer | #59 | done | 431k | 1 | 0 | 1 |
| #168 Write the credits and day summary specs and prove the WebGL build | Technical Artist | #59 | done | 1.78M | 7 | 1 | 1 |
| #167 Write the credits and day summary views and drive the station with... | Programmer | #59 | done | 444k | 1 | 0 | 0 |
| #166 Write the credits and day summary texts | UX Designer | #59 | done | 62k | 1 | 0 | 0 |
| #165 Write the Run: credits, quiet days, upkeep, day summary, bankruptcy... | Programmer | #59 | done | 396k | 1 | 0 | 0 |
| #164 Retune balance.json: every day is a quiet day | Economy Balancer | #59 | done | 111k | 1 | 0 | 0 |
| #163 Write the credits and day summary specs and prove the WebGL build | Technical Artist | #59 | not planned | - | - | 0 | 0 |
| #162 Write the credits and day summary views and drive the station with... | Programmer | #59 | not planned | - | - | 0 | 0 |
| #161 Add the credits and day summary texts to ui\_text.json | UX Designer | #59 | not planned | - | - | 0 | 0 |
| #160 Write the Run: credits, quiet days, upkeep, day summary, bankruptcy... | Programmer | #59 | not planned | - | - | 0 | 0 |
| #157 Write the one-command WebGL build and play check | QA Automation Engineer | #142 | done | 65k | 1 | 0 | 0 |
| #156 Write the WebGL build editor method | Programmer | #142 | done | 328k | 1 | 0 | 0 |
| #155 Fit the bay and inventory specs into the frame | Technical Artist | #141 | not planned | - | - | 0 | 0 |
| #154 Let the builder scale the station to the frame | Programmer | #141 | not planned | - | - | 0 | 0 |
| #153 Pick the frame size and lay out the station | UX Designer | #141 | not planned | - | - | 0 | 0 |
| #151 Update section 6 of the technical design | Lead Programmer | #140 | done | 133k | 1 | 0 | 1 |
| #150 Update JSON paths in agents/style\_loop.py | QA Automation Engineer | #140 | done | 66k | 1 | 0 | 0 |
| #149 Add TextAsset data asset, StationView field, loaders and tests | Programmer | #140 | done | 527k | 2 | 0 | 0 |
| #148 Loaders read JSON from TextAsset references | Programmer | #140 | not planned | - | - | 0 | 0 |
| #147 Editor tool: move JSON, make the reference asset | Programmer | #140 | not planned | - | - | 0 | 0 |
| #145 Let the EditMode test assembly reference the Editor assembly | Programmer | #125 | done | 66k | 2 | 0 | 2 |
| #144 Load balance and content with Resources.Load on every platform | Programmer | #140 | not planned | - | - | 0 | 0 |
| #143 Write the editor tool that moves the JSON out of StreamingAssets | Programmer | #140 | not planned | - | - | 0 | 0 |
| #139 Write the check that screenshots only changed specs and names the s... | QA Automation Engineer | #125 | done | 108k | 1 | 0 | 0 |
| #138 Make the builder take screenshots only for changed specs | Programmer | #125 | done | 514k | 1 | 1 | 0 |
| #135 Write the no-OnGUI check | QA Automation Engineer | #109 | open | - | - | 0 | 0 |
| #134 Remove all OnGUI drawing from the scripts | Programmer | #109 | open | - | - | 0 | 0 |
| #132 Make ContentData read the buy\_warning mechanic line category | Programmer | #108 | done | 82k | 1 | 0 | 0 |
| #131 Write the no-diff check for repeated builds | QA Automation Engineer | #124 | done | 78k | 1 | 0 | 0 |
| #130 Make the builder write nothing when a spec has no change | Programmer | #124 | done | 262k | 1 | 0 | 0 |
| #128 Allow the buy\_warning moment in the content check | QA Automation Engineer | #108 | done | 36k | 1 | 0 | 0 |
| #127 Write the Unity check that proves in-place updates | QA Automation Engineer | #123 | done | 123k | 1 | 0 | 0 |
| #126 Make the builder apply specs to existing objects in place | Programmer | #123 | done | 366k | 1 | 0 | 0 |
| #122 Make the warning dialog start hidden and add the line element | Technical Artist | #108 | done | 325k | 2 | 1 | 0 |
| #121 Hidden objects in the builder, one release path, buy warning line | Programmer | #108 | done | 650k | 1 | 1 | 1 |
| #120 Write the mechanic's buy warning lines | UX Designer | #108 | done | 83k | 1 | 0 | 0 |
| #117 Builder: sample ship on every bay, dialog hidden in inventory shot | Programmer | #107 | done | 621k | 2 | 1 | 1 |
| #116 Warning message as text elements, sample ships on all bays, clean i... | Programmer | #107 | done | 520k | 1 | 0 | 1 |
| #115 Add text elements with text keys to the three specs | Technical Artist | #107 | done | 2.05M | 10 | 5 | 4 |
| #114 Load ui\_text.json and show text from it in the views and the builder | Programmer | #107 | done | 267k | 1 | 0 | 0 |
| #113 Write ui\_text.json with all player text | UX Designer | #107 | done | 98k | 1 | 0 | 0 |
| #111 Write the ship-in-bay spec for three bays | Technical Artist | #106 | done | 108k | 1 | 0 | 0 |
| #110 Drive three ship prefab views and let the builder place all three bays | Programmer | #106 | done | 278k | 1 | 0 | 0 |
| #103 Write the specs for the buy buttons, release button and warning dialog | Technical Artist | #57 | done | 207k | 2 | 1 | 1 |
| #102 Write the buy and release view scripts and builder support | Programmer | #57 | done | 233k | 1 | 0 | 0 |
| #101 Write buy and release logic with tests | Programmer | #57 | done | 155k | 1 | 0 | 0 |
| #99 Write the specs for the inventory panel and the ship slot drop targets | Technical Artist | #56 | done | 341k | 3 | 2 | 0 |
| #98 Write the inventory view script, drag-and-drop and builder support | Programmer | #56 | done | 207k | 1 | 0 | 0 |
| #97 Write inventory, move and bin logic with tests | Programmer | #56 | done | 99k | 1 | 0 | 0 |
| #96 Build the placeholder inventory and drag-and-drop show layer | UX Designer | #56 | not planned | - | - | 0 | 0 |
| #95 Write inventory, move and bin logic with tests | Programmer | #56 | not planned | - | - | 0 | 0 |
| #93 Move shared Unity helpers into one module | QA Automation Engineer | #92 | done | 82k | 1 | 0 | 0 |
| #88 Write the check script that runs the measurement in Unity | QA Automation Engineer | #86 | done | 48k | 1 | 0 | 0 |
| #87 Write the Unity editor measurement tool for the ship-in-bay spec | Programmer | #86 | done | 221k | 1 | 0 | 1 |
| #84 Update the ship-in-bay spec: sample conditions and screen-position... | Technical Artist | #82 | done | 323k | 4 | 2 | 1 |
| #83 Fix builder: sample conditions, screen-position placement, shared b... | Programmer | #82 | done | 132k | 1 | 0 | 0 |
| #80 Write the ship-in-bay prefab spec with taller bars | Technical Artist | #77 | done | 424k | 2 | 2 | 1 |
| #79 Generic builder tool in an Editor assembly | Programmer | #77 | done | 192k | 1 | 0 | 0 |
| #78 One bar color rule and ship centered in bay 1 | Programmer | #77 | done | 93k | 1 | 0 | 0 |
| #74 Build the ship-in-bay prefab and place it in Main.unity | Technical Artist | #71 | done | 133k | 1 | 0 | 0 |
| #73 Make ShipView a prefab-driven component and stop StationView drawin... | Programmer | #71 | done | 93k | 1 | 0 | 1 |
| #72 Write the builder check script | QA Automation Engineer | #71 | done | 30k | 1 | 0 | 0 |
| #68 Build the placeholder show layer for bays, ships and parts | UX Designer | #55 | done | 61k | 1 | 0 | 0 |
| #67 Write ships and docking bays logic with tests | Programmer | #55 | done | 63k | 1 | 0 | 0 |
| #66 Write parts logic with tests | Programmer | #55 | done | 122k | 2 | 0 | 0 |
| #65 Move loaders to Data/ and record the scenes and prefabs answer | Programmer | #55 | done | 70k | 1 | 0 | 1 |
| #52 Write the EditMode test check | QA Playtester | #48 | done | 47k | 2 | 0 | 0 |
| #51 Add the EditMode test assembly and one green test | Programmer | #48 | done | 32k | 1 | 0 | 0 |
| #49 Write the technical design for the code-only game | Programmer | #47 | done | 116k | 2 | 0 | 2 |
| #44 Fix mechanic lines and day briefs | UX Designer | #43 | done | 38k | 1 | 0 | 0 |
| #40 Load the content files in the game | Programmer | #35 | done | 23k | 1 | 0 | 0 |
| #39 Write the part catalog | UX Designer | #35 | done | 22k | 1 | 0 | 0 |
| #38 Write the 7 day briefs | UX Designer | #35 | done | 26k | 1 | 0 | 0 |
| #37 Write the mechanic's lines | UX Designer | #35 | done | 26k | 1 | 0 | 0 |
| #36 Write the content check script | QA Playtester | #35 | done | 21k | 1 | 0 | 0 |
| #14 Write the balance loader | Programmer | #11 | done | 28k | 1 | 0 | 0 |
| #13 Write and tune the balance file | Economy Balancer | #11 | done | 1.02M | 6 | 5 | 5 |
| #12 Write the buyer/swapper/releaser simulation (Python check) | QA Playtester | #11 | done | 440k | 4 | 2 | 1 |

### Glossary

- **Request:** the designer's GitHub issue with a goal and a "done when" list.
- **Epic:** one feature, planned by the Director as a group of tasks; merged as one pull request.
- **Task:** one agent's part of an epic: its files, reads, checks and reviewer.
- **Attempt:** one result an agent delivered for a task, followed by its checks and a review; a designer retry starts more.
- **Self-check try:** the agent re-runs its checks and fixes its own work, up to three times per attempt.
- **Needs designer:** a task the agents cannot finish alone: three failed attempts, the same rejection twice, or a question only the designer can answer.
- **Triage:** the Director's answer to a stuck task: answer, add a file, plan a missing task, or ask the designer.
- **Spec:** a JSON file that describes a prefab; the builder turns it into the prefab.
- **Code status report:** the Lead Programmer's read-only check of which features the code really has.
- **Cache write / cache read:** prompt tokens stored for reuse, and stored tokens reused; writes cost more than plain input, reads much less.
