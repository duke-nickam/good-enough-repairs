using System.Collections.Generic;
using GoodEnoughRepairs.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Tests of the spare-part marker on the Part object: on a ship part, on an
    /// inventory part, after a move, while dragged, and cleared. The Part prefab is
    /// replaced by a template object made in the test. No scene, device or play mode.
    /// </summary>
    public class SpareMarkerTests
    {
        private BalanceData balance;
        private ContentData content;
        private Run run;
        private PartSpawner spawner;
        private ShipView shipView;
        private InventoryView inventory;
        private Texture2D texture;
        private Sprite sprite;
        private int margin;
        private readonly List<GameObject> made = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            balance = PrefabSpecBuilder.LoadBalance();
            Assert.IsNotNull(balance, "balance.json must load");
            content = PrefabSpecBuilder.LoadContent();
            TextKeyView.SetShared(content);
            margin = BarBand.SurplusMargin(balance.requiredFighterPercent, balance.requiredFreighterPercent);

            run = RunFactory.Create(balance, content, 1);
            Assert.IsTrue(run.StartDay().Success);

            texture = new Texture2D(1, 1);
            sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);

            GameObject template = MakeTemplate(true);
            spawner = Make("Spawner", null).AddComponent<PartSpawner>();
            spawner.partPrefab = template;

            shipView = MakeShipView();
            inventory = MakeInventory();
            inventory.Bind(run.Moves, balance);
            spawner.Bind(run, inventory);
            shipView.Show(run.Bays.GetShip(0), margin);
        }

        [TearDown]
        public void TearDown()
        {
            if (spawner != null) spawner.Unbind();
            for (int i = 0; i < made.Count; i++)
            {
                if (made[i] != null) Object.DestroyImmediate(made[i]);
            }
            made.Clear();
            if (sprite != null) Object.DestroyImmediate(sprite);
            if (texture != null) Object.DestroyImmediate(texture);
            TextKeyView.SetShared(ContentData.Empty());
        }

        private GameObject Make(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            if (parent == null) made.Add(go);
            else go.transform.SetParent(parent, false);
            return go;
        }

        private GameObject MakeTemplate(bool withMarker)
        {
            GameObject t = Make("PartTemplate", null);
            PartView pv = t.AddComponent<PartView>();

            SpriteRenderer backSr = Make("Back", t.transform).AddComponent<SpriteRenderer>();
            backSr.sprite = sprite;
            pv.back = backSr;

            GameObject bar = Make("Bar", t.transform);
            bar.transform.localScale = new Vector3(3f, 0.2f, 1f);
            SpriteRenderer barSr = bar.AddComponent<SpriteRenderer>();
            barSr.sprite = sprite;
            pv.barFill = barSr;

            pv.nameLabel = Make("Name", t.transform).AddComponent<PartLabelView>();

            if (withMarker)
            {
                SpriteRenderer m = Make("Marker", t.transform).AddComponent<SpriteRenderer>();
                m.sprite = sprite;
                m.enabled = true;
                pv.marker = m;
            }
            return t;
        }

        private ShipView MakeShipView()
        {
            GameObject go = Make("ShipView", null);
            ShipView view = go.AddComponent<ShipView>();
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                view.partAnchors[i] = Make("Anchor" + i, go.transform).transform;
                view.slotNames[i] = Make("SlotName" + i, go.transform);
            }
            return view;
        }

        private InventoryView MakeInventory()
        {
            GameObject go = Make("Inventory", null);
            InventoryView view = go.AddComponent<InventoryView>();
            for (int i = 0; i < view.slots.Length; i++)
            {
                GameObject slot = Make("Slot" + i, go.transform);
                view.slots[i].partAnchor = Make("Anchor" + i, slot.transform).transform;
            }
            return view;
        }

        private int EngineSlot()
        {
            return System.Array.IndexOf(PartTypes.All, PartType.Engine);
        }

        private int MarkedViewCount()
        {
            int n = 0;
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                PartView pv = shipView.PartViewAt(i);
                if (pv != null && pv.IsMarked) n++;
            }
            for (int i = 0; i < inventory.SlotCount; i++)
            {
                PartView pv = inventory.PartViewAt(i);
                if (pv != null && pv.IsMarked) n++;
            }
            return n;
        }

        private int AddToInventory(PartType type, int condition, out Part part)
        {
            part = new Part(type, condition);
            int slot;
            Assert.IsTrue(run.Moves.Inventory.TryAdd(part, out slot));
            inventory.Refresh();
            return slot;
        }

        [Test]
        public void NothingIsMarkedAtStart()
        {
            Assert.AreEqual(GameRules.PartSlotsPerShip, spawner.PartCount);
            Assert.AreEqual(0, MarkedViewCount());
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                Assert.IsFalse(shipView.PartViewAt(i).marker.enabled, "marker " + i);
            }
        }

        [Test]
        public void MarkOnShipPart_ShowsOnlyThatPartsMarker()
        {
            Part engine = run.Bays.GetShip(0).GetPart(PartType.Engine);
            spawner.Mark(engine);

            Assert.AreEqual(1, MarkedViewCount());
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                PartView pv = shipView.PartViewAt(i);
                Assert.AreEqual(i == EngineSlot(), pv.IsMarked, "slot " + i);
                Assert.AreEqual(i == EngineSlot(), pv.marker.enabled, "marker " + i);
            }
        }

        [Test]
        public void MarkOnInventoryPart_ShowsItsMarker()
        {
            Part part;
            int slot = AddToInventory(PartType.Thruster, 80, out part);
            spawner.Mark(part);

            PartView pv = inventory.PartViewAt(slot);
            Assert.IsNotNull(pv);
            Assert.IsTrue(pv.IsMarked);
            Assert.IsTrue(pv.marker.enabled);
            Assert.AreEqual(1, MarkedViewCount());
        }

        [Test]
        public void ANewMarkReplacesTheOldOne()
        {
            Part part;
            int slot = AddToInventory(PartType.Thruster, 80, out part);
            spawner.Mark(run.Bays.GetShip(0).GetPart(PartType.Engine));
            spawner.Mark(part);

            Assert.IsFalse(shipView.PartViewAt(EngineSlot()).IsMarked);
            Assert.IsTrue(inventory.PartViewAt(slot).IsMarked);
            Assert.AreEqual(1, MarkedViewCount());
        }

        [Test]
        public void MarkFollowsThePartAfterAMove()
        {
            Ship ship = run.Bays.GetShip(0);
            Part engine = ship.GetPart(PartType.Engine);
            spawner.Mark(engine);
            PartView before = shipView.PartViewAt(EngineSlot());

            Assert.IsTrue(run.Moves.Move(PartSlot.OnShip(ship, PartType.Engine), PartSlot.InInventoryAny()).Success);

            PartView found = null;
            for (int i = 0; i < inventory.SlotCount; i++)
            {
                PartView pv = inventory.PartViewAt(i);
                if (pv != null && ReferenceEquals(pv.ShownPart, engine)) found = pv;
            }
            Assert.IsNotNull(found, "the part is in the inventory now");
            Assert.AreSame(before, found, "the part keeps its Part object");
            Assert.IsTrue(found.IsMarked);
            Assert.IsTrue(found.marker.enabled);
            Assert.AreEqual(1, MarkedViewCount());
        }

        [Test]
        public void MarkStaysOnThePartWhileDragged()
        {
            spawner.Mark(run.Bays.GetShip(0).GetPart(PartType.Engine));
            PartView pv = shipView.PartViewAt(EngineSlot());

            pv.BeginDrag(pv.transform.position);
            pv.DragTo(pv.transform.position + new Vector3(2f, 1f, 0f));

            Assert.IsTrue(pv.IsMarked);
            Assert.IsTrue(pv.marker.enabled);
            Assert.AreSame(pv.transform, pv.marker.transform.parent, "the marker is a child of the part");

            pv.EndDrag();
            Assert.IsTrue(pv.marker.enabled);
        }

        [Test]
        public void ClearMarkHidesEveryMarker()
        {
            spawner.Mark(run.Bays.GetShip(0).GetPart(PartType.Engine));
            spawner.ClearMark();

            Assert.AreEqual(0, MarkedViewCount());
            Assert.IsNull(spawner.MarkedPart);
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                Assert.IsFalse(shipView.PartViewAt(i).marker.enabled, "marker " + i);
            }
        }

        [Test]
        public void MarkOnAPartThatIsBinnedIsDropped()
        {
            Part part;
            int slot = AddToInventory(PartType.Engine, 50, out part);
            spawner.Mark(part);
            object result = run.Moves.Bin(PartSlot.InInventory(slot));
            Assert.IsNotNull(result);

            Assert.IsNull(run.Moves.Inventory.GetPart(slot), "the part is binned");
            Assert.IsNull(spawner.MarkedPart);
            Assert.AreEqual(0, MarkedViewCount());
        }

        [Test]
        public void PartWithoutAMarkerObject_DoesNotThrow()
        {
            GameObject bare = MakeTemplate(false);
            PartView pv = bare.GetComponent<PartView>();
            Assert.DoesNotThrow(() => pv.SetMarked(true));
            Assert.IsTrue(pv.IsMarked);
            Assert.DoesNotThrow(() => pv.SetMarked(false));
            Assert.IsFalse(pv.IsMarked);
        }
    }
}
