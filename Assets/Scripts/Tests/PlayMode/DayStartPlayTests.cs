using System.Collections;
using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Play mode case 1: the day start screen shows, Start closes it, ships fly
    /// in and land, and a landed ship's part can be dragged. Only the simulated
    /// mouse drives the game. The test reads, through MainSceneDriver only: whether
    /// the day start screen is shown and its day number, which bays show a ship,
    /// whether the dragged part was picked up and followed the mouse, and the
    /// condition of the part on a ship slot and in an inventory slot. The
    /// scene's first run uses a fixed seed.
    /// </summary>
    public sealed class DayStartPlayTests : InputTestFixture
    {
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

            // Start is clicked once and closes the screen.
            yield return driver.PressStart();

            // Ships fly in and land.
            yield return driver.WaitUntil(delegate { return driver.ShipShown(0); },
                "the first ship to appear", 5f);
            yield return driver.WaitForShipsToLand();

            // A part of ship 1 can be picked up and moved.
            Assert.IsTrue(driver.HasShipPart(0, EngineSlot), "Ship 1 shows no part in its engine slot.");
            int condition = driver.ShipPartCondition(0, EngineSlot);
            Assert.IsFalse(driver.HasInventoryPart(FirstInventorySlot), "The inventory slot is not empty at the start.");

            yield return driver.DragShipPartToInventory(0, EngineSlot, FirstInventorySlot);

            Assert.IsTrue(driver.LastDragPickedUp, "The part was not picked up by the drag.");
            Assert.IsTrue(driver.LastDragFollowedMouse, "The part did not follow the mouse.");

            // The drop worked: the part now sits in the inventory slot.
            Assert.IsTrue(driver.HasInventoryPart(FirstInventorySlot), "The dropped part is not in the inventory slot.");
            Assert.AreEqual(condition, driver.InventoryPartCondition(FirstInventorySlot));
            Assert.IsFalse(driver.HasShipPart(0, EngineSlot), "The ship's engine slot should be empty after the move.");
        }
    }
}
