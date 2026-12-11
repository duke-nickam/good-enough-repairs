# Good Enough Repairs - Technical Design

Author: Programmer. Status: updated with the designer's answers, for approval.

## 1. The one rule

All game rules run in code. The whole game (7-day run, bays, parts, inventory, junkyard, actions, credits, day types, bankruptcy) plays as pure C# with no scene, graphic or sound. Scenes, graphics and sound only show the game and react to its events. They never decide anything.

This lets EditMode tests and the QA Playtester's bots play full runs in seconds with no one watching.

## 2. Folders and assemblies

All code is under `Assets/Scripts`, one subfolder per assembly. Each assembly has its own assembly definition.

| Folder | Assembly | Holds | References |
|---|---|---|---|
| `Logic/` | `GoodEnoughRepairs.Logic` (`noEngineReferences` on) | all rules, one subfolder per system (below) | nothing |
| `Data/` | `GoodEnoughRepairs.Data` | the data asset `GameDataAsset` and the loaders `BalanceLoader`, `ContentLoader` | Logic, UnityEngine |
| `UX/` | `GoodEnoughRepairs.UX` | the show layer's view scripts (Programmer) | Logic, Data, Unity.InputSystem, UnityEngine.UI |
| `Bots/` | `GoodEnoughRepairs.Bots` | the QA Playtester's buyer and swapper bots | Logic, Data |
| `Tests/EditMode/` | `GoodEnoughRepairs.Tests.EditMode` | EditMode tests (not in the build) | Logic, Data, UX, Editor (tests of the show layer and of Editor tools need them) |

The namespace stays `GoodEnoughRepairs` in every folder. `UX/` is outside `Logic/`, so the boundary is real: Logic cannot see UX, Data, a scene or any UnityEngine type.

### Logic subfolders (GDD: bays, parts, inventory, economy, screens)

| Subfolder | Holds | Status |
|---|---|---|
| `Logic/Economy/` | `BalanceData`, credits, prices, payments, penalty price, upkeep | `BalanceData.cs` is here; the rest is new |
| `Logic/Content/` | `ContentData` and its file classes: mechanic lines, day briefs, part catalog, UI text | `ContentData.cs` is here |
| `Logic/Parts/` | part type, condition, required level check, part generation | new |
| `Logic/Bays/` | ships, 3 docking bays, arrival schedule, release | new |
| `Logic/Inventory/` | the 10-slot shared inventory, bin | new |
| `Logic/Junkyard/` | the 15 parts of a day, salvage | new |
| `Logic/Run/` | the run, day flow, day types, bankruptcy, player commands, events | new |
| `Logic/Screens/` | what each screen shows as plain data (for example the release warning's net result) | new |

`GameDataAsset.cs`, `BalanceLoader.cs` and `ContentLoader.cs` live in `Data/`. In the game code, they are the only code that reads `TextAsset` data, uses `JsonUtility` on the data files and logs data errors with `Debug`. `BalanceData` and `ContentData` are plain `[Serializable]` classes (System only), so they stay in Logic.

Scenes, prefabs, sprites and sound are not code. They are the show layer. Editor tools are in `Assets/Editor` (Editor assembly, references UX). The builder tool is game-neutral, in its own assembly: `Assets/Editor/SpecBuilder/` (`SpecBuilder.Editor`, references only UX's building blocks and TextMeshPro); what it needs to know about the game comes from `Assets/Editor/GameBuilderSetup.cs`, and views show samples through `ISampleView` with the game's `SampleSupport`.

## 3. Logic and show layer

**Logic:** no `MonoBehaviour`, `GameObject`, scene, UI, audio or sprite types, no `Time.time`, no `UnityEngine.Random`, no `UnityEngine` at all. Randomness is `System.Random`.

**Show layer (`UX/`, scenes, prefabs):** `MonoBehaviour`s that display state, animations, art and sound.
- It references Logic. Logic never references it.
- It reads state and calls player commands (section 5). It holds no rules and no copy of the state.
- The first-time-playing flag is saved with `PlayerPrefs` by the show layer. There is no other saving in the MVP.

## 4. Events and file separation

- As in the GDD's Engine integration: the Programmer owns the game's events and the scene files. The UX Designer's feedback only listens to those events from its own folder and visual prefabs. Neither edits the other's files.
- Events are plain C# `event` delegates on the run and its systems, not `UnityEvent`. The UX layer subscribes from code in `UX/`, so no event wiring lives in Logic.
- An event fires after the state has changed and carries what a listener needs (for example the part and the credits it paid). Listeners must not change state from inside an event. They call commands instead.
- Events are named from the GDD's moments, for example: part binned, part moved, part bought, part salvaged, ship docked, ship released (with net result and penalty fills), credits changed, day started, countdown reached 0, day ended, bankrupt, run ended. The exact list is in the code and is the contract with the UX Designer. A change to it is announced in the task summary.
- Every sound, effect and mechanic line (`ContentData.GetLine`) is triggered by an event. Nothing is triggered by polling.

## 5. Driving a run step by step

One `Run` object holds the whole game state. It has no hidden inputs.

- **Inputs:** a `BalanceData`, a `ContentData` and a seed. The same three give the same run.
- **Randomness:** separate `System.Random` streams are derived from the seed: one for ships, one for the junkyard. Mechanic lines use their own `Random` (`ContentData` already takes one), so choosing a line never changes the game's outcome.
- **Time (today):** the run has no clock yet. No class in Logic has a method that moves time in milliseconds, and `Run` has no `Advance`. Nothing in Logic reads `playerActionMs`, `shipTurnoverMs`, `dayStartLandingMs` or `shipEverySeconds`. Ship docking needs 0 ms: see Ship arrivals. Nothing reads real time.
  - **Planned, not built yet (epic #61, busy days with countdown, GDD "Win/lose conditions & progression"):** the run gets its own clock in milliseconds. The show layer moves it with real frame time; a bot or test moves it with `playerActionMs`, `shipTurnoverMs` and `dayStartLandingMs` from `balance.json`. The method name and signature are set by that epic.
- **Ship arrivals (today):** every day is a quiet day with a fixed ship count from `balance.json` (`Run.ShipsInDay`). `Run.StartDay()` charges upkeep, fires `DayStarted`, then docks ships at once (0 ms), one by one, until the bays are full or all of the day's ships exist. A release docks the next ship at once, inside the run's `ShipReleased` handler. A ship is created by `ShipFactory.Create` just before it docks, never earlier. The day ends when the last ship is released. The GDD line "as soon as a released ship leaves the screen, the next ship enters" is show-layer animation time and does not change this.
  - **Events:** `DockingBays.ShipDocked` is `event Action<Ship, int>` (the ship and its bay), reached as `run.Bays.ShipDocked`. `DockingBays.ShipLeft` is `event Action<Ship, int>` (the ship and the bay it left), reached as `run.Bays.ShipLeft`. `BuyRelease.ShipReleased` is `event Action<ReleaseResult>` (net result and penalty fills), reached as `run.Commands.ShipReleased`. On a release they fire in this order: `ShipLeft`, then `ShipReleased`, then `ShipDocked` for the next ship.
  - **Planned, not built yet (epic #61):** on a busy day, arrival times follow `shipEverySeconds`; when the countdown reaches 0, ships that have not yet entered never come and pay nothing. Waiting ships are not visible to the player and do not exist in the state. Docked ships are finished, and the day ends when the last one is released.
- **Commands:** one method per player action (GDD table): move part (swap on an occupied slot, snap back on a full inventory), salvage, bin, buy, release, plus start the day and continue. Each returns a result with a reason when refused. Nothing throws on a bad move.
- **Previews:** read-only methods give the numbers behind the warnings: the buy price and whether the old part would be binned, and the release net result (payment minus penalty parts). The UI shows these and never works them out itself.
- **Day flow:** day start (brief from `day_briefs.json`, junkyard open), play, day end summary, then the next day or run end. Upkeep is charged at the start of the day. Bankruptcy is checked only at day end. A ship can always be released.
- **Reading state:** bays, ships, parts, inventory, junkyard, credits, clock and the day's countdown or ships left, as read-only views.

A bot loop: create the run, then repeat read state, call commands (`Advance` is planned, not built yet: see Time), until the run ends. `agents/checks/simulate.py` is the reference for the rules and the time model. The C# must give the same results for the same rules, including its rounding of the penalty price (the shop price times 120%, rounded half up).

**Example for a test (today's API):** get 3 docked ships from a fixed seed, release one, see it leave. No clock step is needed, because `StartDay()` docks at once. It needs day 1 to have at least 3 ships in `balance.json`.

```csharp
Run run = RunFactory.Create(balance, content, 1); // any fixed seed
Ship leftShip = null;
int leftBay = -1;
run.Bays.ShipLeft += (ship, bay) => { leftShip = ship; leftBay = bay; };

RunResult started = run.StartDay();               // docks ships at once
Assert.IsTrue(started.Success);
Assert.AreEqual(run.Bays.BayCount, run.Bays.Ships.Length);
Assert.IsTrue(run.Bays.IsFull);

Ship first = run.Bays.GetShip(0);
ReleaseResult released = run.Release(first);
Assert.IsTrue(released.Success);
Assert.AreSame(first, leftShip);
Assert.AreEqual(0, leftBay);
```

## 6. Loading balance.json and content

- **Files:** `Assets/GameData/balance.json` and `Assets/GameData/content/` (`mechanic_lines.json`, `day_briefs.json`, `part_catalog.json`, `ui_text.json`). They are normal project assets, imported by Unity as `TextAsset`s.
- **Data asset:** `GameDataAsset` (a `ScriptableObject` in `Data/`) has one `TextAsset` field per file: `balance`, `dayBriefs`, `mechanicLines`, `partCatalog`, `uiText`. The designer makes it in the editor (Assets > Create > Good Enough Repairs > Game Data) and drops the five files into its fields. Agents never write the asset file by hand.
- **Why:** the text is packed into the build with the asset, so loading works the same on every platform. No code reads a file path at game start.
- **Game start:** `StationView` has the field `gameData` (a `GameDataAsset`), set in `Main.unity`. In `Awake` it calls `ContentLoader.Load(gameData)` and `BalanceLoader.Load(gameData)`. The loaders read the `.text` of each `TextAsset` and parse it.
- **Never throw:** both `Load` methods log errors and never throw, also when the asset or one of its fields is not assigned. `BalanceLoader.Load` returns null on a missing or bad file; `StationView` then logs a clear message and disables itself. `ContentLoader.Load` always returns usable content (empty text for what is missing).
- **Temporary:** `ContentLoader.Load()` with no argument uses `GameDataAsset.Current` (the last loaded asset), or empty content when there is none. It is kept only because `TextKeyView` still calls it. Both go once `TextKeyView` gets the asset passed in.
- **Tests, bots and editor tools:** read the file text themselves from `Assets/GameData` (for example `Path.Combine(Application.dataPath, "GameData/balance.json")`) and call `BalanceLoader.Parse(json, out error)` and `ContentLoader.ParseLines/ParseBriefs/ParseParts/ParseUiText`. These do not log and need no data asset or scene. A test can also build `BalanceData` or `ContentData` directly in code, with no Data reference needed for that.
- **Run creation:** one factory in `Logic/Run/` takes `BalanceData`, `ContentData` and a seed and returns a `Run`. The game start, tests and bots all use it.
- **Validation:** `BalanceLoader.Parse` only checks that required objects exist. The full balance rules are checked by `agents/checks/simulate.py`. The run does not re-check them.
- JSON stays readable by `JsonUtility`: `[Serializable]` classes, arrays, no dictionaries, no top-level arrays.
- No balance number or player text is hard-coded. Fixed GDD rules (3 bays, 10 inventory slots, 15 junkyard parts, 7 days, the five part types engine, hull plate, shield generator, thruster and power core) are named constants in one place in Logic.

## 7. Tests and bots

- EditMode tests and bots call the same factory and commands as the game. Neither needs a scene, play mode or any asset besides the JSON files.
- Tests check the GDD rules directly: release always possible, penalty fill price, buy button only for empty or weak slots, full inventory snaps back, binned part pays once, credits add up, ships that have not entered at countdown 0 never come, same seed gives the same run.

## 8. Open questions for the designer

1. **Scenes and prefabs folder.** The GDD says the Programmer owns the scene files and the UX Designer owns visual prefabs, but not where they live. Should they sit outside `Assets/Scripts` (for example `Assets/Scenes` and `Assets/Prefabs`, with the UX Designer's prefabs in a `UX` subfolder)?

   **Answer (designer):** Scenes stay in `Assets/Scenes` (`Main.unity`). Prefabs go in `Assets/Prefabs/UX`.

   **Update (designer, after the pilot, #70):** everything the player sees is a prefab built from a spec, never built in code at runtime. The Programmer writes the view scripts in `UX/` and the builder tool, and extends the tool when a spec needs something new. The Technical Artist writes the spec (`Assets/Prefabs/UX/<name>.spec.json`); a check runs the builder in Unity, which makes the prefab, places it in `Main.unity` and takes a screenshot for the UX Designer's review. Agents never write scene or prefab files by hand.
2. **How bots run.** The bots live in the Unity project in `Scripts/Bots/`. Should they run as EditMode tests, or from a batch-mode menu command? Either works without a scene.

## 9. Technology choices

Use the component or API Unity currently recommends for the job. New work never adds a use of a legacy or deprecated one. Known legacy in this project, with what to use instead:

| Legacy | Use instead |
|---|---|
| TextMesh | TextMeshPro (the MeshRenderer component, not the Canvas one) |
| OnGUI / IMGUI for game UI | uGUI (IMGUI stays fine for editor tools) |
| The old Input Manager | The Input System |

Existing legacy use is debt: it is listed here and not extended, and it is migrated when a request asks for it. When a choice is not obvious, the design note names the component and why.

**Changes that need the designer first.** Work inside the task's scope that is easy to undo (code, specs, rebuilt prefabs, tests) needs no approval. These need the designer's approval before they are done, even when an API can do them: adding or removing a package, package resources or imported assets; changing project or player settings; third-party assets with a license; upgrading Unity or a package; deleting, moving or renaming many assets; skipping a test or weakening a check. The design note asks in one paragraph: what, why, the cheaper alternative, and what happens if the answer is no. After a yes, the step is done by an editor method that a check runs in batch mode, never by hand. A step that truly needs a person (a license, an account, an install) is asked the same way, with the exact steps and what to commit.
