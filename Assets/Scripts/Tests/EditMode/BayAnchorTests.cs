using System;
using NUnit.Framework;
using UnityEngine;
using GoodEnoughRepairs.EditorTools;

namespace GoodEnoughRepairs.Tests
{
    public class BayAnchorTests
    {
        private GameObject station;
        private GameObject bay1;
        private GameObject bay2;
        private GameObject nested;
        private GameObject ship1;
        private GameObject ship2;

        [SetUp]
        public void SetUp()
        {
            station = new GameObject("TestStation");
            bay1 = new GameObject("Bay1");
            bay1.transform.SetParent(station.transform, false);
            bay1.transform.position = new Vector3(-4f, 2f, 0f);
            bay1.transform.localScale = new Vector3(0.5f, 0.5f, 1f);

            GameObject holder = new GameObject("Holder");
            holder.transform.SetParent(station.transform, false);
            bay2 = new GameObject("Bay2");
            bay2.transform.SetParent(holder.transform, false);
            bay2.transform.position = new Vector3(0f, 2f, 0f);
            bay2.transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            nested = holder;

            ship1 = new GameObject("TestShip_Bay1");
            ship2 = new GameObject("TestShip_Bay2");
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(station);
            UnityEngine.Object.DestroyImmediate(ship1);
            UnityEngine.Object.DestroyImmediate(ship2);
        }

        private static SpecBay Bay(int number, string anchor)
        {
            SpecBay b = new SpecBay();
            b.bay = number;
            b.anchor = anchor;
            return b;
        }

        [Test]
        public void FindAnchor_FindsDirectAndNestedChildren()
        {
            Assert.AreSame(bay1.transform, PrefabSpecBuilder.FindAnchor(station.transform, "Bay1"));
            Assert.AreSame(bay2.transform, PrefabSpecBuilder.FindAnchor(station.transform, "Bay2"));
            Assert.IsNull(PrefabSpecBuilder.FindAnchor(station.transform, "Bay9"));
            Assert.IsNull(PrefabSpecBuilder.FindAnchor(station.transform, "TestStation"));
        }

        [Test]
        public void PlaceAtAnchor_CopiesWorldPositionAndScale()
        {
            bool moved = PrefabSpecBuilder.PlaceAtAnchor(ship1, bay1.transform);

            Assert.IsTrue(moved);
            Assert.AreEqual(bay1.transform.position.x, ship1.transform.position.x, 0.0001f);
            Assert.AreEqual(bay1.transform.position.y, ship1.transform.position.y, 0.0001f);
            Assert.AreEqual(0.5f, ship1.transform.localScale.x, 0.0001f);
            Assert.AreEqual(0.5f, ship1.transform.localScale.y, 0.0001f);
        }

        [Test]
        public void PlaceAtAnchor_SecondRunChangesNothing()
        {
            PrefabSpecBuilder.PlaceAtAnchor(ship1, bay1.transform);
            Vector3 pos = ship1.transform.position;
            Vector3 scale = ship1.transform.localScale;

            bool moved = PrefabSpecBuilder.PlaceAtAnchor(ship1, bay1.transform);

            Assert.IsFalse(moved);
            Assert.AreEqual(pos, ship1.transform.position);
            Assert.AreEqual(scale, ship1.transform.localScale);
        }

        [Test]
        public void MovingOneAnchor_MovesOnlyThatShip()
        {
            PrefabSpecBuilder.PlaceAtAnchor(ship1, bay1.transform);
            PrefabSpecBuilder.PlaceAtAnchor(ship2, bay2.transform);
            Vector3 ship2Pos = ship2.transform.position;
            Vector3 ship2Scale = ship2.transform.localScale;

            bay1.transform.position = new Vector3(-3f, 1f, 0f);
            bool moved1 = PrefabSpecBuilder.PlaceAtAnchor(ship1, bay1.transform);
            bool moved2 = PrefabSpecBuilder.PlaceAtAnchor(ship2, bay2.transform);

            Assert.IsTrue(moved1);
            Assert.AreEqual(-3f, ship1.transform.position.x, 0.0001f);
            Assert.AreEqual(1f, ship1.transform.position.y, 0.0001f);
            Assert.IsFalse(moved2);
            Assert.AreEqual(ship2Pos, ship2.transform.position);
            Assert.AreEqual(ship2Scale, ship2.transform.localScale);
        }

        [Test]
        public void PlaceAtAnchor_UsesWorldScaleOfANestedAnchor()
        {
            station.transform.localScale = new Vector3(2f, 2f, 1f);
            PrefabSpecBuilder.PlaceAtAnchor(ship2, bay2.transform);
            Assert.AreEqual(bay2.transform.lossyScale.x, ship2.transform.localScale.x, 0.0001f);
            Assert.AreEqual(bay2.transform.lossyScale.y, ship2.transform.localScale.y, 0.0001f);
        }

        [Test]
        public void ResolveAnchors_ReturnsEveryNamedAnchor()
        {
            SpecBay[] bays = { Bay(1, "Bay1"), Bay(2, "Bay2") };
            var found = PrefabSpecBuilder.ResolveAnchors(station.transform, bays, "test.spec.json");

            Assert.AreEqual(2, found.Count);
            Assert.AreSame(bay1.transform, found[1]);
            Assert.AreSame(bay2.transform, found[2]);
        }

        [Test]
        public void ResolveAnchors_SkipsBaysWithoutAnAnchor()
        {
            SpecBay[] bays = { Bay(1, ""), Bay(2, null) };
            var found = PrefabSpecBuilder.ResolveAnchors(station.transform, bays, "test.spec.json");
            Assert.AreEqual(0, found.Count);
        }

        [Test]
        public void ResolveAnchors_MissingAnchor_ThrowsClearError()
        {
            SpecBay[] bays = { Bay(1, "Bay1"), Bay(3, "Bay3") };

            InvalidOperationException e = Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.ResolveAnchors(station.transform, bays, "test.spec.json"));

            StringAssert.Contains("test.spec.json", e.Message);
            StringAssert.Contains("bay 3", e.Message);
            StringAssert.Contains("Bay3", e.Message);
            StringAssert.Contains("Nothing was changed", e.Message);
        }

        [Test]
        public void ResolveAnchors_MissingAnchor_ChangesNoObject()
        {
            Vector3 before = bay1.transform.position;
            SpecBay[] bays = { Bay(1, "Bay1"), Bay(3, "Bay3") };

            Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.ResolveAnchors(station.transform, bays, "test.spec.json"));

            Assert.AreEqual(before, bay1.transform.position);
            Assert.AreEqual(Vector3.zero, ship1.transform.position);
            Assert.IsNotNull(nested);
        }

        [Test]
        public void AnyAnchor_IsTrueOnlyWhenABayNamesOne()
        {
            SpecScene sc = new SpecScene();
            Assert.IsFalse(PrefabSpecBuilder.AnyAnchor(sc));
            sc.bays = new[] { Bay(1, ""), Bay(2, "") };
            Assert.IsFalse(PrefabSpecBuilder.AnyAnchor(sc));
            sc.bays = new[] { Bay(1, ""), Bay(2, "Bay2") };
            Assert.IsTrue(PrefabSpecBuilder.AnyAnchor(sc));
        }
    }
}
