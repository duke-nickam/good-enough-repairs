using System;
using System.Collections.Generic;
using System.IO;
using GoodEnoughRepairs.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// The commands behind the three ship views: each bay's ship can have parts
    /// moved between ships, can buy and can be released, all through the Run
    /// commands. The views only call these, so these tests cover what each of the
    /// three views does. The station view tests check that a docked ship shows at
    /// its bay's position and scale and that an empty bay shows its empty box at
    /// the same place. Further tests cover the empty bay fixes: the EmptyText
    /// position in the prefab and in the built scene, the shot staleness rule, and
    /// the station's sample (box hidden, bay number filled), also in the built scene.
    /// </summary>
    public class BayViewTests
    {
        private const string EmptySpecPath = "Assets/Prefabs/UX/empty_bay.spec.json";
        private const string ScenePath = "Assets/Scenes/Main.unity";

        private BalanceData balance;
        private DockingBays bays;
        private Inventory inventory;
        private PartMoves moves;
        private BuyRelease buyRelease;
        private readonly List<GameObject> made = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            string path = Path.Combine(Application.dataPath, "GameData/balance.json");
            string error;
            balance = BalanceLoader.Parse(File.ReadAllText(path), out error);
            Assert.IsNotNull(balance, "balance.json must load: " + error);

            bays = new DockingBays();
            inventory = new Inventory();
            moves = new PartMoves(inventory, balance);
            buyRelease = new BuyRelease(bays, inventory, balance);

            System.Random rng = new System.Random(5);
            for (int i = 0; i < bays.BayCount; i++)
            {
                bays.TryDock(ShipFactory.Create(balance, balance.days[0], rng));
            }
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < made.Count; i++)
            {
                if (made[i] != null) UnityEngine.Object.DestroyImmediate(made[i]);
            }
            made.Clear();
            TextKeyView.SetShared(ContentData.Empty());
        }

        // The inventory slot that holds this exact part, or -1.
        private int SlotOf(Part part)
        {
            for (int i = 0; i < inventory.SlotCount; i++)
            {
                if (ReferenceEquals(inventory.GetPart(i), part)) return i;
            }
            return -1;
        }

        private GameObject Make(string name, Vector3 position, Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            go.transform.localScale = scale;
            made.Add(go);
            return go;
        }

        private static readonly Vector3[] BayPositions =
        {
            new Vector3(-6f, 1.65f, 0f),
            new Vector3(0f, 1.65f, 0f),
            new Vector3(6f, 1.65f, 0f)
        };

        private static readonly Vector3[] BayScales =
        {
            new Vector3(0.5f, 0.5f, 1f),
            new Vector3(0.6f, 0.6f, 1f),
            new Vector3(0.7f, 0.7f, 1f)
        };

        // A station with three ship views and three empty boxes at the bay spots.
        private StationView MakeStation(out ShipView[] views, out GameObject[] boxes)
        {
            GameObject stationGo = Make("Station", Vector3.zero, Vector3.one);
            StationView station = stationGo.AddComponent<StationView>();
            views = new ShipView[GameRules.DockingBays];
            boxes = new GameObject[GameRules.DockingBays];
            for (int i = 0; i < views.Length; i++)
            {
                views[i] = Make("Ship" + i, BayPositions[i], BayScales[i]).AddComponent<ShipView>();
                boxes[i] = Make("Empty" + i, BayPositions[i], BayScales[i]);
            }
            station.bay1View = views[0];
            station.bay2View = views[1];
            station.bay3View = views[2];
            station.bay1Empty = boxes[0];
            station.bay2Empty = boxes[1];
            station.bay3Empty = boxes[2];
            return station;
        }

        // Adds a text element with the bay_empty key under an empty box.
        private TextKeyView AddLabel(GameObject box)
        {
            GameObject child = new GameObject("EmptyText");
            child.transform.SetParent(box.transform, false);
            child.AddComponent<TextMesh>();
            TextKeyView view = child.AddComponent<TextKeyView>();
            view.textKey = "bay_empty";
            return view;
        }

        private Run MakeRun()
        {
            return RunFactory.Create(balance, ContentData.Empty(), 1);
        }

        private int Margin()
        {
            return BarBand.SurplusMargin(balance.requiredFighterPercent, balance.requiredFreighterPercent);
        }

        [Test]
        public void EachBayHoldsItsOwnShip()
        {
            Assert.IsTrue(bays.IsFull);
            Ship a = bays.GetShip(0);
            Ship b = bays.GetShip(1);
            Ship c = bays.GetShip(2);
            Assert.IsNotNull(a);
            Assert.IsNotNull(b);
            Assert.IsNotNull(c);
            Assert.AreNotSame(a, b);
            Assert.AreNotSame(b, c);
            Assert.AreEqual(0, bays.GetBay(a));
            Assert.AreEqual(1, bays.GetBay(b));
            Assert.AreEqual(2, bays.GetBay(c));
        }

        [Test]
        public void EmptyBayHasNoShip()
        {
            Ship middle = bays.GetShip(1);
            bays.Remove(1);
            Assert.IsNull(bays.GetShip(1));
            Assert.IsNotNull(bays.GetShip(0));
            Assert.IsNotNull(bays.GetShip(2));
            Assert.AreEqual(-1, bays.GetBay(middle));
        }

        [Test]
        public void DockedShipShowsAtItsBayPositionAndScale()
        {
            ShipView[] views;
            GameObject[] boxes;
            StationView station = MakeStation(out views, out boxes);
            Run run = MakeRun();
            station.ShowRun(run, Margin());

            System.Random rng = new System.Random(3);
            Ship ship = ShipFactory.Create(balance, balance.days[0], rng);
            run.Bays.TryDock(ship);
            int bay = run.Bays.GetBay(ship);
            Assert.AreEqual(0, bay);

            station.RefreshBays();

            Assert.IsTrue(views[bay].gameObject.activeSelf);
            Assert.AreSame(ship, views[bay].CurrentShip);
            Assert.AreEqual(BayPositions[bay], views[bay].transform.position);
            Assert.AreEqual(BayScales[bay], views[bay].transform.localScale);
        }

        [Test]
        public void ShipsInAllBaysKeepTheirOwnPositions()
        {
            ShipView[] views;
            GameObject[] boxes;
            StationView station = MakeStation(out views, out boxes);
            Run run = MakeRun();
            station.ShowRun(run, Margin());

            System.Random rng = new System.Random(4);
            for (int i = 0; i < run.Bays.BayCount; i++)
            {
                run.Bays.TryDock(ShipFactory.Create(balance, balance.days[0], rng));
            }
            station.RefreshBays();

            for (int i = 0; i < views.Length; i++)
            {
                Assert.AreSame(run.Bays.GetShip(i), views[i].CurrentShip);
                Assert.AreEqual(BayPositions[i], views[i].transform.position, "bay " + (i + 1));
                Assert.AreEqual(BayScales[i], views[i].transform.localScale, "bay " + (i + 1));
            }
        }

        [Test]
        public void EmptyBayShowsItsBoxAtTheSamePosition()
        {
            ShipView[] views;
            GameObject[] boxes;
            StationView station = MakeStation(out views, out boxes);
            Run run = MakeRun();
            station.ShowRun(run, Margin());

            for (int i = 0; i < boxes.Length; i++)
            {
                Assert.IsTrue(boxes[i].activeSelf, "empty box of bay " + (i + 1));
                Assert.IsFalse(views[i].gameObject.activeSelf, "ship view of bay " + (i + 1));
                Assert.AreEqual(views[i].transform.position, boxes[i].transform.position);
                Assert.AreEqual(views[i].transform.localScale, boxes[i].transform.localScale);
            }
        }

        [Test]
        public void BoxHidesWhenAShipDocksAndReturnsWhenItLeaves()
        {
            ShipView[] views;
            GameObject[] boxes;
            StationView station = MakeStation(out views, out boxes);
            Run run = MakeRun();
            station.ShowRun(run, Margin());

            System.Random rng = new System.Random(6);
            Ship ship = ShipFactory.Create(balance, balance.days[0], rng);
            run.Bays.TryDock(ship);
            int bay = run.Bays.GetBay(ship);

            // The run's dock event updates the view with no frame needed.
            Assert.IsFalse(boxes[bay].activeSelf);
            Assert.IsTrue(views[bay].gameObject.activeSelf);
            for (int i = 0; i < boxes.Length; i++)
            {
                if (i != bay) Assert.IsTrue(boxes[i].activeSelf, "bay " + (i + 1) + " is still empty");
            }

            run.Bays.Remove(bay);

            Assert.IsTrue(boxes[bay].activeSelf);
            Assert.IsFalse(views[bay].gameObject.activeSelf);
            Assert.AreEqual(BayPositions[bay], boxes[bay].transform.position);
            Assert.AreEqual(BayScales[bay], boxes[bay].transform.localScale);
        }

        // ---- fault 3: the bay number reaches the text inside each box

        [Test]
        public void ShowRunGivesEachBoxTextItsBayNumber()
        {
            ShipView[] views;
            GameObject[] boxes;
            StationView station = MakeStation(out views, out boxes);
            TextKeyView[] labels = new TextKeyView[boxes.Length];
            for (int i = 0; i < boxes.Length; i++) labels[i] = AddLabel(boxes[i]);
            TextKeyView.SetShared(PrefabSpecBuilder.LoadContent());

            station.ShowRun(MakeRun(), Margin());

            for (int i = 0; i < labels.Length; i++)
            {
                string text = labels[i].GetComponent<TextMesh>().text;
                Assert.IsFalse(text.Contains("{0}"), "bay " + (i + 1) + ": " + text);
                Assert.IsTrue(text.Contains((i + 1).ToString()), "bay " + (i + 1) + ": " + text);
            }
        }

        // ---- fault 2 and 3 in a sample (what the screenshot shows)

        [Test]
        public void SampleHidesTheBoxOfEveryBayWithAShipViewAndFillsTheNumber()
        {
            ShipView[] views;
            GameObject[] boxes;
            StationView station = MakeStation(out views, out boxes);
            TextKeyView[] labels = new TextKeyView[boxes.Length];
            for (int i = 0; i < boxes.Length; i++) labels[i] = AddLabel(boxes[i]);
            TextKeyView.SetShared(PrefabSpecBuilder.LoadContent());

            station.ShowSample(MakeRun(), balance, false, "release", new int[PartTypes.All.Length]);

            for (int i = 0; i < boxes.Length; i++)
            {
                Assert.IsFalse(boxes[i].activeSelf, "empty box of bay " + (i + 1));
                string text = labels[i].GetComponent<TextMesh>().text;
                Assert.IsFalse(text.Contains("{0}"), "bay " + (i + 1) + ": " + text);
            }
        }

        [Test]
        public void SampleKeepsABoxWhoseBayHasNoShipView()
        {
            ShipView[] views;
            GameObject[] boxes;
            StationView station = MakeStation(out views, out boxes);
            station.bay2View = null;

            station.ShowSample(MakeRun(), balance, false, "release", new int[PartTypes.All.Length]);

            Assert.IsFalse(boxes[0].activeSelf);
            Assert.IsTrue(boxes[1].activeSelf);
            Assert.IsFalse(boxes[2].activeSelf);
        }

        // ---- the built scene

        // Opens Main.unity next to the open scene. Ignores the test when the scene
        // or the empty bay has not been built yet.
        private Scene OpenMainAdditive()
        {
            if (!File.Exists(ScenePath)) Assert.Ignore("Main.unity is not there yet.");
            return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        private static StationView FindStationIn(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                StationView s = roots[i].GetComponentInChildren<StationView>(true);
                if (s != null) return s;
            }
            return null;
        }

        [Test]
        public void BuiltSceneSampleHidesEveryEmptyBoxAndFillsItsNumber()
        {
            Scene scene = OpenMainAdditive();
            try
            {
                StationView station = FindStationIn(scene);
                if (station == null || station.bay1Empty == null || station.bay2Empty == null ||
                    station.bay3Empty == null)
                {
                    Assert.Ignore("The station or its empty boxes are not built yet.");
                }
                GameObject[] boxes = { station.bay1Empty, station.bay2Empty, station.bay3Empty };
                TextKeyView.SetShared(PrefabSpecBuilder.LoadContent());

                station.ShowSample(MakeRun(), balance, false, "release", new int[PartTypes.All.Length]);

                for (int i = 0; i < boxes.Length; i++)
                {
                    Assert.IsFalse(boxes[i].activeSelf, "empty box of bay " + (i + 1));
                    TextKeyView label = boxes[i].GetComponentInChildren<TextKeyView>(true);
                    Assert.IsNotNull(label, "text inside the empty box of bay " + (i + 1));
                    string text = label.GetComponent<TextMesh>().text;
                    Assert.IsFalse(text.Contains("{0}"), "bay " + (i + 1) + ": " + text);
                    Assert.IsTrue(text.Contains((i + 1).ToString()), "bay " + (i + 1) + ": " + text);
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        // ---- fault 1: EmptyText position, size and sorting reach the prefab and the scene

        private static SpecObject EmptyTextSpec()
        {
            if (!File.Exists(EmptySpecPath)) Assert.Ignore("empty_bay.spec.json is not there.");
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(File.ReadAllText(EmptySpecPath));
            Assert.IsNotNull(spec);
            for (int i = 0; i < spec.objects.Length; i++)
            {
                if (spec.objects[i].name == "EmptyText") return spec.objects[i];
            }
            Assert.Fail("EmptyText is not in empty_bay.spec.json");
            return null;
        }

        private static void AssertEmptyTextMatches(Transform root, SpecObject want, string where)
        {
            Transform t = root.Find("EmptyText");
            Assert.IsNotNull(t, where + ": EmptyText");
            Assert.AreEqual(want.posX, t.localPosition.x, 0.0001f, where + " posX");
            Assert.AreEqual(want.posY, t.localPosition.y, 0.0001f, where + " posY");
            TextMesh tm = t.GetComponent<TextMesh>();
            Assert.IsNotNull(tm, where + ": TextMesh");
            float size = want.textSize > 0f ? want.textSize : 0.3f;
            Assert.AreEqual(size / 6.4f, tm.characterSize, 0.0001f, where + " size");
            MeshRenderer mr = t.GetComponent<MeshRenderer>();
            Assert.IsNotNull(mr, where + ": MeshRenderer");
            Assert.AreEqual(want.sortingOrder, mr.sortingOrder, where + " sorting");
        }

        [Test]
        public void EmptyTextInThePrefabMatchesTheSpec()
        {
            SpecObject want = EmptyTextSpec();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UX/EmptyBay.prefab");
            if (prefab == null) Assert.Ignore("EmptyBay.prefab is not built yet.");

            AssertEmptyTextMatches(prefab.transform, want, "prefab");
        }

        [Test]
        public void EmptyTextInTheSceneInstancesMatchesTheSpec()
        {
            SpecObject want = EmptyTextSpec();
            Scene scene = OpenMainAdditive();
            try
            {
                int found = 0;
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    if (!roots[i].name.StartsWith("EmptyBay_Bay", StringComparison.Ordinal)) continue;
                    AssertEmptyTextMatches(roots[i].transform, want, roots[i].name);
                    found++;
                }
                if (found == 0) Assert.Ignore("The EmptyBay instances are not built yet.");
                Assert.AreEqual(GameRules.DockingBays, found);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void ShotIsStaleWhenTheSceneIsNewerThanTheShot()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ger_bayview_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string shot = Path.Combine(dir, "shot.png");
                string scene = Path.Combine(dir, "Main.unity");
                File.WriteAllText(shot, "x");
                File.WriteAllText(scene, "x");
                DateTime now = DateTime.UtcNow;
                File.SetLastWriteTimeUtc(shot, now.AddMinutes(-10));
                File.SetLastWriteTimeUtc(scene, now.AddMinutes(-20));
                Assert.IsFalse(PrefabSpecBuilder.ShotIsStale(shot, new[] { scene }));

                File.SetLastWriteTimeUtc(scene, now);
                Assert.IsTrue(PrefabSpecBuilder.ShotIsStale(shot, new[] { scene }));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ShotDependenciesIncludeTheSceneAndEveryPrefab()
        {
            string[] deps = PrefabSpecBuilder.ShotDependencies(ScenePath);
            List<string> full = new List<string>();
            for (int i = 0; i < deps.Length; i++) full.Add(Path.GetFullPath(deps[i]));

            if (File.Exists(ScenePath)) CollectionAssert.Contains(full, Path.GetFullPath(ScenePath));

            string prefabs = Path.Combine(Application.dataPath, "Prefabs");
            if (Directory.Exists(prefabs))
            {
                string[] found = Directory.GetFiles(prefabs, "*.prefab", SearchOption.AllDirectories);
                for (int i = 0; i < found.Length; i++) CollectionAssert.Contains(full, Path.GetFullPath(found[i]));
            }

            // The game data files are still part of it.
            string[] data = PrefabSpecBuilder.DataFiles();
            for (int i = 0; i < data.Length; i++) CollectionAssert.Contains(full, Path.GetFullPath(data[i]));
        }

        [Test]
        public void DragBetweenShipsInBays2And3SwapsTheParts()
        {
            Ship s2 = bays.GetShip(1);
            Ship s3 = bays.GetShip(2);
            Part p2 = s2.GetPart(PartType.Engine);
            Part p3 = s3.GetPart(PartType.Engine);
            Assert.IsNotNull(p2);
            Assert.IsNotNull(p3);

            MoveResult r = moves.Move(PartSlot.OnShip(s2, PartType.Engine), PartSlot.OnShip(s3, PartType.Engine));

            Assert.IsTrue(r.Success);
            Assert.AreSame(p3, s2.GetPart(PartType.Engine));
            Assert.AreSame(p2, s3.GetPart(PartType.Engine));
        }

        [Test]
        public void DragToWrongSlotTypeSnapsBack()
        {
            Ship s1 = bays.GetShip(0);
            Ship s3 = bays.GetShip(2);
            Part engine = s1.GetPart(PartType.Engine);
            Part hull = s3.GetPart(PartType.HullPlate);

            MoveResult r = moves.Move(PartSlot.OnShip(s1, PartType.Engine), PartSlot.OnShip(s3, PartType.HullPlate));

            Assert.IsFalse(r.Success);
            Assert.AreSame(engine, s1.GetPart(PartType.Engine));
            Assert.AreSame(hull, s3.GetPart(PartType.HullPlate));
        }

        [Test]
        public void DragFromEachShipToInventoryAndBackWorks()
        {
            for (int bay = 0; bay < bays.BayCount; bay++)
            {
                Ship ship = bays.GetShip(bay);
                Part thruster = ship.GetPart(PartType.Thruster);
                Assert.IsNotNull(thruster);

                MoveResult toInv = moves.Move(PartSlot.OnShip(ship, PartType.Thruster), PartSlot.InInventoryAny());
                Assert.IsTrue(toInv.Success, "bay " + (bay + 1) + " to inventory");
                Assert.IsNull(ship.GetPart(PartType.Thruster));

                int slot = SlotOf(thruster);
                Assert.GreaterOrEqual(slot, 0, "part is in the inventory");
                MoveResult back = moves.Move(PartSlot.InInventory(slot), PartSlot.OnShip(ship, PartType.Thruster));
                Assert.IsTrue(back.Success, "bay " + (bay + 1) + " back to ship");
                Assert.AreSame(thruster, ship.GetPart(PartType.Thruster));
            }
        }

        [Test]
        public void DragToFullInventorySnapsBack()
        {
            int slot;
            while (inventory.FirstFreeSlot >= 0) inventory.TryAdd(new Part(PartType.Engine, 50), out slot);

            Ship s3 = bays.GetShip(2);
            Part engine = s3.GetPart(PartType.Engine);

            MoveResult r = moves.Move(PartSlot.OnShip(s3, PartType.Engine), PartSlot.InInventoryAny());

            Assert.IsFalse(r.Success);
            Assert.AreSame(engine, s3.GetPart(PartType.Engine));
        }

        [Test]
        public void BuyWorksFromEveryBay()
        {
            for (int bay = 0; bay < bays.BayCount; bay++)
            {
                Ship ship = bays.GetShip(bay);
                PartType found = PartType.Engine;
                bool any = false;
                PartType[] types = PartTypes.All;
                for (int i = 0; i < types.Length && !any; i++)
                {
                    if (buyRelease.PreviewBuy(ship, types[i]).CanBuy)
                    {
                        found = types[i];
                        any = true;
                    }
                }
                Assert.IsTrue(any, "bay " + (bay + 1) + " should have a slot below the level");

                BuyResult r = buyRelease.Buy(ship, found);
                Assert.IsTrue(r.Success);
                Assert.AreEqual(Part.MaxCondition, ship.GetPart(found).Condition);
                Assert.IsFalse(buyRelease.PreviewBuy(ship, found).CanBuy);
            }
        }

        [Test]
        public void ReleaseWorksFromEveryBayAndFreesIt()
        {
            for (int bay = 0; bay < bays.BayCount; bay++)
            {
                Ship ship = bays.GetShip(bay);
                ReleasePreview preview = buyRelease.PreviewRelease(ship);
                ReleaseResult r = buyRelease.Release(ship);

                Assert.IsTrue(r.Success);
                Assert.AreEqual(bay, r.Bay);
                Assert.AreEqual(preview.NetResult, r.NetResult);
                Assert.AreEqual(ship.Payment - r.PenaltyFills * r.PenaltyPrice, r.NetResult);
                Assert.IsNull(bays.GetShip(bay));
            }
            Assert.AreEqual(bays.BayCount, bays.FreeBayCount);
        }

        [Test]
        public void ReleaseFillsEveryWeakSlotSoTheShipLeavesRepaired()
        {
            Ship ship = bays.GetShip(0);
            int weak = ship.BelowLevelCount;
            Assert.Greater(weak, 0, "the sample ship starts with weak parts");

            ReleaseResult r = buyRelease.Release(ship);

            Assert.IsTrue(r.Success);
            Assert.AreEqual(weak, r.PenaltyFills);
            Assert.AreEqual(0, ship.BelowLevelCount);
        }

        [Test]
        public void ReleasingAShipTwiceIsRefused()
        {
            Ship ship = bays.GetShip(1);
            Assert.IsTrue(buyRelease.Release(ship).Success);

            ReleaseResult again = buyRelease.Release(ship);

            Assert.IsFalse(again.Success);
            Assert.AreEqual(ReleaseRefusal.NotDocked, again.Reason);
        }
    }
}
