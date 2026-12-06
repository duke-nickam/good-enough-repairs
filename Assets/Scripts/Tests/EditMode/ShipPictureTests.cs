using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    public class ShipPictureTests
    {
        private GameObject root;
        private ShipView view;
        private SpriteRenderer fighter;
        private SpriteRenderer freighter;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("TestShipView");
            view = root.AddComponent<ShipView>();

            GameObject f = new GameObject("FighterPicture");
            f.transform.SetParent(root.transform, false);
            fighter = f.AddComponent<SpriteRenderer>();

            GameObject g = new GameObject("FreighterPicture");
            g.transform.SetParent(root.transform, false);
            freighter = g.AddComponent<SpriteRenderer>();

            view.fighterPicture = fighter;
            view.freighterPicture = freighter;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        // Docks ships of fixed seeds until one of the wanted type is found.
        private static Ship FindShip(ShipType type)
        {
            string path = Path.Combine(Application.dataPath, "GameData/balance.json");
            Assert.IsTrue(File.Exists(path), "balance.json must exist");
            string error;
            BalanceData balance = BalanceLoader.Parse(File.ReadAllText(path), out error);
            Assert.IsNotNull(balance, "balance.json must parse: " + error);
            // No data asset given: this returns empty content, enough to create a run.
            ContentData content = ContentLoader.Load();

            for (int seed = 1; seed <= 200; seed++)
            {
                Run run = RunFactory.Create(balance, content, seed);
                RunResult started = run.StartDay();
                if (!started.Success) continue;
                for (int i = 0; i < run.Bays.BayCount; i++)
                {
                    Ship ship = run.Bays.GetShip(i);
                    if (ship != null && ship.Type == type) return ship;
                }
            }
            Assert.Fail("No ship of type " + type + " found in 200 seeds");
            return null;
        }

        [Test]
        public void Fighter_ShowsOnlyTheFighterPicture()
        {
            view.Show(FindShip(ShipType.Fighter), 10);

            Assert.IsTrue(fighter.enabled);
            Assert.IsFalse(freighter.enabled);
        }

        [Test]
        public void Freighter_ShowsOnlyTheFreighterPicture()
        {
            view.Show(FindShip(ShipType.Freighter), 10);

            Assert.IsFalse(fighter.enabled);
            Assert.IsTrue(freighter.enabled);
        }

        [Test]
        public void NextShip_ChangesThePicture()
        {
            view.Show(FindShip(ShipType.Fighter), 10);
            view.Show(FindShip(ShipType.Freighter), 10);

            Assert.IsFalse(fighter.enabled);
            Assert.IsTrue(freighter.enabled);

            view.Show(FindShip(ShipType.Fighter), 10);

            Assert.IsTrue(fighter.enabled);
            Assert.IsFalse(freighter.enabled);
        }

        [Test]
        public void EmptyBay_ShowsNoPicture()
        {
            view.Show(FindShip(ShipType.Fighter), 10);
            view.Show(null, 10);

            Assert.IsFalse(fighter.enabled);
            Assert.IsFalse(freighter.enabled);
        }

        [Test]
        public void MissingPictures_AreSkipped()
        {
            view.fighterPicture = null;
            view.freighterPicture = null;

            Assert.DoesNotThrow(() => view.Show(FindShip(ShipType.Fighter), 10));
            Assert.DoesNotThrow(() => view.Show(null, 10));
        }
    }
}
