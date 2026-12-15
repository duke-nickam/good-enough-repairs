using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Play mode cases 4 and 5: releasing a ship that meets its required level
    /// pays its payment and the ship flies off; releasing every ship ends the
    /// day and opens the day summary. Only the simulated mouse acts on the game.
    /// The tests read, through MainSceneDriver only: whether a ship passes, its
    /// payment, whether it is flying or gone, which bays show a ship, whether a
    /// warning or the day summary is open, and the credits text. The scene's first
    /// run uses a fixed seed.
    /// </summary>
    public sealed class ReleasePlayTests : InputTestFixture
    {
        private const float FlightTimeout = 15f;
        private const float DayTimeout = 240f;
        private const int Bay = 0;

        // ---- case 4

        [UnityTest]
        public IEnumerator Release_PassingShip_PaysAndShipLeaves()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return driver.StartDay();

            Assert.IsTrue(driver.ShipShown(Bay), "Bay 1 shows no ship.");
            int shipId = driver.ShipId(Bay);

            // Make the ship pass first, with the mouse: buy every slot that is
            // empty or too weak (the buy button is active only for those).
            for (int slot = 0; slot < GameRules.PartSlotsPerShip; slot++)
            {
                if (!driver.BuyActive(Bay, slot)) continue;
                int s = slot;
                yield return driver.Click(driver.BuyButtonScreen(Bay, slot));
                yield return driver.WaitUntil(delegate { return driver.WarningOpen; },
                    "the buy warning to open for slot " + slot, 5f);
                yield return driver.ConfirmWarning();
                yield return driver.WaitUntil(delegate { return !driver.BuyActive(Bay, s); },
                    "slot " + slot + " to be bought", 5f);
            }
            yield return driver.WaitFrames(3);

            Assert.IsTrue(driver.ShipPasses(Bay), "The ship does not pass before it is released.");

            int before = driver.CreditsShown;
            int payment = driver.ShipPayment(Bay);

            // Release it. A passing ship needs no warning.
            yield return driver.Click(driver.ReleaseButtonScreen(Bay));
            yield return driver.WaitFrames(3);
            Assert.IsFalse(driver.WarningOpen, "A warning opened for a ship that meets its required level.");

            yield return driver.WaitUntil(delegate { return driver.CreditsShown != before; },
                "the credits to change after the release", 5f);
            Assert.AreEqual(before + payment, driver.CreditsShown, "The credits did not rise by the payment.");

            // The ship flies off and leaves the bay.
            Assert.IsTrue(driver.ShipFlying(Bay) || driver.ShipId(Bay) != shipId,
                "The released ship is not flying off.");
            yield return driver.WaitUntil(delegate { return driver.ShipId(Bay) != shipId; },
                "the released ship to leave its bay", FlightTimeout);
        }

        // ---- case 5

        [UnityTest]
        public IEnumerator Release_EveryShip_DaySummaryOpens()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return driver.StartDay();

            Assert.IsFalse(driver.DaySummaryShown, "The day summary is open before any ship was released.");

            // Release every landed ship (confirming any warning) until no bay shows a ship.
            float start = Time.realtimeSinceStartup;
            while (driver.AnyShipShown)
            {
                if (Time.realtimeSinceStartup - start > DayTimeout)
                {
                    Assert.Fail("The last ship did not leave within " + DayTimeout + " s.");
                }

                if (driver.WarningOpen) yield return driver.ConfirmWarning();

                for (int bay = 0; bay < GameRules.DockingBays; bay++)
                {
                    if (!driver.ShipLanded(bay)) continue;
                    yield return driver.Click(driver.ReleaseButtonScreen(bay));
                    yield return driver.WaitFrames(3);
                    if (driver.WarningOpen) yield return driver.ConfirmWarning();
                    yield return driver.WaitFrames(2);
                }
                yield return driver.WaitFrames(5);
            }

            // No bay shows a ship any more: the day is over and the summary is still open.
            Assert.IsTrue(driver.DaySummaryShown, "The day summary is not shown after the last ship left.");
        }
    }
}
