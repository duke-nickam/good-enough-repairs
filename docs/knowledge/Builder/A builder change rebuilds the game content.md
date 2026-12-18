A task that changes the spec builder (Assets/Editor/SpecBuilder/) or the game's side of it
(Assets/Editor/GameBuilderSetup.cs) looks finished when its own tests pass, even when the request is tool only. But
every prefab in Assets/Prefabs/UX/ and the Main scene are built by that builder, so the change can break or quietly
change them, and no test of the tool shows it. Such a task's card needs the rebuild check:
check build_unity GoodEnoughRepairs.EditorTools.PrefabSpecBuilder.BuildAll Assets/Editor/SpecBuilder/PrefabSpecBuilder.cs
For a tool-only request it proves that no game content changed. It was missed on two builder tasks and added by hand.
