using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Shared helper for Play mode tests of Main.unity. It loads the scene, drives
    /// the game with the Input System's simulated mouse only, and answers "where
    /// is X on screen" and "what is shown now". Tests never touch a view's fields
    /// or the game's commands: every lookup lives here, so a later move of a
    /// control to another kind of UI changes only this file.
    ///
    /// Use it from a test class that inherits InputTestFixture (it queues the
    /// mouse events through that fixture). Create it inside the test body (not in
    /// a UnitySetUp), so the fixture's setup has already run. Every routine that
    /// takes time is an IEnumerator: use it with "yield return".
    /// </summary>
    public sealed class MainSceneDriver
    {
        public const string SceneName = "Main";
        public const float DefaultTimeout = 15f;

        private readonly InputTestFixture input;
        private readonly Mouse mouse;
        private StationView station;

        public MainSceneDriver(InputTestFixture fixture)
        {
            input = fixture;
            mouse = InputSystem.AddDevice<Mouse>();
            mouse.MakeCurrent();
        }

        // ---- scene

        /// <summary>Loads Main.unity and waits until the station has made its run.</summary>
        public IEnumerator OpenMain()
        {
            SceneManager.LoadScene(SceneName);
            yield return null;
            yield return WaitUntil(delegate
            {
                station = UnityEngine.Object.FindFirstObjectByType<StationView>();
                return station != null && station.CurrentRun != null;
            }, "the station to start a run", DefaultTimeout);
            // Let the views and the UI input module settle.
            yield return WaitFrames(5);
            // Make sure the simulated mouse is the pointer the views read.
            mouse.MakeCurrent();
        }

        // ---- waiting

        /// <summary>Waits a number of frames.</summary>
        public IEnumerator WaitFrames(int frames)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        /// <summary>
        /// Waits until the condition is true, one frame at a time. Fails the test
        /// with the description when real time runs past the timeout.
        /// </summary>
        public IEnumerator WaitUntil(Func<bool> condition, string what, float timeoutSeconds)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > timeoutSeconds)
                {
                    Assert.Fail("Timed out after " + timeoutSeconds + " s waiting for " + what + ".");
                }
                yield return null;
            }
        }

        // ---- what is on screen

        /// <summary>True while the day start screen is shown.</summary>
        public bool DayStartShown
        {
            get
            {
                DayStartView v = Station.dayStartView;
                if (v == null || !v.IsOpen) return false;
                return v.panelRoot == null || v.panelRoot.activeInHierarchy;
            }
        }

        /// <summary>The day number the day start screen shows.</summary>
        public int DayStartDay
        {
            get { return Station.dayStartView.ShownDay; }
        }

        /// <summary>True when a bay's ship has landed (shown, not flying).</summary>
        public bool ShipLanded(int bay)
        {
            ShipView v = ShipViewOf(bay);
            return v != null && v.gameObject.activeInHierarchy && v.CurrentShip != null
                && v.FlightState == FlightPhase.Landed && !v.IsFlying && !v.UiHidden;
        }

        /// <summary>True when every bay shows a landed ship.</summary>
        public bool AllShipsLanded
        {
            get
            {
                for (int i = 0; i < GameRules.DockingBays; i++)
                {
                    if (!ShipLanded(i)) return false;
                }
                return true;
            }
        }

        /// <summary>True when a bay's ship view shows any ship.</summary>
        public bool ShipShown(int bay)
        {
            ShipView v = ShipViewOf(bay);
            return v != null && v.gameObject.activeInHierarchy && v.CurrentShip != null;
        }

        /// <summary>The part object on a ship slot (bay 0-2, slot 0-4), or null.</summary>
        public PartView ShipPart(int bay, int slot)
        {
            ShipView v = ShipViewOf(bay);
            return v == null ? null : v.PartViewAt(slot);
        }

        /// <summary>The part object in an inventory slot (0-9), or null.</summary>
        public PartView InventoryPart(int slot)
        {
            return Station.inventoryView == null ? null : Station.inventoryView.PartViewAt(slot);
        }

        /// <summary>Screen position of the day start screen's Start button.</summary>
        public Vector2 StartButtonScreen()
        {
            Button b = Station.dayStartView.startButton;
            Assert.IsNotNull(b, "The day start screen has no Start button.");
            return ScreenOfUi(b);
        }

        /// <summary>Screen position of a ship part slot (bay 0-2, slot 0-4).</summary>
        public Vector2 ShipPartScreen(int bay, int slot)
        {
            ShipView v = ShipViewOf(bay);
            Assert.IsNotNull(v, "Bay " + bay + " has no ship view.");
            SpriteRenderer area = v.slotAreas[slot];
            Assert.IsNotNull(area, "Bay " + bay + " slot " + slot + " has no slot area.");
            return ScreenOfWorld(area.bounds.center);
        }

        /// <summary>Screen position of an inventory slot (0-9).</summary>
        public Vector2 InventorySlotScreen(int slot)
        {
            InventoryView inv = Station.inventoryView;
            Assert.IsNotNull(inv, "The scene has no inventory panel.");
            SpriteRenderer area = inv.slots[slot].area;
            Assert.IsNotNull(area, "Inventory slot " + slot + " has no area.");
            return ScreenOfWorld(area.bounds.center);
        }

        /// <summary>Screen position of a world point, through the main camera.</summary>
        public Vector2 ScreenOfWorld(Vector3 world)
        {
            Camera cam = Camera.main;
            Assert.IsNotNull(cam, "There is no main camera.");
            Vector3 p = cam.WorldToScreenPoint(world);
            return new Vector2(p.x, p.y);
        }

        /// <summary>Screen position of the center of a part object on screen.</summary>
        public Vector2 ScreenOfPart(PartView part)
        {
            return ScreenOfWorld(part.transform.position);
        }

        // ---- the mouse

        /// <summary>Moves the mouse and lets one frame pass.</summary>
        public IEnumerator MoveMouse(Vector2 screen)
        {
            input.Set(mouse.position, screen, queueEventOnly: true);
            yield return null;
        }

        /// <summary>Presses the left button at the current position and lets a frame pass.</summary>
        public IEnumerator PressMouse()
        {
            input.Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
        }

        /// <summary>Releases the left button and lets a frame pass.</summary>
        public IEnumerator ReleaseMouse()
        {
            input.Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
        }

        /// <summary>Moves to a screen position, presses, releases.</summary>
        public IEnumerator Click(Vector2 screen)
        {
            yield return MoveMouse(screen);
            yield return null;
            yield return PressMouse();
            yield return null;
            yield return ReleaseMouse();
            yield return null;
        }

        /// <summary>
        /// Drags from one screen position to another over several frames. midDrag
        /// (optional) runs while the button is still held, after the last move.
        /// </summary>
        public IEnumerator Drag(Vector2 from, Vector2 to, int steps, Action midDrag)
        {
            if (steps < 1) steps = 1;
            yield return MoveMouse(from);
            yield return null;
            yield return PressMouse();
            yield return null;
            for (int i = 1; i <= steps; i++)
            {
                yield return MoveMouse(Vector2.Lerp(from, to, i / (float)steps));
            }
            yield return null;
            if (midDrag != null) midDrag();
            yield return ReleaseMouse();
            yield return WaitFrames(3);
        }

        // ---- internals

        private StationView Station
        {
            get
            {
                if (station == null) station = UnityEngine.Object.FindFirstObjectByType<StationView>();
                Assert.IsNotNull(station, "Main.unity has no StationView.");
                return station;
            }
        }

        private ShipView ShipViewOf(int bay)
        {
            switch (bay)
            {
                case 0: return Station.bay1View;
                case 1: return Station.bay2View;
                case 2: return Station.bay3View;
                default: return null;
            }
        }

        private Vector2 ScreenOfUi(Selectable s)
        {
            RectTransform rt = (RectTransform)s.transform;
            return ScreenOfWorld(rt.TransformPoint(rt.rect.center));
        }
    }
}
