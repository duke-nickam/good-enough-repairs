using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    public class ShipFlightTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < created.Count; i++)
            {
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            }
            created.Clear();
        }

        private static ShipFlight MakeFlight(float flyIn, float flyOut)
        {
            ShipFlightSettings s = new ShipFlightSettings();
            s.flyInSeconds = flyIn;
            s.flyOutSeconds = flyOut;
            return new ShipFlight(s);
        }

        // ---- the flight class

        [Test]
        public void Defaults_AreInTheSettings()
        {
            ShipFlightSettings s = new ShipFlightSettings();
            Assert.AreEqual(2.5f, s.flyInSeconds, 0.0001f);
            Assert.AreEqual(2.5f, s.flyOutSeconds, 0.0001f);
        }

        [Test]
        public void Arrival_FliesFromTheLeftEdgeToThePad()
        {
            ShipFlight f = MakeFlight(2f, 1f);
            Assert.AreEqual(FlightPhase.Empty, f.Phase);

            f.Arrive();
            Assert.AreEqual(FlightPhase.FlyingIn, f.Phase);
            Assert.AreEqual(0f, f.Position, 0.0001f);

            f.Step(1f);
            Assert.AreEqual(FlightPhase.FlyingIn, f.Phase);
            Assert.Greater(f.Position, 0f);
            Assert.Less(f.Position, 1f);

            f.Step(1f);
            Assert.AreEqual(FlightPhase.Landed, f.Phase);
            Assert.AreEqual(1f, f.Position, 0.0001f);
        }

        [Test]
        public void Ui_ShowsOnlyAfterLanding()
        {
            ShipFlight f = MakeFlight(2f, 1f);
            Assert.IsFalse(f.UiVisible);

            f.Arrive();
            Assert.IsFalse(f.UiVisible);
            f.Step(1.9f);
            Assert.IsFalse(f.UiVisible);
            f.Step(0.2f);
            Assert.IsTrue(f.UiVisible);

            f.Depart();
            Assert.IsFalse(f.UiVisible);
        }

        [Test]
        public void Departure_FliesFromThePadToTheRightEdge()
        {
            ShipFlight f = MakeFlight(1f, 1f);
            f.Arrive();
            f.Step(1f);
            f.Depart();

            Assert.AreEqual(FlightPhase.FlyingOut, f.Phase);
            Assert.AreEqual(1f, f.Position, 0.0001f);

            f.Step(0.5f);
            Assert.Greater(f.Position, 1f);
            Assert.Less(f.Position, 2f);

            f.Step(0.5f);
            Assert.AreEqual(FlightPhase.Empty, f.Phase);
        }

        [Test]
        public void NextShip_WaitsUntilThePreviousOneHasLeft()
        {
            ShipFlight f = MakeFlight(1f, 1f);
            f.Arrive();
            f.Step(1f);
            f.Depart();

            f.Arrive();
            Assert.AreEqual(FlightPhase.FlyingOut, f.Phase);
            Assert.IsTrue(f.HasPending);

            f.Step(0.5f);
            Assert.AreEqual(FlightPhase.FlyingOut, f.Phase);

            f.Step(0.5f);
            Assert.AreEqual(FlightPhase.FlyingIn, f.Phase);
            Assert.IsFalse(f.HasPending);
            Assert.AreEqual(0f, f.Position, 0.0001f);
        }

        [Test]
        public void Bay_IsLockedOnlyWhileFlying()
        {
            ShipFlight f = MakeFlight(1f, 1f);
            Assert.IsFalse(f.IsLocked);

            f.Arrive();
            Assert.IsTrue(f.IsLocked);
            f.Step(1f);
            Assert.IsFalse(f.IsLocked);

            f.Depart();
            Assert.IsTrue(f.IsLocked);
            f.Step(1f);
            Assert.IsFalse(f.IsLocked);
        }

        // ---- the ship view

        private ShipView MakeView(string name, out SpriteRenderer picture, out GameObject panel,
            out SpriteRenderer slot)
        {
            GameObject root = new GameObject(name);
            created.Add(root);
            ShipView view = root.AddComponent<ShipView>();

            GameObject p = new GameObject("FighterPicture");
            p.transform.SetParent(root.transform, false);
            picture = p.AddComponent<SpriteRenderer>();
            view.fighterPicture = picture;

            GameObject q = new GameObject("FreighterPicture");
            q.transform.SetParent(root.transform, false);
            view.freighterPicture = q.AddComponent<SpriteRenderer>();

            panel = new GameObject("Panel");
            panel.transform.SetParent(root.transform, false);

            GameObject s = new GameObject("SlotArea");
            s.transform.SetParent(root.transform, false);
            slot = s.AddComponent<SpriteRenderer>();
            Texture2D tex = new Texture2D(4, 4);
            created.Add(tex);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            created.Add(sprite);
            slot.sprite = sprite;
            view.slotAreas = new SpriteRenderer[GameRules.PartSlotsPerShip];
            view.slotAreas[0] = slot;

            view.UseFlightInTests();
            return view;
        }

        private static void TwoShips(out Ship a, out Ship b)
        {
            string path = Path.Combine(Application.dataPath, "GameData/balance.json");
            Assert.IsTrue(File.Exists(path), "balance.json must exist");
            string error;
            BalanceData balance = BalanceLoader.Parse(File.ReadAllText(path), out error);
            Assert.IsNotNull(balance, "balance.json must parse: " + error);
            ContentData content = ContentLoader.Load();
            Run run = RunFactory.Create(balance, content, 1);
            Assert.IsTrue(run.StartDay().Success);
            a = run.Bays.GetShip(0);
            b = run.Bays.GetShip(1);
            Assert.IsNotNull(a);
            Assert.IsNotNull(b);
        }

        [Test]
        public void View_NewShipStartsLeftOfAndAboveItsPad_AndUiShowsAfterLanding()
        {
            Ship a, b;
            TwoShips(out a, out b);
            SpriteRenderer picture, slot;
            GameObject panel;
            ShipView view = MakeView("ViewA", out picture, out panel, out slot);

            view.Show(a, 10);

            Assert.IsTrue(view.IsFlying);
            Assert.Less(picture.transform.position.x, 0f);  // the pad is at 0, 0
            Assert.Greater(picture.transform.position.y, 0f);
            Assert.IsFalse(panel.activeSelf);
            Assert.IsTrue(view.UiHidden);

            view.Step(1f);
            Assert.IsFalse(panel.activeSelf);

            view.Step(1.5f);
            Assert.IsFalse(view.IsFlying);
            Assert.AreEqual(0f, picture.transform.position.x, 0.01f);
            Assert.AreEqual(0f, picture.transform.position.y, 0.01f);
            Assert.IsTrue(panel.activeSelf);
            Assert.IsFalse(view.UiHidden);
        }

        [Test]
        public void View_Release_HidesUiAndFliesOffToTheRightAndUp()
        {
            Ship a, b;
            TwoShips(out a, out b);
            SpriteRenderer picture, slot;
            GameObject panel;
            ShipView view = MakeView("ViewA", out picture, out panel, out slot);

            view.Show(a, 10);
            view.Step(2.5f);
            Assert.IsTrue(panel.activeSelf);

            view.Show(null, 10);

            Assert.IsTrue(view.IsFlying);
            Assert.IsFalse(panel.activeSelf);
            Assert.AreSame(a, view.CurrentShip);

            view.Step(1.25f);
            Assert.Greater(picture.transform.position.x, 0f);
            float midY = picture.transform.position.y;
            Assert.Greater(midY, 0f);

            view.Step(1.25f);
            Assert.IsFalse(view.IsFlying);
            Assert.IsNull(view.CurrentShip);
            Assert.Greater(picture.transform.position.x, 0f);
            Assert.Greater(picture.transform.position.y, midY);
            Assert.IsFalse(view.gameObject.activeSelf);
        }

        [Test]
        public void View_NextShipWaitsForTheReleasedShipToLeave()
        {
            Ship a, b;
            TwoShips(out a, out b);
            SpriteRenderer picture, slot;
            GameObject panel;
            ShipView view = MakeView("ViewA", out picture, out panel, out slot);

            view.Show(a, 10);
            view.Step(2.5f);
            view.Show(null, 10);
            view.Show(b, 10);

            Assert.AreSame(a, view.CurrentShip);
            Assert.AreEqual(FlightPhase.FlyingOut, view.FlightState);

            view.Step(1.25f);
            Assert.AreSame(a, view.CurrentShip);
            Assert.AreEqual(FlightPhase.FlyingOut, view.FlightState);

            view.Step(1.25f);
            Assert.AreSame(b, view.CurrentShip);
            Assert.AreEqual(FlightPhase.FlyingIn, view.FlightState);
            Assert.Less(picture.transform.position.x, 0f);
            Assert.IsFalse(panel.activeSelf);

            view.Step(2.5f);
            Assert.AreEqual(FlightPhase.Landed, view.FlightState);
            Assert.IsTrue(panel.activeSelf);
        }

        [Test]
        public void View_FlyingBayRefusesDrag_OtherBaysWork()
        {
            Ship a, b;
            TwoShips(out a, out b);
            SpriteRenderer pictureA, slotA, pictureB, slotB;
            GameObject panelA, panelB;
            ShipView flying = MakeView("Flying", out pictureA, out panelA, out slotA);
            ShipView landed = MakeView("Landed", out pictureB, out panelB, out slotB);

            flying.Show(a, 10);
            landed.Show(b, 10);
            landed.Step(2.5f);

            Assert.IsTrue(flying.IsFlying);
            Assert.IsFalse(landed.IsFlying);
            Assert.AreEqual(-1, flying.SlotAt(Vector3.zero));
            Assert.AreEqual(0, landed.SlotAt(Vector3.zero));
            Assert.IsFalse(flying.HandlePress(Vector2.zero));
        }
    }
}
