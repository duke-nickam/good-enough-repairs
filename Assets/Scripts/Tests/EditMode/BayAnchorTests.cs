using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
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
        private readonly List<GameObject> extra = new List<GameObject>();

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
            for (int i = 0; i < extra.Count; i++)
            {
                if (extra[i] != null) UnityEngine.Object.DestroyImmediate(extra[i]);
            }
            extra.Clear();
        }

        private static SpecBay Bay(int number, string anchor)
        {
            SpecBay b = new SpecBay();
            b.bay = number;
            b.anchor = anchor;
            return b;
        }

        private GameObject InstantiateStationPrefab(Transform parent)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabSpecBuilder.StationPrefabPath);
            Assert.IsNotNull(prefab, "Station.prefab must exist");
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (parent != null) inst.transform.SetParent(parent, false);
            extra.Add(inst);
            return inst;
        }

        // Stands in for the object that holds StationView in Main.unity.
        private GameObject NewParentObject()
        {
            GameObject go = new GameObject("TestStationViewObject");
            extra.Add(go);
            return go;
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

        // ---- the Station.prefab instance

        [Test]
        public void FindPrefabInstance_FindsTheInstanceBySourcePrefab_AlsoNested()
        {
            int before;
            Assume.That(PrefabSpecBuilder.FindPrefabInstance(PrefabSpecBuilder.StationPrefabPath, out before),
                Is.Null);

            GameObject parent = new GameObject("SomeParent");
            extra.Add(parent);
            GameObject inst = InstantiateStationPrefab(parent.transform);
            inst.name = "RenamedStation";

            int count;
            GameObject found = PrefabSpecBuilder.FindPrefabInstance(PrefabSpecBuilder.StationPrefabPath, out count);

            Assert.AreSame(inst, found);
            Assert.AreEqual(1, count);
            Assert.IsNotNull(PrefabSpecBuilder.FindAnchor(found.transform, "Bay1"));
            Assert.IsNotNull(PrefabSpecBuilder.FindAnchor(found.transform, "Bay2"));
            Assert.IsNotNull(PrefabSpecBuilder.FindAnchor(found.transform, "Bay3"));
        }

        [Test]
        public void FindPrefabInstance_IgnoresAPlainObjectNamedStation()
        {
            GameObject plain = new GameObject("Station");
            extra.Add(plain);

            int count;
            GameObject found = PrefabSpecBuilder.FindPrefabInstance(PrefabSpecBuilder.StationPrefabPath, out count);

            Assert.AreNotSame(plain, found);
        }

        [Test]
        public void EnsureStationInstance_ReturnsAnExistingInstanceAndAddsNothing()
        {
            int before;
            Assume.That(PrefabSpecBuilder.FindPrefabInstance(PrefabSpecBuilder.StationPrefabPath, out before),
                Is.Null);

            GameObject view = NewParentObject();
            GameObject inst = InstantiateStationPrefab(null);
            inst.transform.position = new Vector3(3f, 4f, 0f);

            bool added;
            GameObject result = PrefabSpecBuilder.EnsureStationInstance(view.transform, out added);

            Assert.IsFalse(added);
            Assert.AreSame(inst, result);
            Assert.AreEqual(0, view.transform.childCount);
            Assert.AreEqual(new Vector3(3f, 4f, 0f), inst.transform.position);
        }

        [Test]
        public void EnsureStationInstance_AddsOneUnderStationViewWhenMissing_AndNotTwice()
        {
            int before;
            Assume.That(PrefabSpecBuilder.FindPrefabInstance(PrefabSpecBuilder.StationPrefabPath, out before),
                Is.Null);

            GameObject view = NewParentObject();

            bool added;
            GameObject first = PrefabSpecBuilder.EnsureStationInstance(view.transform, out added);

            Assert.IsTrue(added);
            Assert.IsNotNull(first);
            Assert.AreSame(view.transform, first.transform.parent);
            Assert.AreEqual(1, view.transform.childCount);
            Assert.AreEqual(PrefabSpecBuilder.StationPrefabPath,
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(first));
            Assert.IsNotNull(PrefabSpecBuilder.FindAnchor(first.transform, "Bay1"));
            Assert.IsNotNull(PrefabSpecBuilder.FindAnchor(first.transform, "Bay2"));
            Assert.IsNotNull(PrefabSpecBuilder.FindAnchor(first.transform, "Bay3"));

            bool addedAgain;
            GameObject second = PrefabSpecBuilder.EnsureStationInstance(view.transform, out addedAgain);

            Assert.IsFalse(addedAgain);
            Assert.AreSame(first, second);
            Assert.AreEqual(1, view.transform.childCount);
            int count;
            PrefabSpecBuilder.FindPrefabInstance(PrefabSpecBuilder.StationPrefabPath, out count);
            Assert.AreEqual(1, count);
        }

        [Test]
        public void EnsureStationInstance_DoesNotChangeTheStationPrefabAsset()
        {
            int before;
            Assume.That(PrefabSpecBuilder.FindPrefabInstance(PrefabSpecBuilder.StationPrefabPath, out before),
                Is.Null);

            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabSpecBuilder.StationPrefabPath);
            int childrenBefore = asset.transform.childCount;
            Vector3 bay1Before = PrefabSpecBuilder.FindAnchor(asset.transform, "Bay1").localPosition;

            GameObject view = NewParentObject();
            bool added;
            PrefabSpecBuilder.EnsureStationInstance(view.transform, out added);

            Assert.AreEqual(childrenBefore, asset.transform.childCount);
            Assert.AreEqual(bay1Before, PrefabSpecBuilder.FindAnchor(asset.transform, "Bay1").localPosition);
            Assert.IsFalse(EditorUtility.IsDirty(asset));
        }

        [Test]
        public void EnsureStationInstance_NoParent_AndNoInstance_Throws()
        {
            int before;
            Assume.That(PrefabSpecBuilder.FindPrefabInstance(PrefabSpecBuilder.StationPrefabPath, out before),
                Is.Null);

            bool added;
            Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.EnsureStationInstance(null, out added));
        }
    }
}
