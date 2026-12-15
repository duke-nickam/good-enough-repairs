using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Play mode case 1: the day start screen shows, Start closes it, ships fly
    /// in and land, and a landed ship's part can be dragged. Only the simulated
    /// mouse drives the game; the scene's first run uses a fixed seed.
    /// </summary>
    public sealed class DayStartPlayTests : InputTestFixture
    {
        private const float FlightTimeout = 15f;
        private const int EngineSlot = 0;
        private const int FirstInventorySlot = 0;

        [UnityTest]
        public IEnumerator DayStart_Start_ShipsLand_PartCanBeDragged()
        {
            // Set up inside the test, so the fixture's own setup has surely run
            // before the mouse device is added and the scene is loaded.
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();

            // The day start screen is shown first, and no ship has docked yet.
            Assert.IsTrue(driver.DayStartShown, "The day start screen is not shown at the start.");
            Assert.AreEqual(1, driver.DayStartDay);
            Assert.IsFalse(driver.ShipShown(0), "A ship is shown before Start was pressed.");

            // Start closes it (click again if the first click was lost).
            for (int attempt = 0; attempt < 3 && driver.DayStartShown; attempt++)
            {
                yield return driver.Click(driver.StartButtonScreen());
                yield return driver.WaitFrames(5);
            }
            yield return driver.WaitUntil(delegate { return !driver.DayStartShown; },
                "the day start screen to close after Start", 5f);

            // Ships fly in and land.
            yield return driver.WaitUntil(delegate { return driver.ShipShown(0); },
                "the first ship to appear", 5f);
            yield return driver.WaitUntil(delegate { return driver.AllShipsLanded; },
                "all three ships to land", FlightTimeout);
            yield return driver.WaitFrames(3);

            // A part of ship 1 can be picked up and moved.
            PartView part = driver.ShipPart(0, EngineSlot);
            Assert.IsNotNull(part, "Ship 1 shows no part in its engine slot.");
            Assert.IsNotNull(part.ShownPart, "Ship 1's engine part shows no part.");
            int condition = part.ShownPart.Condition;
            Vector2 from = driver.ShipPartScreen(0, EngineSlot);
            Vector3 startWorld = part.transform.position;
            Vector2 to = driver.InventorySlotScreen(FirstInventorySlot);
            Assert.IsNull(driver.InventoryPart(FirstInventorySlot), "The inventory slot is not empty at the start.");

            bool pickedUp = false;
            bool moved = false;
            yield return driver.Drag(from, to, 8, delegate
            {
                pickedUp = part.IsDragging;
                moved = (part.transform.position - startWorld).sqrMagnitude > 0.01f;
            });

            Assert.IsTrue(pickedUp, "The part was not picked up by the drag.");
            Assert.IsTrue(moved, "The part did not follow the mouse.");

            // The drop worked: the part now sits in the inventory slot.
            PartView stored = driver.InventoryPart(FirstInventorySlot);
            Assert.IsNotNull(stored, "The dropped part is not in the inventory slot.");
            Assert.IsNotNull(stored.ShownPart);
            Assert.AreEqual(condition, stored.ShownPart.Condition);
            Assert.IsNull(driver.ShipPart(0, EngineSlot), "The ship's engine slot should be empty after the move.");
        }
    }
}
