using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Play mode cases 4 and 5: releasing a ship that meets its required level
    /// pays its payment and the ship flies off; releasing every ship ends the
    /// day and opens the day summary. Only the simulated mouse acts on the game.
    /// The tests only read the screen (positions, credits text, what is shown).
    /// The scene's first run uses a fixed seed.
    /// </summary>
    public sealed class ReleasePlayTests : InputTestFixture
    {
        private const float FlightTimeout = 15f;
        private const float DayTimeout = 240f;

        // ---- case 4

        [UnityTest]
        public IEnumerator Release_PassingShip_PaysAndShipLeaves()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return StartDay(driver);

            StationView station = Object.FindFirstObjectByType<StationView>();
            CreditsView credits = Object.FindFirstObjectByType<CreditsView>();
            WarningView warning = Object.FindFirstObjectByType<WarningView>();
            Assert.IsNotNull(station, "No StationView in Main.unity.");
            Assert.IsNotNull(credits, "No CreditsView in Main.unity.");
            Assert.IsNotNull(warning, "No WarningView in Main.unity.");

            ShipView view = station.bay1View;
            Ship ship = view.CurrentShip;
            Assert.IsNotNull(ship, "Bay 1 shows no ship.");

            // Make the ship pass first, with the mouse: buy every slot that is
            // empty or too weak (the buy button is active only for those).
            for (int slot = 0; slot < GameRules.PartSlotsPerShip; slot++)
            {
                if (!view.IsBuyActive(slot)) continue;
                int tries = 0;
                while (!warning.IsOpen && tries < 3)
                {
                    yield return driver.Click(driver.ScreenOfWorld(view.buyButtons[slot].bounds.center));
                    yield return driver.WaitFrames(3);
                    tries++;
                }
                Assert.IsTrue(warning.IsOpen, "The buy warning did not open for slot " + slot + ".");
                yield return ClickConfirm(driver, warning);
                yield return driver.WaitUntil(delegate { return !warning.IsOpen && !view.IsBuyActive(slot); },
                    "slot " + slot + " to be bought", 5f);
            }
            yield return driver.WaitFrames(3);

            int before = credits.ShownCredits;
            int payment = ship.Payment;

            // Release it. A passing ship needs no warning.
            int clicks = 0;
            while (view.CurrentShip == ship && !view.IsFlying && clicks < 3)
            {
                yield return driver.Click(driver.ScreenOfWorld(view.releaseButton.bounds.center));
                yield return driver.WaitFrames(3);
                clicks++;
            }
            Assert.IsFalse(warning.IsOpen, "A warning opened for a ship that meets its required level.");

            yield return driver.WaitUntil(delegate { return credits.ShownCredits != before; },
                "the credits to change after the release", 5f);
            Assert.AreEqual(before + payment, credits.ShownCredits, "The credits did not rise by the payment.");

            // The ship flies off and leaves the bay.
            Assert.IsTrue(view.IsFlying || view.CurrentShip != ship, "The released ship is not flying off.");
            yield return driver.WaitUntil(delegate { return view.CurrentShip != ship; },
                "the released ship to leave its bay", FlightTimeout);
        }

        // ---- case 5

        [UnityTest]
        public IEnumerator Release_EveryShip_DaySummaryOpens()
        {
            MainSceneDriver driver = new MainSceneDriver(this);
            yield return driver.OpenMain();
            yield return StartDay(driver);

            DaySummaryView summary = Object.FindFirstObjectByType<DaySummaryView>(FindObjectsInactive.Include);
            WarningView warning = Object.FindFirstObjectByType<WarningView>();
            StationView station = Object.FindFirstObjectByType<StationView>();
            Assert.IsNotNull(summary, "No DaySummaryView in Main.unity.");
            Assert.IsNotNull(warning, "No WarningView in Main.unity.");
            ShipView[] bays = new ShipView[] { station.bay1View, station.bay2View, station.bay3View };
            Assert.IsFalse(summary.IsOpen, "The day summary is open before any ship was released.");

            float start = Time.realtimeSinceStartup;
            while (!summary.IsOpen)
            {
                if (Time.realtimeSinceStartup - start > DayTimeout)
                {
                    Assert.Fail("The day summary did not open within " + DayTimeout + " s.");
                }

                if (warning.IsOpen)
                {
                    yield return ClickConfirm(driver, warning);
                }

                for (int bay = 0; bay < bays.Length && !summary.IsOpen; bay++)
                {
                    if (!driver.ShipLanded(bay)) continue;
                    yield return driver.Click(driver.ScreenOfWorld(bays[bay].releaseButton.bounds.center));
                    yield return driver.WaitFrames(3);
                    if (warning.IsOpen) yield return ClickConfirm(driver, warning);
                    yield return driver.WaitFrames(2);
                }
                yield return driver.WaitFrames(5);
            }

            Assert.IsTrue(summary.IsOpen, "The day summary is not shown after the last ship left.");
            for (int bay = 0; bay < bays.Length; bay++)
            {
                Assert.IsFalse(driver.ShipLanded(bay), "Bay " + (bay + 1) + " still shows a landed ship.");
            }
        }

        // ---- helpers

        // Closes the day start screen with the mouse and waits for all ships to land.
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

        // Clicks the warning's Confirm button with the mouse.
        private static IEnumerator ClickConfirm(MainSceneDriver driver, WarningView warning)
        {
            Button b = warning.confirmUiButton;
            Assert.IsNotNull(b, "The warning has no Confirm button.");
            RectTransform rt = (RectTransform)b.transform;
            Vector2 screen = driver.ScreenOfWorld(rt.TransformPoint(rt.rect.center));
            int tries = 0;
            while (warning.IsOpen && tries < 3)
            {
                yield return driver.Click(screen);
                yield return driver.WaitFrames(3);
                tries++;
            }
            Assert.IsFalse(warning.IsOpen, "The warning did not close after Confirm was clicked.");
        }
    }
}
