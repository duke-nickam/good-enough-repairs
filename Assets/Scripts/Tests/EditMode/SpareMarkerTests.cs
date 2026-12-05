using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    public class SpareMarkerTests
    {
        private const float Tolerance = 0.001f;
        private const int TextureSide = 4;

        // Sorting orders from ship_in_bay.spec.json and inventory_panel.spec.json:
        // slot area 1, bar fill 3, labels 6 (ship view labels go up to 7).
        private const int SlotAreaOrder = 1;
        private const int BarFillOrder = 3;
        private const int LabelOrder = 6;

        private GameObject root;
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            root = null;
            for (int i = 0; i < made.Count; i++)
            {
                if (made[i] != null) Object.DestroyImmediate(made[i]);
            }
            made.Clear();
        }

        private SpriteRenderer NewRenderer(string name, bool enabled)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.enabled = enabled;
            return r;
        }

        private Sprite NewSprite()
        {
            Texture2D tex = new Texture2D(TextureSide, TextureSide);
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, TextureSide, TextureSide),
                new Vector2(0.5f, 0.5f), TextureSide);
            made.Add(tex);
            made.Add(sprite);
            return sprite;
        }

        private static void CallAwake(MonoBehaviour component)
        {
            MethodInfo awake = component.GetType().GetMethod(
                "Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(awake, "Awake not found");
            awake.Invoke(component, null);
        }

        private ShipView NewShipView()
        {
            root = new GameObject("ShipViewTest");
            ShipView view = root.AddComponent<ShipView>();
            view.spareMarkers = new SpriteRenderer[GameRules.PartSlotsPerShip];
            for (int i = 0; i < view.spareMarkers.Length; i++)
            {
                view.spareMarkers[i] = NewRenderer("Marker" + i, true);
            }
            return view;
        }

        private InventoryView NewInventoryView()
        {
            root = new GameObject("InventoryViewTest");
            InventoryView view = root.AddComponent<InventoryView>();
            view.slots = new InventorySlotRefs[GameRules.InventorySlots];
            for (int i = 0; i < view.slots.Length; i++)
            {
                view.slots[i] = new InventorySlotRefs();
                view.slots[i].spareMarker = NewRenderer("Spare" + i, true);
            }
            return view;
        }

        private static void AssertFrameMatches(SpriteRenderer marker, SpriteRenderer slot)
        {
            Bounds m = marker.bounds;
            Bounds s = slot.bounds;
            Assert.AreEqual(s.size.x, m.size.x, Tolerance, "width");
            Assert.AreEqual(s.size.y, m.size.y, Tolerance, "height");
            Assert.AreEqual(s.center.x, m.center.x, Tolerance, "center x");
            Assert.AreEqual(s.center.y, m.center.y, Tolerance, "center y");
            AssertOrder(marker, slot);
        }

        // The marker draws above the slot area and below the bar fill and the label.
        private static void AssertOrder(SpriteRenderer marker, SpriteRenderer slot)
        {
            Assert.AreEqual(slot.sortingLayerID, marker.sortingLayerID, "sorting layer");
            Assert.Greater(marker.sortingOrder, slot.sortingOrder, "above the slot area");
            Assert.AreEqual(slot.sortingOrder + 1, marker.sortingOrder, "just above the slot area");
            Assert.Less(marker.sortingOrder, BarFillOrder, "below the bar fill");
            Assert.Less(marker.sortingOrder, LabelOrder, "below the label");
        }

        [Test]
        public void ShipView_AwakeHidesEverySpareMarker()
        {
            ShipView view = NewShipView();
            CallAwake(view);
            for (int i = 0; i < view.spareMarkers.Length; i++)
            {
                Assert.IsFalse(view.spareMarkers[i].enabled, "marker " + i);
            }
        }

        [Test]
        public void ShipView_SampleSubjectShowsOnlyTheEngineMarker()
        {
            ShipView view = NewShipView();
            CallAwake(view);
            view.ApplySampleMarker(true);
            int engine = System.Array.IndexOf(PartTypes.All, PartType.Engine);
            for (int i = 0; i < view.spareMarkers.Length; i++)
            {
                Assert.AreEqual(i == engine, view.spareMarkers[i].enabled, "marker " + i);
            }
        }

        [Test]
        public void ShipView_SampleNotSubjectShowsNoMarker()
        {
            ShipView view = NewShipView();
            view.ApplySampleMarker(false);
            for (int i = 0; i < view.spareMarkers.Length; i++)
            {
                Assert.IsFalse(view.spareMarkers[i].enabled, "marker " + i);
            }
        }

        [Test]
        public void ShipView_MarkerFrameMatchesExactlyOneSlot()
        {
            ShipView view = NewShipView();
            view.slotAreas = new SpriteRenderer[GameRules.PartSlotsPerShip];
            for (int i = 0; i < view.slotAreas.Length; i++)
            {
                SpriteRenderer area = NewRenderer("Slot" + i, true);
                area.sprite = NewSprite();
                area.transform.position = new Vector3(i * 3f, i * 2f, 0f);
                area.transform.localScale = new Vector3(2f, 1f, 1f);
                area.sortingOrder = SlotAreaOrder;
                view.slotAreas[i] = area;
            }
            for (int i = 0; i < view.spareMarkers.Length; i++)
            {
                view.spareMarkers[i].sprite = NewSprite();
                view.spareMarkers[i].transform.localScale = new Vector3(4f, 4f, 1f);
                view.spareMarkers[i].sortingOrder = 0;
            }

            int engine = System.Array.IndexOf(PartTypes.All, PartType.Engine);
            view.MarkSpare(PartType.Engine);
            AssertFrameMatches(view.spareMarkers[engine], view.slotAreas[engine]);

            int thruster = System.Array.IndexOf(PartTypes.All, PartType.Thruster);
            view.MarkSpare(PartType.Thruster);
            Assert.IsFalse(view.spareMarkers[engine].enabled);
            Assert.IsTrue(view.spareMarkers[thruster].enabled);
            AssertFrameMatches(view.spareMarkers[thruster], view.slotAreas[thruster]);
        }

        [Test]
        public void ShipView_MarkerOrderIsAboveSlotAreaAndBelowFillAndLabel()
        {
            ShipView view = NewShipView();
            view.slotAreas = new SpriteRenderer[GameRules.PartSlotsPerShip];
            for (int i = 0; i < view.slotAreas.Length; i++)
            {
                SpriteRenderer area = NewRenderer("Slot" + i, true);
                area.sprite = NewSprite();
                area.sortingOrder = SlotAreaOrder;
                view.slotAreas[i] = area;
                view.spareMarkers[i].sprite = NewSprite();
                view.spareMarkers[i].sortingOrder = 0;
            }

            view.MarkSpare(PartType.HullPlate);
            int hull = System.Array.IndexOf(PartTypes.All, PartType.HullPlate);
            AssertOrder(view.spareMarkers[hull], view.slotAreas[hull]);
        }

        [Test]
        public void InventoryView_StartsWithAllTenMarkersHidden()
        {
            InventoryView view = NewInventoryView();
            CallAwake(view);
            Assert.AreEqual(10, view.slots.Length);
            for (int i = 0; i < view.slots.Length; i++)
            {
                Assert.IsFalse(view.slots[i].spareMarker.enabled, "marker " + i);
            }
        }

        [Test]
        public void InventoryView_OnlyTheMarkedSlotShowsItsMarker()
        {
            InventoryView view = NewInventoryView();
            CallAwake(view);
            view.MarkSpare(3);
            for (int i = 0; i < view.slots.Length; i++)
            {
                Assert.AreEqual(i == 3, view.slots[i].spareMarker.enabled, "marker " + i);
            }

            view.MarkSpare(6);
            for (int i = 0; i < view.slots.Length; i++)
            {
                Assert.AreEqual(i == 6, view.slots[i].spareMarker.enabled, "marker " + i);
            }

            view.ClearSpareMark();
            for (int i = 0; i < view.slots.Length; i++)
            {
                Assert.IsFalse(view.slots[i].spareMarker.enabled, "marker " + i);
            }
        }

        [Test]
        public void InventoryView_RefreshHidesMarkersThatWereLeftOn()
        {
            InventoryView view = NewInventoryView();
            view.Refresh();
            for (int i = 0; i < view.slots.Length; i++)
            {
                Assert.IsFalse(view.slots[i].spareMarker.enabled, "marker " + i);
            }
        }

        [Test]
        public void InventoryView_MarkerFrameMatchesExactlyOneSlot()
        {
            InventoryView view = NewInventoryView();
            for (int i = 0; i < view.slots.Length; i++)
            {
                SpriteRenderer area = NewRenderer("Area" + i, true);
                area.sprite = NewSprite();
                area.transform.position = new Vector3(i * 2f, -i, 0f);
                area.transform.localScale = new Vector3(1.5f, 0.5f, 1f);
                area.sortingOrder = SlotAreaOrder;
                view.slots[i].area = area;
                view.slots[i].spareMarker.sprite = NewSprite();
                view.slots[i].spareMarker.transform.localScale = new Vector3(3f, 3f, 1f);
                view.slots[i].spareMarker.sortingOrder = -1;
            }

            view.MarkSpare(4);
            Assert.IsTrue(view.slots[4].spareMarker.enabled);
            AssertFrameMatches(view.slots[4].spareMarker, view.slots[4].area);
        }
    }
}
