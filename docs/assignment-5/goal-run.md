# Assignment 5: the goal run

The standing goal [#54](https://github.com/duke-nickam/good-enough-repairs/issues/54) as the runner and the designer wrote it, Nov 15-19, 2026, copied from the issue's comments. Each "Gaps, best first" block is one gap pass and its ranking; the epic plan and the Done report follow it.

## Nov 15, 2026 1:07 (CET) - Director

The board has no open epics, and five are Done: #11 Economy, #35 Game content from the GDD, #43 Content polish, #47 Technical design, #48 EditMode test check. I can't tell from the titles whether #35 and #43 cover the MVP features beyond data and content. Those features are the 3 bays with ship arrival, move/bin/buy/release with the penalty fill, the 10-slot inventory, the junkyard, credits/upkeep/bankruptcy, quiet and busy days, and the day start, end-of-day and run end screens. The same question applies to the tutorial with its fallback hint, and to the buyer/swapper simulation. Please tell me which MVP features #35 and #43 already delivered. If the answer is all of them, I will close the goal as met. If not, I will list the missing features as gaps and plan them.

## Nov 15, 2026 1:16 (CET) - Designer

#11 delivered only balance.json, the Python economy simulation (agents/checks/simulate.py, with the buyer and swapper bots) and the balance loader. #35 and #43 delivered only text content (mechanic lines, day briefs, part catalog), their loader and the content check.
None of the gameplay features exist yet: 3 bays with ship arrival, ships and parts with the required levels, move/bin/buy/release with the penalty fill, the 10-slot inventory, the junkyard, credits/upkeep/bankruptcy, quiet and busy days, and the day start, end-of-day and run end screens. They are all gaps, and so are the tutorial and the fallback hint.
The buyer/swapper simulation counts as done for now (Python); moving it to the C# game is a later item.

## Nov 15, 2026 1:25 (CET) - Director

**Goal:** Every GDD feature in the current scope (the MVP) is done.
**Done when:** Every such feature has a Done epic (built, tested and merged).

The board has only data, simulation and content epics done. All gameplay features are missing. Six open epics (#55-#60) cover most of them. Busy days, the run end screen, the tutorial and the fallback hint have no epic yet.

Gaps, best first:
- #55 Docking bays, ships and parts: Priority 70: 30 swap loop + 50 (5 gaps need it) - 10 size L = 70
- #56 Inventory, move and bin: No priority yet: waits for Docking bays, ships and parts
- #57 Buy and release with penalty fill: No priority yet: waits for Docking bays, ships and parts, Inventory, move and bin
- #58 Junkyard: No priority yet: waits for Inventory, move and bin
- #59 Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary: No priority yet: waits for Docking bays, ships and parts, Buy and release with penalty fill
- #60 Day start screen: No priority yet: waits for Junkyard, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #61 Busy days with countdown: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #62 Run end screen: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #63 Guided tutorial (day 0): No priority yet: waits for Docking bays, ships and parts, Inventory, move and bin, Buy and release with penalty fill, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #64 Fallback swapping hint: No priority yet: waits for Docking bays, ships and parts, Inventory, move and bin, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary

## Nov 15, 2026 1:25 (CET) - Director

Epic #55 says the player sees 3 bays, ships, parts and condition bars, so it needs scenes and prefabs, which are the show layer. The approved technical design leaves open where they live (its open question 1). Should the Programmer's scenes stay in Assets/Scenes, and the UX Designer's prefabs go in Assets/Prefabs/UX, outside Assets/Scripts? Once you answer, I will plan the whole epic: move the loaders to Data/, then the parts, ships and bays logic with tests, then the show layer. I won't plan only the logic half, because the epic would then be marked Done without the player seeing anything.

## Nov 15, 2026 1:33 (CET) - Designer

Scenes stay in Assets/Scenes (Main.unity). No prefabs for now: the show layer in Assets/Scripts/UX/ builds simple placeholder visuals in code at runtime (bays, ships, parts with condition bars). Agents do not edit scene or prefab files; the designer adds the show layer's entry component to Main.unity by hand. When real art comes, prefabs go in Assets/Prefabs/UX. Record this in docs/crew/technical-design.md (open question 1) as part of the epic.
Agreed: plan the whole epic, logic and show layer.

## Nov 15, 2026 1:37 (CET) - Director

**Goal:** Every GDD feature in the current scope (the MVP) is done.
**Done when:** Every such feature has a Done epic (built, tested and merged).

Only data, simulation and content epics are Done, so every gameplay feature is still a gap. Epics #55-#64 already cover all ten, and the designer has agreed that #55 is planned whole, logic and show layer.

Gaps, best first:
- #55 Docking bays, ships and parts: Priority 70: 30 swap loop + 50 (5 gaps need it) - 10 size L = 70
- #56 Inventory, move and bin: No priority yet: waits for Docking bays, ships and parts
- #57 Buy and release with penalty fill: No priority yet: waits for Docking bays, ships and parts, Inventory, move and bin
- #58 Junkyard: No priority yet: waits for Inventory, move and bin
- #59 Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary: No priority yet: waits for Docking bays, ships and parts, Buy and release with penalty fill
- #60 Day start screen: No priority yet: waits for Junkyard, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #61 Busy days with countdown: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #62 Run end screen: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #63 Guided tutorial (day 0): No priority yet: waits for Docking bays, ships and parts, Inventory, move and bin, Buy and release with penalty fill, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #64 Fallback swapping hint: No priority yet: waits for Docking bays, ships and parts, Inventory, move and bin, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary

## Nov 15, 2026 1:39 (CET) - Director

Epic #55 in four tasks: move the loaders to Data/ and record the folder answer in the technical design, then parts logic, then ships and bays logic with tests, then a code-built placeholder show layer in UX/ that displays the bays, ships, parts and condition bars.

**#55 Docking bays, ships and parts**
- #65 Move loaders to Data/ and record the scenes and prefabs answer (Programmer, reviewed by QA Playtester)
- #66 Write parts logic with tests (Programmer, reviewed by QA Playtester)
- #67 Write ships and docking bays logic with tests (Programmer, reviewed by QA Playtester)
- #68 Build the placeholder show layer for bays, ships and parts (UX Designer, reviewed by Programmer)

Tasks are in Backlog: move them to Todo to start.

## Nov 18, 2026 21:35 (CET) - Runner

Epic #55 Docking bays, ships and parts is Done.

## Nov 19, 2026 5:57 (CET) - Director

**Goal:** Every GDD feature in the current scope (the MVP) is done.
**Done when:** Every such feature has a Done epic (built, tested and merged).

Only epic #55 of the gameplay features is Done. Nine open epics without tasks (#56-#64) cover everything else that is missing in the MVP.

Gaps, best first:
- #56 Inventory, move and bin: Priority 65: 30 swap loop + 40 (4 gaps need it) - 5 size M = 65
- #57 Buy and release with penalty fill: No priority yet: waits for Inventory, move and bin
- #58 Junkyard: No priority yet: waits for Inventory, move and bin
- #59 Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary: No priority yet: waits for Buy and release with penalty fill
- #60 Day start screen: No priority yet: waits for Junkyard, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #61 Busy days with countdown: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #62 Run end screen: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #63 Guided tutorial (day 0): No priority yet: waits for Inventory, move and bin, Buy and release with penalty fill, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #64 Fallback swapping hint: No priority yet: waits for Inventory, move and bin, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary

## Nov 19, 2026 5:58 (CET) - Director

Epic #56 in two tasks: the inventory, move and bin logic with EditMode tests, then the show layer in UX/ that lets the player drag parts between ships and the inventory and bin them. Credits are not tracked yet (epic #59), so bin reports the scrap amount from balance.json in its result and event.

**#56 Inventory, move and bin**
- #95 Write inventory, move and bin logic with tests (Programmer, reviewed by Lead Programmer)
- #96 Build the placeholder inventory and drag-and-drop show layer (UX Designer, reviewed by Lead Programmer)

Tasks are in Backlog: move them to Todo to start.

## Nov 19, 2026 6:19 (CET) - Designer

Replan #56 Inventory, move and bin: I closed #95 and #96 as not planned. The inventory panel is a prefab from a spec, as in the updated technical design: the Programmer writes the view script and extends the builder tool if needed, and the Technical Artist writes the spec, reviewed by the UX Designer from the screenshot.

## Nov 19, 2026 6:22 (CET) - Director

**Goal:** Every GDD feature in the current scope (the MVP) is done.
**Done when:** Every such feature has a Done epic (built, tested and merged).

Epic #55 is Done, but the inventory, buy and release, junkyard, day cycle, screens, busy days, tutorial and fallback hint are still missing. Epic #56 is open again with no tasks, because the designer closed its first tasks to replan it with a prefab spec.

Gaps, best first:
- #56 Inventory, move and bin: Priority 65: 30 swap loop + 40 (4 gaps need it) - 5 size M = 65
- #57 Buy and release with penalty fill: No priority yet: waits for Inventory, move and bin
- #58 Junkyard: No priority yet: waits for Inventory, move and bin
- #59 Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary: No priority yet: waits for Buy and release with penalty fill
- #60 Day start screen: No priority yet: waits for Junkyard, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #61 Busy days with countdown: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #62 Run end screen: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #63 Guided tutorial (day 0): No priority yet: waits for Inventory, move and bin, Buy and release with penalty fill, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #64 Fallback swapping hint: No priority yet: waits for Inventory, move and bin, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary

## Nov 19, 2026 14:58 (CET) - Director

**Goal:** Every GDD feature in the current scope (the MVP) is done.
**Done when:** Every such feature has a Done epic (built, tested and merged).

Only epic #55 of the gameplay features is Done. Epic #56 is open again with no tasks after the designer closed its first tasks, so it is the top gap. Epics #57-#64 cover everything else still missing.

Gaps, best first:
- #56 Inventory, move and bin: Priority 65: 30 swap loop + 40 (4 gaps need it) - 5 size M = 65
- #57 Buy and release with penalty fill: No priority yet: waits for Inventory, move and bin
- #58 Junkyard: No priority yet: waits for Inventory, move and bin
- #59 Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary: No priority yet: waits for Buy and release with penalty fill
- #60 Day start screen: No priority yet: waits for Junkyard, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #61 Busy days with countdown: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #62 Run end screen: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #63 Guided tutorial (day 0): No priority yet: waits for Inventory, move and bin, Buy and release with penalty fill, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #64 Fallback swapping hint: No priority yet: waits for Inventory, move and bin, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary

## Nov 19, 2026 15:00 (CET) - Director

Epic #56 in three tasks: inventory, move and bin logic with EditMode tests; the view script and builder support for drag and drop; then the Technical Artist's specs for the inventory panel and the ship slots as drop targets. Credits are not tracked yet (epic #59), so bin reports the scrap amount from balance.json in its result and event.

**#56 Inventory, move and bin**
- #97 Write inventory, move and bin logic with tests (Programmer, reviewed by Lead Programmer)
- #98 Write the inventory view script, drag-and-drop and builder support (Programmer, reviewed by Lead Programmer)
- #99 Write the specs for the inventory panel and the ship slot drop targets (Technical Artist, reviewed by UX Designer)

Tasks are in Backlog: move them to Todo to start.

## Nov 20, 2026 0:14 (CET) - Runner

Epic #56 Inventory, move and bin is Done.

## Nov 20, 2026 0:15 (CET) - Director

**Goal:** Every GDD feature in the current scope (the MVP) is done.
**Done when:** Every such feature has a Done epic (built, tested and merged).

Epics #55 and #56 are Done, but the buy and release, junkyard, day cycle, day start, busy days, run end, tutorial and fallback hint epics are still open with no tasks. All eight are gaps.

Gaps, best first:
- #57 Buy and release with penalty fill: Priority 45: 30 swap loop + 20 (2 gaps need it) - 5 size M = 45
- #58 Junkyard: Priority 35: 30 swap loop + 10 (1 gap needs it) - 5 size M = 35
- #59 Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary: No priority yet: waits for Buy and release with penalty fill
- #60 Day start screen: No priority yet: waits for Junkyard, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #61 Busy days with countdown: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #62 Run end screen: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #63 Guided tutorial (day 0): No priority yet: waits for Buy and release with penalty fill, Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary
- #64 Fallback swapping hint: No priority yet: waits for Day cycle: credits, upkeep, bankruptcy, quiet days and end-of-day summary

## Nov 20, 2026 0:16 (CET) - Director

Epic #57 in three tasks: buy and release logic with tests, the view script with builder support for the buy button, release button and warning, then the Technical Artist's specs. The view task no longer reads the spec, and the spec task depends on it.

**#57 Buy and release with penalty fill**
- #101 Write buy and release logic with tests (Programmer, reviewed by Lead Programmer)
- #102 Write the buy and release view scripts and builder support (Programmer, reviewed by Lead Programmer)
- #103 Write the specs for the buy buttons, release button and warning dialog (Technical Artist, reviewed by UX Designer)

Tasks are in Backlog: move them to Todo to start.

## Nov 20, 2026 0:49 (CET) - Runner

Epic #57 Buy and release with penalty fill is Done.
