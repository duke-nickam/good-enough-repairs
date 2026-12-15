using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Play mode cases 2 and 3. Case 2: a part dragged from one docked ship to
    /// another swaps with the part in the target slot, and the credits text does
    /// not change. Case 3: a part dragged into the inventory appears there, and a
    /// buy (buy button, then Confirm in the warning) lowers the credits text by
    /// the price the warning shows. Only the simulated mouse drives the game. The
    /// credits and the price are read from the on-screen text. The scene's first
    /// run uses a fixed seed.
    /// </summary>
    public sealed class PartDragPlayTests : InputTestFixture
    {
        private const float FlightTimeout = 15f;
        private const int SourceBay = 0;
        private const int TargetBay = 1;
        private const int FirstInventorySlot = 0;

        [UnityTest]
        public IEnumerator DragShipToShip_SwapsParts_CreditsUnchanged()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return StartDay(driver);

            int slot = PickSlotWithDifferentConditions(driver);
            PartView a = driver.ShipPart(SourceBay, slot);
            PartView b = driver.ShipPart(TargetBay, slot);
            Assert.IsNotNull(a, "Bay 1 shows no part in slot " + slot + ".");
            Assert.IsNotNull(b, "Bay 2 shows no part in slot " + slot + ".");
            int condA = a.ShownPart.Condition;
            int condB = b.ShownPart.Condition;

            int creditsBefore = ReadCredits();

            bool pickedUp = false;
            yield return driver.Drag(driver.ShipPartScreen(SourceBay, slot),
                driver.ShipPartScreen(TargetBay, slot), 8, delegate { pickedUp = a.IsDragging; });
            Assert.IsTrue(pickedUp, "The part was not picked up by the drag.");
            yield return driver.WaitFrames(3);

            PartView nowSource = driver.ShipPart(SourceBay, slot);
            PartView nowTarget = driver.ShipPart(TargetBay, slot);
            Assert.IsNotNull(nowTarget, "Bay 2's slot is empty after the move.");
            Assert.IsNotNull(nowSource, "Bay 1's slot is empty after the swap.");
            Assert.AreEqual(condA, nowTarget.ShownPart.Condition, "The dragged part is not in the target slot.");
            Assert.AreEqual(condB, nowSource.ShownPart.Condition, "The target's part did not swap to the source slot.");

            Assert.AreEqual(creditsBefore, ReadCredits(), "The credits text changed after a free move.");
        }

        [UnityTest]
        public IEnumerator DragToInventory_AppearsThere()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return StartDay(driver);

            int slot = 0;
            PartView part = driver.ShipPart(SourceBay, slot);
            Assert.IsNotNull(part, "Bay 1 shows no part in slot " + slot + ".");
            int condition = part.ShownPart.Condition;
            Assert.IsNull(driver.InventoryPart(FirstInventorySlot), "The inventory slot is not empty at the start.");

            yield return driver.Drag(driver.ShipPartScreen(SourceBay, slot),
                driver.InventorySlotScreen(FirstInventorySlot), 8, null);

            PartView stored = driver.InventoryPart(FirstInventorySlot);
            Assert.IsNotNull(stored, "The dropped part is not in the inventory slot.");
            Assert.AreEqual(condition, stored.ShownPart.Condition);
        }

        [UnityTest]
        public IEnumerator Buy_Confirm_LowersCreditsByWarningPrice()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return StartDay(driver);

            // Empty a slot by moving its part to the inventory, so the buy button is active.
            int slot = 0;
            yield return driver.Drag(driver.ShipPartScreen(SourceBay, slot),
                driver.InventorySlotScreen(FirstInventorySlot), 8, null);
            Assert.IsNotNull(driver.InventoryPart(FirstInventorySlot), "The part did not reach the inventory.");

            ShipView ship = Station().bay1View;
            yield return driver.WaitUntil(delegate { return ship.IsBuyActive(slot); },
                "the buy button of the emptied slot to be active", 5f);

            int creditsBefore = ReadCredits();

            // Click the buy button: the warning opens.
            SpriteRenderer buy = ship.buyButtons[slot];
            Assert.IsNotNull(buy, "The ship has no buy button for slot " + slot + ".");
            WarningView warning = Object.FindFirstObjectByType<WarningView>();
            Assert.IsNotNull(warning, "The scene has no warning dialog.");
            yield return driver.Click(driver.ScreenOfWorld(buy.bounds.center));
            yield return driver.WaitUntil(delegate { return warning.IsOpen; },
                "the buy warning to open", 5f);
            yield return driver.WaitFrames(2);

            int price;
            Assert.IsTrue(TryParseNumber(TextOf(warning.buyPriceText), out price),
                "The warning shows no readable price.");
            Assert.Greater(price, 0, "The price in the warning is not positive.");

            // Confirm with a click on the dialog's Confirm button.
            Assert.IsNotNull(warning.confirmUiButton, "The warning has no Confirm button.");
            RectTransform rt = (RectTransform)warning.confirmUiButton.transform;
            Vector2 confirm = driver.ScreenOfWorld(rt.TransformPoint(rt.rect.center));
            for (int attempt = 0; attempt < 3 && warning.IsOpen; attempt++)
            {
                yield return driver.Click(confirm);
                yield return driver.WaitFrames(3);
            }
            yield return driver.WaitUntil(delegate { return !warning.IsOpen; },
                "the warning to close after Confirm", 5f);
            yield return driver.WaitFrames(3);

            Assert.IsNotNull(driver.ShipPart(SourceBay, slot), "The bought part is not in the slot.");
            Assert.AreEqual(creditsBefore - price, ReadCredits(),
                "The credits text did not drop by the price shown in the warning (" + price + ").");
        }

        // ---- helpers

        private static IEnumerator StartDay(MainSceneDriver driver)
        {
            for (int attempt = 0; attempt < 3 && driver.DayStartShown; attempt++)
            {
                yield return driver.Click(driver.StartButtonScreen());
                yield return driver.WaitFrames(5);
            }
            yield return driver.WaitUntil(delegate { return !driver.DayStartShown; },
                "the day start screen to close after Start", 5f);
            yield return driver.WaitUntil(delegate { return driver.AllShipsLanded; },
                "all three ships to land", FlightTimeout);
            yield return driver.WaitFrames(3);
        }

        private static int PickSlotWithDifferentConditions(MainSceneDriver driver)
        {
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                PartView a = driver.ShipPart(SourceBay, i);
                PartView b = driver.ShipPart(TargetBay, i);
                if (a == null || b == null || a.ShownPart == null || b.ShownPart == null) continue;
                if (a.ShownPart.Condition != b.ShownPart.Condition) return i;
            }
            return 0;
        }

        private static StationView Station()
        {
            StationView s = Object.FindFirstObjectByType<StationView>();
            Assert.IsNotNull(s, "Main.unity has no StationView.");
            return s;
        }

        private static int ReadCredits()
        {
            CreditsView view = Object.FindFirstObjectByType<CreditsView>();
            Assert.IsNotNull(view, "The scene has no credits counter.");
            int value;
            string text = TextOf(view.creditsText);
            Assert.IsTrue(TryParseNumber(text, out value), "The credits text has no number: \"" + text + "\".");
            return value;
        }

        // The text shown by a text element. Read by reflection, so this test
        // assembly needs no reference to the text package.
        private static string TextOf(TextKeyView view)
        {
            if (view == null) return null;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            System.Type type = view.GetType();
            object mesh = null;
            FieldInfo field = type.GetField("textMesh", flags);
            if (field != null) mesh = field.GetValue(view);
            else
            {
                PropertyInfo prop = type.GetProperty("textMesh", flags);
                if (prop != null) mesh = prop.GetValue(view, null);
            }
            if (mesh == null) return null;
            PropertyInfo text = mesh.GetType().GetProperty("text", flags);
            return text == null ? null : text.GetValue(mesh, null) as string;
        }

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
