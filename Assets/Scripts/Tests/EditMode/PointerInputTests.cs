using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Tests of the pointer input of the station views. They call the views'
    /// screen-position methods, so no device or scene is needed. A test camera
    /// turns world points into screen positions, so the tests do not depend on
    /// the window size. The run has no clock today: StartDay docks the ships at
    /// once and a release docks the next ship at once, so every setup is fixed
    /// by the seed. A drag moves the Part object (PartView) made by the
    /// PartSpawner from a template object that stands in for the Part prefab.
    /// </summary>
    public sealed class PointerInputTests
    {
        private const int ViewCount = 3;
        private const float ViewSpacing = 6f;

        private BalanceData balance;
        private ContentData content;
        private Run run;
        private Camera cam;
        private Sprite sprite;
        private Texture2D texture;
        private InventoryView inv;
        private WarningView warning;
        private PartSpawner spawner;
        private ShipView[] shipViews;
        private readonly List<GameObject> objects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;

            string json = File.ReadAllText(Path.Combine(Application.dataPath, "GameData/balance.json"));
            string error;
            balance = BalanceLoader.Parse(json, out error);
            Assert.IsNotNull(balance, error);
            content = ContentLoader.Load((GameDataAsset)null);

            run = RunFactory.Create(balance, content, 1);
            RunResult started = run.StartDay();
            Assert.IsTrue(started.Success);
            Assert.AreEqual(ViewCount, DockedCount(), "StartDay should dock 3 ships at once.");

            texture = new Texture2D(1, 1);
            sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

            GameObject camGo = Make("Camera", null, new Vector3(0f, 0f, -10f), 1f);
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;

            GameObject warnGo = Make("Warning", null, Vector3.zero, 1f);
            warning = warnGo.AddComponent<WarningView>();
            warning.Bind(run.Commands, content);

            BuildInventory();
            BuildShipViews();
            BuildSpawner();
        }

        [TearDown]
        public void TearDown()
        {
            if (inv != null) inv.PointerCancel();
            if (spawner != null) spawner.Unbind();
            if (warning != null) warning.Close();
            if (shipViews != null)
            {
                for (int i = 0; i < shipViews.Length; i++)
                {
                    if (shipViews[i] != null) Call(shipViews[i], "OnDisable");
                }
            }
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i] != null) UnityEngine.Object.DestroyImmediate(objects[i]);
            }
            objects.Clear();
            if (sprite != null) UnityEngine.Object.DestroyImmediate(sprite);
            if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            LogAssert.ignoreFailingMessages = false;
        }

        // Helpers

        private int DockedCount()
        {
            int n = 0;
            for (int i = 0; i < GameRules.DockingBays; i++)
            {
                if (run.Bays.GetShip(i) != null) n++;
            }
            return n;
        }

        private static void Call(object target, string method)
        {
            MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            if (m != null) m.Invoke(target, null);
        }

        private GameObject Make(string name, Transform parent, Vector3 local, float size)
        {
            GameObject go = new GameObject(name);
            if (parent == null) objects.Add(go);
            else go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = new Vector3(size, size, 1f);
            return go;
        }

        private SpriteRenderer MakeSprite(string name, Transform parent, Vector3 local, float size)
        {
            GameObject go = Make(name, parent, local, size);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            return sr;
        }

        private void BuildInventory()
        {
            GameObject go = Make("Inventory", null, Vector3.zero, 1f);
            inv = go.AddComponent<InventoryView>();
            for (int i = 0; i < GameRules.InventorySlots; i++)
            {
                Vector3 pos = new Vector3(i - 4.5f, -3f, 0f);
                inv.slots[i].area = MakeSprite("Slot" + i, go.transform, pos, 0.8f);
                inv.slots[i].partAnchor = Make("Anchor" + i, go.transform, pos, 1f).transform;
            }
            inv.binArea = MakeSprite("Bin", go.transform, new Vector3(0f, -6f, 0f), 1f);
            SpriteRenderer panel = MakeSprite("Panel", go.transform, new Vector3(0f, -3f, 0f), 1f);
            panel.transform.localScale = new Vector3(12f, 1.5f, 1f);
            inv.panelArea = panel;
            inv.Bind(run.Moves, balance);
        }

        private void BuildShipViews()
        {
            shipViews = new ShipView[ViewCount];
            for (int k = 0; k < ViewCount; k++)
            {
                GameObject go = Make("Ship" + k, null, new Vector3(k * ViewSpacing, 0f, 0f), 1f);
                ShipView v = go.AddComponent<ShipView>();
                for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
                {
                    Vector3 pos = new Vector3(i - 2f, 3f, 0f);
                    v.slotAreas[i] = MakeSprite("Part" + i, go.transform, pos, 0.8f);
                    v.partAnchors[i] = Make("Anchor" + i, go.transform, pos, 1f).transform;
                    v.buyButtons[i] = MakeSprite("Buy" + i, go.transform, new Vector3(i - 2f, 2f, 0f), 0.8f);
                }
                v.releaseButton = MakeSprite("Release", go.transform, new Vector3(0f, 0.5f, 0f), 0.8f);
                v.Bind(run.Commands, warning, content);
                v.Show(run.Bays.GetShip(k), 10);
                Call(v, "OnEnable");
                shipViews[k] = v;
            }
        }

        // The template stands in for the Part prefab. The spawner then makes one
        // Part object for every part on a ship and in the inventory.
        private void BuildSpawner()
        {
            GameObject template = Make("PartTemplate", null, Vector3.zero, 1f);
            template.AddComponent<PartView>();
            GameObject spawnGo = Make("Spawner", null, Vector3.zero, 1f);
            spawner = spawnGo.AddComponent<PartSpawner>();
            spawner.partPrefab = template;
            spawner.Bind(run, inv);
            Assert.AreEqual(ViewCount * GameRules.PartSlotsPerShip, spawner.PartCount);
        }

        private Vector2 ScreenOf(Transform t)
        {
            Vector3 p = cam.WorldToScreenPoint(t.position);
            return new Vector2(p.x, p.y);
        }

        private Vector2 ScreenOf(SpriteRenderer sr)
        {
            return ScreenOf(sr.transform);
        }

        private Vector2 ScreenOfWorld(Vector3 world)
        {
            Vector3 p = cam.WorldToScreenPoint(world);
            return new Vector2(p.x, p.y);
        }

        private Ship ShipAt(int bay)
        {
            Ship ship = run.Bays.GetShip(bay);
            Assert.IsNotNull(ship, "Bay " + bay + " has no ship.");
            return ship;
        }

        private void Drag(Vector2 start, Vector2 end)
        {
            Assert.IsTrue(inv.PointerDown(start), "The press did not start a drag.");
            Assert.IsTrue(InventoryView.AnyDragging);
            inv.PointerDrag(end);
            inv.PointerUp(end);
            Assert.IsFalse(InventoryView.AnyDragging);
        }

        // Drag and drop

        [Test]
        public void DragFromShipSlot_ToInventorySlot_MovesPart()
        {
            Ship ship = ShipAt(0);
            PartType type = PartTypes.All[1];
            Part part = ship.GetPart(type);
            Assert.IsNotNull(part);

            Drag(ScreenOf(shipViews[0].slotAreas[1]), ScreenOf(inv.slots[3].area));

            Assert.IsNull(ship.GetPart(type));
            Part stored = run.Moves.Inventory.GetPart(3);
            Assert.IsNotNull(stored);
            Assert.AreEqual(part.Condition, stored.Condition);

            // The Part object moved with it.
            Assert.IsNull(shipViews[0].PartViewAt(1));
            PartView moved = inv.PartViewAt(3);
            Assert.IsNotNull(moved);
            Assert.AreSame(stored, moved.ShownPart);
        }

        [Test]
        public void DragFromInventory_ToShipSlot_MovesPartBack()
        {
            Ship ship = ShipAt(0);
            PartType type = PartTypes.All[0];
            Part part = ship.GetPart(type);
            Assert.IsNotNull(part);
            run.Moves.Move(PartSlot.OnShip(ship, type), PartSlot.InInventory(0));
            Assert.IsNotNull(run.Moves.Inventory.GetPart(0));
            Assert.IsNull(ship.GetPart(type));
            Assert.IsNotNull(inv.PartViewAt(0));

            Drag(ScreenOf(inv.slots[0].area), ScreenOf(shipViews[0].slotAreas[0]));

            Assert.IsNull(run.Moves.Inventory.GetPart(0));
            Part back = ship.GetPart(type);
            Assert.IsNotNull(back);
            Assert.AreEqual(part.Condition, back.Condition);
            Assert.IsNull(inv.PartViewAt(0));
            Assert.IsNotNull(shipViews[0].PartViewAt(0));
        }

        [Test]
        public void DropOnBin_BinsPart()
        {
            Ship ship = ShipAt(0);
            PartType type = PartTypes.All[2];
            Assert.IsNotNull(ship.GetPart(type));

            Drag(ScreenOf(shipViews[0].slotAreas[2]), ScreenOf(inv.binArea));

            Assert.IsNull(ship.GetPart(type));
            for (int i = 0; i < GameRules.InventorySlots; i++)
            {
                Assert.IsNull(run.Moves.Inventory.GetPart(i), "A binned part must not be in the inventory.");
            }
            Assert.IsNull(shipViews[0].PartViewAt(2), "The binned part's object is removed.");
        }

        [Test]
        public void DragStarted_PartLeavesSlotAndIsRaised()
        {
            ShipAt(0);
            PartView pv = shipViews[0].PartViewAt(0);
            Assert.IsNotNull(pv);

            Assert.IsTrue(inv.PointerDown(ScreenOf(shipViews[0].slotAreas[0])));
            Assert.IsTrue(pv.IsDragging);
            Assert.IsNull(shipViews[0].PartViewAt(0), "The slot it left looks empty.");

            inv.PointerCancel();
            Assert.IsFalse(pv.IsDragging);
            Assert.AreSame(pv, shipViews[0].PartViewAt(0));
        }

        [Test]
        public void RefusedMove_FullInventory_SnapsBack()
        {
            // Two ships of five parts fill the 10 inventory slots.
            for (int bay = 0; bay < 2; bay++)
            {
                for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
                {
                    run.Moves.Move(PartSlot.OnShip(ShipAt(bay), PartTypes.All[i]), PartSlot.InInventoryAny());
                }
            }
            for (int i = 0; i < GameRules.InventorySlots; i++)
            {
                Assert.IsNotNull(run.Moves.Inventory.GetPart(i), "Inventory slot " + i + " is empty.");
            }

            Ship ship = ShipAt(2);
            PartType type = PartTypes.All[0];
            Part part = ship.GetPart(type);
            Assert.IsNotNull(part);
            PartView pv = shipViews[2].PartViewAt(0);
            Assert.IsNotNull(pv);
            Transform anchor = shipViews[2].partAnchors[0];

            // Drop on the panel, away from the slots: the inventory is full.
            Vector3 panelPoint = new Vector3(5.4f, inv.panelArea.transform.position.y, 0f);
            Drag(ScreenOf(shipViews[2].slotAreas[0]), ScreenOfWorld(panelPoint));

            Assert.AreSame(part, ship.GetPart(type));
            Assert.AreSame(pv, shipViews[2].PartViewAt(0));
            Assert.AreSame(anchor, pv.transform.parent);
            Assert.AreEqual(Vector3.zero, pv.transform.localPosition);
        }

        [Test]
        public void DropOnNothing_SnapsBack()
        {
            Ship ship = ShipAt(0);
            PartType type = PartTypes.All[0];
            Part part = ship.GetPart(type);
            PartView pv = shipViews[0].PartViewAt(0);
            Assert.IsNotNull(pv);
            Transform anchor = shipViews[0].partAnchors[0];

            Drag(ScreenOf(shipViews[0].slotAreas[0]), ScreenOfWorld(new Vector3(-9f, 4f, 0f)));

            Assert.AreSame(part, ship.GetPart(type));
            Assert.AreSame(pv, shipViews[0].PartViewAt(0));
            Assert.AreSame(anchor, pv.transform.parent);
            Assert.AreEqual(Vector3.zero, pv.transform.localPosition);
        }

        // Buy and release clicks

        [Test]
        public void BuyClick_OnWeakSlot_OpensBuyWarning()
        {
            ShipAt(0);
            int weak = -1;
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                if (shipViews[0].IsBuyActive(i))
                {
                    weak = i;
                    break;
                }
            }
            Assert.GreaterOrEqual(weak, 0, "The ship has no buyable slot.");

            Assert.IsTrue(shipViews[0].HandlePress(ScreenOf(shipViews[0].buyButtons[weak])));
            Assert.IsTrue(warning.IsOpen);

            // A click behind the open warning does nothing.
            Assert.IsFalse(shipViews[0].HandlePress(ScreenOf(shipViews[0].releaseButton)));
            Assert.IsFalse(shipViews[0].HandlePress(ScreenOf(shipViews[0].buyButtons[weak])));

            warning.Cancel();
            Assert.IsFalse(warning.IsOpen);
        }

        [Test]
        public void BuyClick_OnInactiveButton_OpensNothing()
        {
            ShipAt(0);
            int strong = -1;
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                if (!shipViews[0].IsBuyActive(i))
                {
                    strong = i;
                    break;
                }
            }
            Assert.GreaterOrEqual(strong, 0, "Every slot is buyable.");

            shipViews[0].HandlePress(ScreenOf(shipViews[0].buyButtons[strong]));

            Assert.IsFalse(warning.IsOpen);
        }

        [Test]
        public void ReleaseClick_WithWeakParts_OpensReleaseWarning_AndDoesNotRelease()
        {
            Ship ship = ShipAt(0);
            Assert.Greater(run.Commands.PreviewRelease(ship).PenaltyFills, 0);

            Assert.IsTrue(shipViews[0].HandlePress(ScreenOf(shipViews[0].releaseButton)));

            Assert.IsTrue(warning.IsOpen);
            Assert.AreSame(ship, run.Bays.GetShip(0));
            warning.Cancel();
            Assert.AreSame(ship, run.Bays.GetShip(0));
        }

        [Test]
        public void ReleaseClick_WithNothingWeak_ReleasesAtOnce()
        {
            Ship ship = ShipAt(0);
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                if (shipViews[0].IsBuyActive(i)) run.Commands.Buy(ship, PartTypes.All[i]);
            }
            Assert.AreEqual(0, run.Commands.PreviewRelease(ship).PenaltyFills, "The ship was not fixed.");

            bool left = false;
            run.Bays.ShipLeft += (leftShip, leftBay) =>
            {
                if (leftShip == ship) left = true;
            };

            Assert.IsTrue(shipViews[0].HandlePress(ScreenOf(shipViews[0].releaseButton)));

            Assert.IsFalse(warning.IsOpen);
            Assert.IsTrue(left, "ShipLeft did not fire for the released ship.");
            Assert.AreNotSame(ship, run.Bays.GetShip(0));
        }

        // Pointer rules

        [Test]
        public void PressThatStartsDrag_DoesNotBuyOrRelease()
        {
            ShipAt(0);
            // The buy button sits exactly on the part slot.
            shipViews[0].buyButtons[0].transform.position = shipViews[0].slotAreas[0].transform.position;
            Vector2 pos = ScreenOf(shipViews[0].slotAreas[0]);

            Assert.IsTrue(inv.PointerDown(pos));
            Assert.IsFalse(shipViews[0].HandlePress(pos));
            Assert.IsFalse(warning.IsOpen);

            inv.PointerCancel();
            Assert.IsFalse(InventoryView.AnyDragging);
        }

        [Test]
        public void OpenWarning_BlocksDragAndClicks()
        {
            Ship ship = ShipAt(0);
            Assert.IsTrue(warning.OpenRelease(ship));
            Assert.IsTrue(WarningView.AnyOpen);

            Assert.IsFalse(inv.PointerDown(ScreenOf(shipViews[0].slotAreas[0])));
            Assert.IsFalse(shipViews[0].HandlePress(ScreenOf(shipViews[0].buyButtons[0])));
            Assert.IsFalse(shipViews[0].HandlePress(ScreenOf(shipViews[0].releaseButton)));
            Assert.IsFalse(InventoryView.AnyDragging);

            warning.Cancel();
            Assert.IsFalse(WarningView.AnyOpen);
            Assert.IsTrue(inv.PointerDown(ScreenOf(shipViews[0].slotAreas[0])));
            inv.PointerCancel();
        }

        [Test]
        public void PressOnEmptySpot_StartsNothing()
        {
            ShipAt(0);
            Vector2 empty = ScreenOfWorld(new Vector3(-9f, 4f, 0f));

            Assert.IsFalse(inv.PointerDown(empty));
            Assert.IsFalse(shipViews[0].HandlePress(empty));
            Assert.IsFalse(InventoryView.AnyDragging);
        }
    }
}
