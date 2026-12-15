using System.Collections;
using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Play mode cases 2 and 3. Case 2: a part dragged from one docked ship to
    /// another swaps with the part in the target slot (the parts themselves move,
    /// not just their numbers), and the credits text does not change. Case 3: a
    /// part dragged into the inventory appears there, and a buy (buy button, then
    /// Confirm in the warning) lowers the credits text by the price the warning
    /// shows. Only the simulated mouse drives the game. The test reads, through
    /// MainSceneDriver only: part conditions and ids on ship and inventory slots,
    /// whether a buy button is active, the credits text and the warning's price
    /// text. The scene's first run uses a fixed seed.
    /// </summary>
    public sealed class PartDragPlayTests : InputTestFixture
    {
        private const int SourceBay = 0;
        private const int TargetBay = 1;
        private const int FirstInventorySlot = 0;

        [UnityTest]
        public IEnumerator DragShipToShip_SwapsParts_CreditsUnchanged()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return driver.StartDay();

            // Same slot on both ships (same part type), with different conditions.
            int slot = -1;
            for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
            {
                if (!driver.HasShipPart(SourceBay, i) || !driver.HasShipPart(TargetBay, i)) continue;
                if (driver.ShipPartCondition(SourceBay, i) != driver.ShipPartCondition(TargetBay, i))
                {
                    slot = i;
                    break;
                }
            }
            if (slot < 0)
            {
                Assert.Fail("No slot has parts with different conditions on bay 1 and bay 2, so a swap cannot be told from no move.");
            }

            int condA = driver.ShipPartCondition(SourceBay, slot);
            int condB = driver.ShipPartCondition(TargetBay, slot);
            int idA = driver.ShipPartId(SourceBay, slot);
            int idB = driver.ShipPartId(TargetBay, slot);
            Assert.AreNotEqual(idA, idB, "The two parts are not separate parts.");
            int creditsBefore = driver.CreditsShown;

            yield return driver.DragShipPartToShip(SourceBay, slot, TargetBay, slot);
            Assert.IsTrue(driver.LastDragPickedUp, "The part was not picked up by the drag.");
            yield return driver.WaitFrames(3);

            Assert.IsTrue(driver.HasShipPart(TargetBay, slot), "Bay 2's slot is empty after the move.");
            Assert.IsTrue(driver.HasShipPart(SourceBay, slot), "Bay 1's slot is empty after the swap.");
            Assert.AreEqual(idA, driver.ShipPartId(TargetBay, slot), "The dragged part is not in the target slot.");
            Assert.AreEqual(idB, driver.ShipPartId(SourceBay, slot), "The target's part did not swap to the source slot.");
            Assert.AreEqual(condA, driver.ShipPartCondition(TargetBay, slot), "The dragged part's condition changed.");
            Assert.AreEqual(condB, driver.ShipPartCondition(SourceBay, slot), "The target part's condition changed.");

            Assert.AreEqual(creditsBefore, driver.CreditsShown, "The credits text changed after a free move.");
        }

        [UnityTest]
        public IEnumerator DragToInventory_AppearsThere()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return driver.StartDay();

            int slot = 0;
            Assert.IsTrue(driver.HasShipPart(SourceBay, slot), "Bay 1 shows no part in slot " + slot + ".");
            int condition = driver.ShipPartCondition(SourceBay, slot);
            int id = driver.ShipPartId(SourceBay, slot);
            Assert.IsFalse(driver.HasInventoryPart(FirstInventorySlot), "The inventory slot is not empty at the start.");

            yield return driver.DragShipPartToInventory(SourceBay, slot, FirstInventorySlot);

            Assert.IsTrue(driver.HasInventoryPart(FirstInventorySlot), "The dropped part is not in the inventory slot.");
            Assert.AreEqual(condition, driver.InventoryPartCondition(FirstInventorySlot));
            Assert.AreEqual(id, driver.InventoryPartId(FirstInventorySlot), "A different part is in the inventory slot.");
        }

        [UnityTest]
        public IEnumerator Buy_Confirm_LowersCreditsByWarningPrice()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return driver.StartDay();

            // Empty a slot by moving its part to the inventory, so the buy button is active.
            int slot = 0;
            yield return driver.DragShipPartToInventory(SourceBay, slot, FirstInventorySlot);
            Assert.IsTrue(driver.HasInventoryPart(FirstInventorySlot), "The part did not reach the inventory.");

            yield return driver.WaitUntil(delegate { return driver.BuyActive(SourceBay, slot); },
                "the buy button of the emptied slot to be active", 5f);

            int creditsBefore = driver.CreditsShown;

            // Click the buy button: the warning opens.
            yield return driver.Click(driver.BuyButtonScreen(SourceBay, slot));
            yield return driver.WaitUntil(delegate { return driver.WarningOpen; },
                "the buy warning to open", 5f);
            yield return driver.WaitFrames(2);

            int price = driver.WarningPriceShown;
            Assert.Greater(price, 0, "The price in the warning is not positive.");

            // Confirm with a click on the dialog's Confirm button.
            yield return driver.ConfirmWarning();

            Assert.IsTrue(driver.HasShipPart(SourceBay, slot), "The bought part is not in the slot.");
            Assert.AreEqual(creditsBefore - price, driver.CreditsShown,
                "The credits text did not drop by the price shown in the warning (" + price + ").");
        }
    }
}
