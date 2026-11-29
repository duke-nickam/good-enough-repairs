using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// The commands behind the three ship views: each bay's ship can have parts
    /// moved between ships, can buy and can be released, all through the Run
    /// commands. The views only call these, so these tests cover what each of the
    /// three views does. The station view tests check that a docked ship shows at
    /// its bay's position and scale and that an empty bay shows its empty box at
    /// the same place. The scene itself is not needed.
    /// </summary>
    public class BayViewTests
    {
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
                if (made[i] != null) Object.DestroyImmediate(made[i]);
            }
            made.Clear();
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
