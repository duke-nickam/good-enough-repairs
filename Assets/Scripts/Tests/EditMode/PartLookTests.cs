using System.Collections.Generic;
using GoodEnoughRepairs.EditorTools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Tests of the Part object: its look on a ship and in the inventory, the fixed
    /// name of an empty ship slot, and a drag with snap back from a ship slot. The
    /// Part prefab is replaced by a template object made in the test, so no prefab
    /// file is needed. No scene, device or play mode.
    /// </summary>
    public sealed class PartLookTests
    {
        private const float BarFullWidth = 3f;

        // A host that is not a Unity object.
        private sealed class PlainHost : IPartHost
        {
            public Transform PartAnchor(int slot)
            {
                return null;
            }

            public void Attach(int slot, PartView part)
            {
            }

            public void Detach(PartView part)
            {
            }
        }

        private BalanceData balance;
        private ContentData content;
        private Run run;
        private PartSpawner spawner;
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

            GameObject template = MakeTemplate();
            GameObject spawnGo = Make("Spawner", null);
            spawner = spawnGo.AddComponent<PartSpawner>();
            spawner.partPrefab = template;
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

        private GameObject MakeTemplate()
        {
            GameObject t = Make("PartTemplate", null);
            PartView pv = t.AddComponent<PartView>();

            GameObject back = Make("Back", t.transform);
            SpriteRenderer backSr = back.AddComponent<SpriteRenderer>();
            backSr.sprite = sprite;
            pv.back = backSr;

            GameObject bar = Make("Bar", t.transform);
            bar.transform.localScale = new Vector3(BarFullWidth, 0.2f, 1f);
            SpriteRenderer barSr = bar.AddComponent<SpriteRenderer>();
            barSr.sprite = sprite;
            pv.barFill = barSr;

            GameObject label = Make("Name", t.transform);
            pv.nameLabel = label.AddComponent<PartLabelView>();
            return t;
        }

        private ShipView MakeShipView(out GameObject[] names, out Transform[] anchors)
        {
            GameObject go = Make("ShipView", null);
            ShipView view = go.AddComponent<ShipView>();
            names = new GameObject[GameRules.PartSlotsPerShip];
            anchors = new Transform[GameRules.PartSlotsPerShip];
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                anchors[i] = Make("Anchor" + i, go.transform).transform;
                anchors[i].localPosition = new Vector3(0f, -i * 0.5f, 0f);
                names[i] = Make("SlotName" + i, go.transform);
                view.partAnchors[i] = anchors[i];
                view.slotNames[i] = names[i];
            }
            return view;
        }

        private InventoryView MakeInventory(out Transform[] anchors, out Transform barArea,
            out Transform freighterMark, out Transform fighterMark)
        {
            GameObject go = Make("Inventory", null);
            InventoryView view = go.AddComponent<InventoryView>();
            anchors = new Transform[view.slots.Length];
            for (int i = 0; i < anchors.Length; i++)
            {
                GameObject slot = Make("Slot" + i, go.transform);
                anchors[i] = Make("Anchor" + i, slot.transform).transform;
                view.slots[i].partAnchor = anchors[i];
            }
            GameObject first = anchors[0].parent.gameObject;
            barArea = Make("BarArea", first.transform).transform;
            barArea.localPosition = new Vector3(-1.5f, 0f, 0f);
            barArea.localScale = new Vector3(BarFullWidth, 0.3f, 1f);
            freighterMark = Make("MarkFreighter", first.transform).transform;
            fighterMark = Make("MarkFighter", first.transform).transform;
            view.slots[0].barArea = barArea;
            view.slots[0].freighterMark = freighterMark;
            view.slots[0].fighterMark = fighterMark;
            return view;
        }

        [Test]
        public void PartOnShip_ShowsBarColorOfTheShipsLevel_AndCoversTheFixedName()
        {
            GameObject[] names;
            Transform[] anchors;
            ShipView view = MakeShipView(out names, out anchors);
            spawner.Bind(run, null);

            Ship ship = run.Bays.GetShip(0);
            view.Show(ship, margin);

            Assert.AreEqual(GameRules.PartSlotsPerShip, spawner.PartCount);
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                Part part = ship.GetPart(PartTypes.All[i]);
                PartView pv = view.PartViewAt(i);
                Assert.IsNotNull(pv, "slot " + i);
                Assert.AreSame(part, pv.ShownPart);
                Assert.AreSame(anchors[i], pv.transform.parent);
                Assert.AreEqual(BarColors.ColorFor(part, ship.RequiredLevel, margin), pv.BarColor, "color " + i);
                float fraction = part.Condition / (float)Part.MaxCondition;
                Assert.AreEqual(fraction, pv.BarFraction, 0.0001f);
                Assert.AreEqual(BarFullWidth * fraction, pv.barFill.transform.localScale.x, 0.0001f);
                Assert.IsFalse(names[i].activeSelf, "the part covers the fixed name of slot " + i);
            }
            Assert.AreEqual("Engine", view.PartViewAt(0).nameLabel.ShownText);
        }

        [Test]
        public void PartInInventory_UsesTheMarksColors_AndMarksComeFromTheBarArea()
        {
            Transform[] anchors;
            Transform barArea;
            Transform freighterMark;
            Transform fighterMark;
            InventoryView inv = MakeInventory(out anchors, out barArea, out freighterMark, out fighterMark);
            inv.Bind(run.Moves, balance);
            spawner.Bind(run, inv);

            int slot;
            Assert.IsTrue(run.Moves.Inventory.TryAdd(
                new Part(PartType.Engine, balance.requiredFreighterPercent), out slot));
            inv.Refresh();

            PartView pv = inv.PartViewAt(slot);
            Assert.IsNotNull(pv);
            Assert.AreSame(anchors[slot], pv.transform.parent);
            Assert.AreEqual(BarColors.Passes, pv.BarColor);
            Assert.AreEqual("Engine", pv.nameLabel.ShownText);

            float expectedFreighter = barArea.localPosition.x +
                barArea.localScale.x * balance.requiredFreighterPercent / (float)Part.MaxCondition;
            float expectedFighter = barArea.localPosition.x +
                barArea.localScale.x * balance.requiredFighterPercent / (float)Part.MaxCondition;
            Assert.AreEqual(expectedFreighter, freighterMark.localPosition.x, 0.0001f);
            Assert.AreEqual(expectedFighter, fighterMark.localPosition.x, 0.0001f);

            // An empty inventory slot shows no Part object, so no name.
            Assert.IsNull(inv.PartViewAt(slot + 1));
        }

        [Test]
        public void SameLayoutOnShipAndInInventory()
        {
            GameObject[] names;
            Transform[] shipAnchors;
            ShipView ship = MakeShipView(out names, out shipAnchors);
            Transform[] invAnchors;
            Transform barArea;
            Transform m1;
            Transform m2;
            InventoryView inv = MakeInventory(out invAnchors, out barArea, out m1, out m2);
            inv.Bind(run.Moves, balance);
            spawner.Bind(run, inv);
            ship.Show(run.Bays.GetShip(0), margin);

            int slot;
            Assert.IsTrue(run.Moves.Inventory.TryAdd(new Part(PartType.Thruster, 80), out slot));
            inv.Refresh();

            PartView onShip = ship.PartViewAt(0);
            PartView inInv = inv.PartViewAt(slot);
            Assert.IsNotNull(onShip);
            Assert.IsNotNull(inInv);
            Assert.AreEqual(Vector3.one, onShip.transform.localScale);
            Assert.AreEqual(Vector3.one, inInv.transform.localScale);
            Assert.AreEqual(Vector3.zero, onShip.transform.localPosition);
            Assert.AreEqual(Vector3.zero, inInv.transform.localPosition);
            Assert.AreEqual(onShip.barFill.transform.localScale.y, inInv.barFill.transform.localScale.y, 0.0001f);
        }

        [Test]
        public void EmptyShipSlot_ShowsItsFixedName()
        {
            GameObject[] names;
            Transform[] anchors;
            ShipView view = MakeShipView(out names, out anchors);
            for (int i = 0; i < names.Length; i++) Assert.IsTrue(names[i].activeSelf, "before parts, slot " + i);

            spawner.Bind(run, null);
            Ship ship = run.Bays.GetShip(0);
            view.Show(ship, margin);
            for (int i = 0; i < names.Length; i++) Assert.IsFalse(names[i].activeSelf, "covered, slot " + i);

            // The part leaves the ship (no inventory panel shows it here): the slot is empty.
            Assert.IsTrue(run.Moves.Move(PartSlot.OnShip(ship, PartTypes.All[0]), PartSlot.InInventoryAny()).Success);

            Assert.IsNull(view.PartViewAt(0));
            Assert.IsTrue(names[0].activeSelf, "an empty ship slot shows the slot's name");
            Assert.IsFalse(names[1].activeSelf);
        }

        [Test]
        public void DragLiftsThePartAbove_SlotLooksEmpty_AndSnapsBack()
        {
            GameObject[] names;
            Transform[] anchors;
            ShipView view = MakeShipView(out names, out anchors);
            spawner.Bind(run, null);
            view.Show(run.Bays.GetShip(0), margin);

            PartView pv = view.PartViewAt(1);
            Assert.IsNotNull(pv);
            SortingGroup group = pv.GetComponent<SortingGroup>();
            Assert.IsNotNull(group);
            int before = group.sortingOrder;
            Vector3 start = pv.transform.position;

            pv.BeginDrag(start);
            Assert.IsTrue(pv.IsDragging);
            Assert.Greater(group.sortingOrder, before);
            Assert.IsNull(view.PartViewAt(1), "the slot it left looks empty");
            Assert.IsTrue(names[1].activeSelf);
            Assert.IsNull(pv.transform.parent);

            pv.DragTo(start + new Vector3(2f, 1f, 0f));
            Assert.AreEqual(start.x + 2f, pv.transform.position.x, 0.0001f);

            // A redraw during the drag does not put the part back.
            spawner.Reconcile();
            Assert.IsNull(view.PartViewAt(1));
            Assert.IsTrue(pv.IsDragging);

            pv.EndDrag();
            Assert.IsFalse(pv.IsDragging);
            Assert.AreEqual(before, group.sortingOrder);
            Assert.AreSame(pv, view.PartViewAt(1));
            Assert.AreSame(anchors[1], pv.transform.parent);
            Assert.AreEqual(Vector3.zero, pv.transform.localPosition);
            Assert.IsFalse(names[1].activeSelf);
        }

        [Test]
        public void HostDestroyedDuringDrag_EndDragDoesNotThrow_AndHostStaysNull()
        {
            GameObject[] names;
            Transform[] anchors;
            ShipView view = MakeShipView(out names, out anchors);
            spawner.Bind(run, null);
            view.Show(run.Bays.GetShip(0), margin);

            PartView pv = view.PartViewAt(2);
            Assert.IsNotNull(pv);
            pv.BeginDrag(pv.transform.position);
            Assert.IsTrue(pv.IsDragging);

            Object.DestroyImmediate(view.gameObject);
            Assert.IsFalse(PartView.IsAlive(view));

            Assert.DoesNotThrow(() => pv.EndDrag());
            Assert.IsFalse(pv.IsDragging);
            Assert.IsNull(pv.Host);
        }

        [Test]
        public void IsAlive_NullIsNotAlive()
        {
            Assert.IsFalse(PartView.IsAlive(null));
        }

        [Test]
        public void IsAlive_HostThatIsNotAUnityObjectIsAlive()
        {
            Assert.IsTrue(PartView.IsAlive(new PlainHost()));
        }
    }
}
