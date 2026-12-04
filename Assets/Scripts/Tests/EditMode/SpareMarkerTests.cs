using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    public class SpareMarkerTests
    {
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            root = null;
        }

        private SpriteRenderer NewRenderer(string name, bool enabled)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.enabled = enabled;
            return r;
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
    }
}
