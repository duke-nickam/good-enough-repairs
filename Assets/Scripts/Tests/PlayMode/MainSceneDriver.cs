using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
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
    /// or the game's commands, and never name a view type: every lookup lives
    /// here, so a later move of a control to another kind of UI changes only this
    /// file. The driver hands out numbers, booleans and screen points, not views.
    ///
    /// What it reads: the ship views (ship, parts, buy and release buttons), the
    /// inventory panel, the warning dialog (open, price text, Confirm button), the
    /// credits counter text, the day start screen and the day summary. Text is read
    /// from the TextKeyView's textMesh. Slot and bay numbers are bounds-checked.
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

        // Every ship and part object the driver has seen. An object's id is its
        // place in this list (plus one), so ids are unique and stable while the
        // driver lives.
        private readonly List<object> seenObjects = new List<object>();

        /// <summary>True when the last part drag picked the part up (set while the button was held).</summary>
        public bool LastDragPickedUp { get; private set; }

        /// <summary>True when the last dragged part followed the mouse (moved on screen while held).</summary>
        public bool LastDragFollowedMouse { get; private set; }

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
            // The mouse is added after InputTestFixture.Setup, so make it the current pointer.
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

        // ---- day flow

        /// <summary>Clicks Start once, then waits until the day start screen has closed.</summary>
        public IEnumerator PressStart()
        {
            Assert.IsTrue(DayStartShown, "The day start screen is not shown, so Start cannot be pressed.");
            yield return Click(StartButtonScreen());
            yield return WaitUntil(delegate { return !DayStartShown; },
                "the day start screen to close after Start", 5f);
        }

        /// <summary>Waits until all three ships have landed.</summary>
        public IEnumerator WaitForShipsToLand()
        {
            yield return WaitUntil(delegate { return AllShipsLanded; },
                "all three ships to land", DefaultTimeout);
            yield return WaitFrames(3);
        }

        /// <summary>Presses Start once and waits until all ships have landed.</summary>
        public IEnumerator StartDay()
        {
            yield return PressStart();
            yield return WaitForShipsToLand();
        }

        // ---- what is on screen: day start, summary, credits, warning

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
            get
            {
                Assert.IsNotNull(Station.dayStartView, "The scene has no day start screen.");
                return Station.dayStartView.ShownDay;
            }
        }

        /// <summary>True while the end-of-day summary is open.</summary>
        public bool DaySummaryShown
        {
            get
            {
                Assert.IsNotNull(Station.summaryView, "The scene has no day summary.");
                return Station.summaryView.IsOpen;
            }
        }

        /// <summary>The number in the credits counter's text.</summary>
        public int CreditsShown
        {
            get
            {
                Assert.IsNotNull(Station.creditsView, "The scene has no credits counter.");
                string text = TextOf(Station.creditsView.creditsText);
                int value;
                Assert.IsTrue(TryParseNumber(text, out value), "The credits text has no number: \"" + text + "\".");
                return value;
            }
        }

        /// <summary>True while a warning dialog is open.</summary>
        public bool WarningOpen
        {
            get
            {
                Assert.IsNotNull(Station.warningView, "The scene has no warning dialog.");
                return Station.warningView.IsOpen;
            }
        }

        /// <summary>The price number in the open buy warning's text.</summary>
        public int WarningPriceShown
        {
            get
            {
                Assert.IsNotNull(Station.warningView, "The scene has no warning dialog.");
                string text = TextOf(Station.warningView.buyPriceText);
                int value;
                Assert.IsTrue(TryParseNumber(text, out value), "The warning shows no readable price: \"" + text + "\".");
                return value;
            }
        }

        /// <summary>Screen position of the warning's Confirm button.</summary>
        public Vector2 ConfirmButtonScreen()
        {
            Assert.IsNotNull(Station.warningView, "The scene has no warning dialog.");
            Button b = Station.warningView.confirmUiButton;
            Assert.IsNotNull(b, "The warning has no Confirm button.");
            return ScreenOfUi(b);
        }

        /// <summary>Clicks Confirm once, then waits until the warning has closed.</summary>
        public IEnumerator ConfirmWarning()
        {
            Assert.IsTrue(WarningOpen, "No warning is open, so there is nothing to confirm.");
            yield return Click(ConfirmButtonScreen());
            yield return WaitUntil(delegate { return !WarningOpen; },
                "the warning to close after Confirm", 5f);
            yield return WaitFrames(3);
        }

        /// <summary>Screen position of the day start screen's Start button.</summary>
        public Vector2 StartButtonScreen()
        {
            Assert.IsNotNull(Station.dayStartView, "The scene has no day start screen.");
            Button b = Station.dayStartView.startButton;
            Assert.IsNotNull(b, "The day start screen has no Start button.");
            return ScreenOfUi(b);
        }

        // ---- what is on screen: ships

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

        /// <summary>True when any bay shows a ship.</summary>
        public bool AnyShipShown
        {
            get
            {
                for (int i = 0; i < GameRules.DockingBays; i++)
                {
                    if (ShipShown(i)) return true;
                }
                return false;
            }
        }

        /// <summary>True while a bay's ship flies in or out.</summary>
        public bool ShipFlying(int bay)
        {
            ShipView v = RequireShipView(bay);
            return v.IsFlying;
        }

        /// <summary>
        /// An id of the ship in a bay (0 for none). Two calls give the same id
        /// while it is the same ship, and two ships never share an id. It is not
        /// a game number.
        /// </summary>
        public int ShipId(int bay)
        {
            ShipView v = RequireShipView(bay);
            return v.CurrentShip == null ? 0 : IdOf(v.CurrentShip);
        }

        /// <summary>The payment number shown on the ship in a bay (read from its payment text).</summary>
        public int ShipPayment(int bay)
        {
            ShipView v = RequireShipView(bay);
            Assert.IsNotNull(v.CurrentShip, "Bay " + bay + " shows no ship.");
            string text = TextOf(v.paymentText);
            int value;
            Assert.IsTrue(TryParseNumber(text, out value),
                "Bay " + bay + " shows no readable payment: \"" + text + "\".");
            return value;
        }

        /// <summary>
        /// True when a bay's ship passes as shown: every slot holds a part and no
        /// buy button is active (ShipView.IsBuyActive, which sets the button color).
        /// </summary>
        public bool ShipPasses(int bay)
        {
            ShipView v = RequireShipView(bay);
            Assert.IsNotNull(v.CurrentShip, "Bay " + bay + " shows no ship.");
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                PartView p = ShipPartView(bay, i);
                if (p == null || p.ShownPart == null) return false;
                if (BuyActive(bay, i)) return false;
            }
            return true;
        }

        // ---- what is on screen: parts

        /// <summary>True when a ship slot (bay 0-2, slot 0-4) holds a part object.</summary>
        public bool HasShipPart(int bay, int slot)
        {
            return ShipPartView(bay, slot) != null;
        }

        /// <summary>Condition (0-100) of the part on a ship slot. Fails when the slot is empty.</summary>
        public int ShipPartCondition(int bay, int slot)
        {
            PartView p = ShipPartView(bay, slot);
            Assert.IsNotNull(p, "Bay " + bay + " shows no part in slot " + slot + ".");
            Assert.IsNotNull(p.ShownPart, "Bay " + bay + " slot " + slot + " shows an empty part.");
            return p.ShownPart.Condition;
        }

        /// <summary>
        /// An id of the part on a ship slot. The same part keeps its id when it
        /// moves to another slot, and two parts never share an id. Fails when the
        /// slot is empty.
        /// </summary>
        public int ShipPartId(int bay, int slot)
        {
            PartView p = ShipPartView(bay, slot);
            Assert.IsNotNull(p, "Bay " + bay + " shows no part in slot " + slot + ".");
            Assert.IsNotNull(p.ShownPart, "Bay " + bay + " slot " + slot + " shows an empty part.");
            return IdOf(p.ShownPart);
        }

        /// <summary>True when an inventory slot (0-9) holds a part object.</summary>
        public bool HasInventoryPart(int slot)
        {
            return InventoryPartView(slot) != null;
        }

        /// <summary>Condition (0-100) of the part in an inventory slot. Fails when it is empty.</summary>
        public int InventoryPartCondition(int slot)
        {
            PartView p = InventoryPartView(slot);
            Assert.IsNotNull(p, "Inventory slot " + slot + " shows no part.");
            Assert.IsNotNull(p.ShownPart, "Inventory slot " + slot + " shows an empty part.");
            return p.ShownPart.Condition;
        }

        /// <summary>The id of the part in an inventory slot (see ShipPartId).</summary>
        public int InventoryPartId(int slot)
        {
            PartView p = InventoryPartView(slot);
            Assert.IsNotNull(p, "Inventory slot " + slot + " shows no part.");
            Assert.IsNotNull(p.ShownPart, "Inventory slot " + slot + " shows an empty part.");
            return IdOf(p.ShownPart);
        }

        /// <summary>True when the buy button of a slot is active.</summary>
        public bool BuyActive(int bay, int slot)
        {
            ShipView v = RequireShipView(bay);
            CheckSlot(slot);
            return v.IsBuyActive(slot);
        }

        // ---- screen positions

        /// <summary>Screen position of a ship part slot (bay 0-2, slot 0-4).</summary>
        public Vector2 ShipPartScreen(int bay, int slot)
        {
            ShipView v = RequireShipView(bay);
            CheckSlot(slot);
            SpriteRenderer area = v.slotAreas[slot];
            Assert.IsNotNull(area, "Bay " + bay + " slot " + slot + " has no slot area.");
            return ScreenOfWorld(area.bounds.center);
        }

        /// <summary>Screen position of a slot's buy button.</summary>
        public Vector2 BuyButtonScreen(int bay, int slot)
        {
            ShipView v = RequireShipView(bay);
            CheckSlot(slot);
            SpriteRenderer b = v.buyButtons[slot];
            Assert.IsNotNull(b, "Bay " + bay + " has no buy button for slot " + slot + ".");
            return ScreenOfWorld(b.bounds.center);
        }

        /// <summary>Screen position of a bay's release button.</summary>
        public Vector2 ReleaseButtonScreen(int bay)
        {
            ShipView v = RequireShipView(bay);
            Assert.IsNotNull(v.releaseButton, "Bay " + bay + " has no release button.");
            return ScreenOfWorld(v.releaseButton.bounds.center);
        }

        /// <summary>Screen position of an inventory slot (0-9).</summary>
        public Vector2 InventorySlotScreen(int slot)
        {
            CheckInventorySlot(slot);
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

        /// <summary>
        /// Moves to a screen position, presses, releases. The extra frames after the
        /// move are required: the mouse is added after InputTestFixture.Setup, so the
        /// UI input module only sees its position one or two frames after the move,
        /// and a press sent at once would hit the old position and be lost.
        /// </summary>
        public IEnumerator Click(Vector2 screen)
        {
            yield return MoveMouse(screen);
            yield return WaitFrames(2);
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
            yield return WaitFrames(2);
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

        /// <summary>
        /// Drags the part on a ship slot to another ship's slot. Sets LastDragPickedUp
        /// and LastDragFollowedMouse. Fails when the source slot is empty.
        /// </summary>
        public IEnumerator DragShipPartToShip(int bay, int slot, int toBay, int toSlot)
        {
            PartView part = ShipPartView(bay, slot);
            Assert.IsNotNull(part, "Bay " + bay + " shows no part in slot " + slot + ".");
            yield return DragPart(part, ShipPartScreen(bay, slot), ShipPartScreen(toBay, toSlot));
        }

        /// <summary>
        /// Drags the part on a ship slot into an inventory slot. Sets LastDragPickedUp
        /// and LastDragFollowedMouse. Fails when the source slot is empty.
        /// </summary>
        public IEnumerator DragShipPartToInventory(int bay, int slot, int inventorySlot)
        {
            PartView part = ShipPartView(bay, slot);
            Assert.IsNotNull(part, "Bay " + bay + " shows no part in slot " + slot + ".");
            yield return DragPart(part, ShipPartScreen(bay, slot), InventorySlotScreen(inventorySlot));
        }

        // ---- internals

        // The id of an object: its place in the list of objects seen so far (plus
        // one, so 0 stays free for "none"). Added on first sight, compared by reference.
        private int IdOf(object o)
        {
            for (int i = 0; i < seenObjects.Count; i++)
            {
                if (ReferenceEquals(seenObjects[i], o)) return i + 1;
            }
            seenObjects.Add(o);
            return seenObjects.Count;
        }

        private IEnumerator DragPart(PartView part, Vector2 from, Vector2 to)
        {
            Vector3 startWorld = part.transform.position;
            LastDragPickedUp = false;
            LastDragFollowedMouse = false;
            yield return Drag(from, to, 8, delegate
            {
                // A dragged part lets go of its slot, so it is held here, not looked up.
                LastDragPickedUp = part.IsDragging;
                LastDragFollowedMouse = (part.transform.position - startWorld).sqrMagnitude > 0.01f;
            });
        }

        private StationView Station
        {
            get
            {
                if (station == null) station = UnityEngine.Object.FindFirstObjectByType<StationView>();
                Assert.IsNotNull(station, "Main.unity has no StationView.");
                return station;
            }
        }

        private static void CheckBay(int bay)
        {
            Assert.IsTrue(bay >= 0 && bay < GameRules.DockingBays,
                "Bay " + bay + " is out of range (0-" + (GameRules.DockingBays - 1) + ").");
        }

        private static void CheckSlot(int slot)
        {
            Assert.IsTrue(slot >= 0 && slot < GameRules.PartSlotsPerShip,
                "Ship slot " + slot + " is out of range (0-" + (GameRules.PartSlotsPerShip - 1) + ").");
        }

        private static void CheckInventorySlot(int slot)
        {
            Assert.IsTrue(slot >= 0 && slot < GameRules.InventorySlots,
                "Inventory slot " + slot + " is out of range (0-" + (GameRules.InventorySlots - 1) + ").");
        }

        private ShipView ShipViewOf(int bay)
        {
            CheckBay(bay);
            switch (bay)
            {
                case 0: return Station.bay1View;
                case 1: return Station.bay2View;
                default: return Station.bay3View;
            }
        }

        private ShipView RequireShipView(int bay)
        {
            ShipView v = ShipViewOf(bay);
            Assert.IsNotNull(v, "Bay " + bay + " has no ship view.");
            return v;
        }

        private PartView ShipPartView(int bay, int slot)
        {
            CheckSlot(slot);
            ShipView v = ShipViewOf(bay);
            return v == null ? null : v.PartViewAt(slot);
        }

        private PartView InventoryPartView(int slot)
        {
            CheckInventorySlot(slot);
            return Station.inventoryView == null ? null : Station.inventoryView.PartViewAt(slot);
        }

        private Vector2 ScreenOfUi(Selectable s)
        {
            RectTransform rt = (RectTransform)s.transform;
            return ScreenOfWorld(rt.TransformPoint(rt.rect.center));
        }

        private static string TextOf(TextKeyView view)
        {
            if (view == null || view.textMesh == null) return null;
            return view.textMesh.text;
        }

        /// <summary>
        /// Reads a whole number from shown text. The number it reads must be the
        /// first number in the text: any other number before it is not skipped.
        /// A minus sign and thousands separators (space, comma, dot) are accepted.
        /// </summary>
        private static bool TryParseNumber(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text)) return false;
            Match m = Regex.Match(text, @"-?\d+(?:[ ,.]\d{3})*");
            if (!m.Success) return false;
            string digits = Regex.Replace(m.Value, @"[^\d]", "");
            if (!int.TryParse(digits, out value)) return false;
            if (m.Value.StartsWith("-")) value = -value;
            return true;
        }
    }
}
