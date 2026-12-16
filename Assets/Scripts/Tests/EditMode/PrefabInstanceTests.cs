using System;
using System.IO;
using GoodEnoughRepairs.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Tests of prefab instances in specs (instances[]). Test prefabs are made in
    /// a test folder under Assets and the spec files in a temp folder; both are
    /// deleted afterwards. Tests that place prefabs in the open scene destroy the
    /// placed objects in TearDown.
    /// </summary>
    public sealed class PrefabInstanceTests
    {
        private const string Folder = "Assets/__InstanceTest";
        private const string InnerPath = Folder + "/Inner.prefab";
        private const string OuterPath = Folder + "/Outer.prefab";

        private string specDir;
        private GameObject placedOuter;
        private GameObject placedInner;

        [SetUp]
        public void SetUp()
        {
            CleanFolder();
            specDir = Path.Combine(Path.GetTempPath(), "ger_inst_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(specDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (placedOuter != null) UnityEngine.Object.DestroyImmediate(placedOuter);
            if (placedInner != null) UnityEngine.Object.DestroyImmediate(placedInner);
            placedOuter = null;
            placedInner = null;
            CleanFolder();
            if (specDir != null && Directory.Exists(specDir)) Directory.Delete(specDir, true);
        }

        private static void CleanFolder()
        {
            AssetDatabase.Refresh();
            if (AssetDatabase.IsValidFolder(Folder)) AssetDatabase.DeleteAsset(Folder);
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            if (File.Exists(Folder + ".meta")) File.Delete(Folder + ".meta");
            AssetDatabase.Refresh();
        }

        private string WriteSpec(string fileName, string json)
        {
            string path = Path.Combine(specDir, fileName).Replace('\\', '/');
            File.WriteAllText(path, json);
            return path;
        }

        private string InnerSpec(bool withExtraChild)
        {
            string extra = withExtraChild ? ",{\"name\":\"Added\"}" : "";
            return "{\"prefabPath\":\"" + InnerPath + "\",\"root\":{\"name\":\"Inner\"}," +
                "\"objects\":[{\"name\":\"Child\",\"components\":[\"Rigidbody2D\"]}" + extra + "]}";
        }

        private string OuterSpec()
        {
            return "{\"prefabPath\":\"" + OuterPath + "\",\"root\":{\"name\":\"Outer\"}," +
                "\"objects\":[{\"name\":\"Holder\",\"components\":[\"FixedJoint2D\"]}]," +
                "\"instances\":[{\"name\":\"Inst\",\"prefab\":\"" + InnerPath + "\"," +
                "\"posX\":2,\"posY\":1,\"scaleX\":3,\"scaleY\":3}]," +
                "\"links\":[{\"owner\":\"Holder\",\"component\":\"FixedJoint2D\"," +
                "\"field\":\"m_ConnectedRigidBody\",\"index\":-1,\"target\":\"Inst/Child\"," +
                "\"targetType\":\"Rigidbody2D\"}]}";
        }

        private static GameObject Load(string path)
        {
            AssetDatabase.Refresh();
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(go, "prefab not found: " + path);
            return go;
        }

        [Test]
        public void Instance_IsARealPrefabInstance_AndFollowsTheInnerPrefab()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec(false));
            string outer = WriteSpec("outer.spec.json", OuterSpec());
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            GameObject outerAsset = Load(OuterPath);
            Transform inst = outerAsset.transform.Find("Inst");
            Assert.IsNotNull(inst);
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(inst.gameObject), "a real instance");
            Assert.AreEqual(InnerPath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(inst.gameObject));
            Assert.AreEqual(new Vector3(2f, 1f, 0f), inst.localPosition);
            Assert.AreEqual(new Vector3(3f, 3f, 1f), inst.localScale);
            Assert.IsNull(outerAsset.transform.Find("Inst/Added"));

            // Change the inner prefab only: the outer one shows it.
            WriteSpec("inner.spec.json", InnerSpec(true));
            PrefabSpecBuilder.BuildSpecAt(inner);

            GameObject outerAfter = Load(OuterPath);
            Assert.IsNotNull(outerAfter.transform.Find("Inst/Added"), "the outer prefab shows the inner change");
        }

        [Test]
        public void Link_IntoTheInstance_Resolves()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec(false));
            string outer = WriteSpec("outer.spec.json", OuterSpec());
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            GameObject outerAsset = Load(OuterPath);
            Rigidbody2D body = outerAsset.transform.Find("Inst/Child").GetComponent<Rigidbody2D>();
            FixedJoint2D joint = outerAsset.transform.Find("Holder").GetComponent<FixedJoint2D>();
            Assert.IsNotNull(body);
            Assert.IsNotNull(joint);
            Assert.AreEqual(body, joint.connectedBody);
        }

        [Test]
        public void InnerPrefab_IsBuiltBeforeTheOuterOne_WhateverTheSpecOrder()
        {
            string outer = WriteSpec("a_outer.spec.json", OuterSpec());
            string inner = WriteSpec("b_inner.spec.json", InnerSpec(false));

            string[] order = PrefabSpecBuilder.OrderSpecFiles(new[] { outer, inner });
            Assert.AreEqual(new[] { inner, outer }, order);
            order = PrefabSpecBuilder.OrderSpecFiles(new[] { inner, outer });
            Assert.AreEqual(new[] { inner, outer }, order);

            // Built in the wrong order, the outer spec stops: the inner prefab is not there yet.
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildSpecAt(outer));
            AssetDatabase.Refresh();
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(OuterPath), "no half prefab is saved");

            // Built in the given order, it works.
            string[] ordered = PrefabSpecBuilder.OrderSpecFiles(new[] { outer, inner });
            for (int i = 0; i < ordered.Length; i++) PrefabSpecBuilder.BuildSpecAt(ordered[i]);
            Assert.IsNotNull(Load(OuterPath).transform.Find("Inst/Child"));
        }

        [Test]
        public void InstanceOfItself_IsRefused()
        {
            string selfJson = "{\"prefabPath\":\"" + OuterPath + "\",\"root\":{\"name\":\"Outer\"}," +
                "\"instances\":[{\"name\":\"Me\",\"prefab\":\"" + OuterPath + "\"}]}";
            string self = WriteSpec("self.spec.json", selfJson);
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildSpecAt(self));
        }

        [Test]
        public void InstanceLoopBetweenTwoSpecs_IsRefusedWithTheLoopInTheMessage()
        {
            string aJson = "{\"prefabPath\":\"" + OuterPath + "\",\"root\":{\"name\":\"Outer\"}," +
                "\"instances\":[{\"name\":\"ToInner\",\"prefab\":\"" + InnerPath + "\"}]}";
            string bJson = "{\"prefabPath\":\"" + InnerPath + "\",\"root\":{\"name\":\"Inner\"}," +
                "\"instances\":[{\"name\":\"ToOuter\",\"prefab\":\"" + OuterPath + "\"}]}";
            string a = WriteSpec("a.spec.json", aJson);
            string b = WriteSpec("b.spec.json", bJson);

            InvalidOperationException e = Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.OrderSpecFiles(new[] { a, b }));

            StringAssert.Contains("loop", e.Message);
            StringAssert.Contains(a, e.Message);
            StringAssert.Contains(b, e.Message);
        }

        [Test]
        public void SecondBuild_WithoutSpecChange_ChangesNothing()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec(false));
            string outer = WriteSpec("outer.spec.json", OuterSpec());
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            byte[] innerBytes = File.ReadAllBytes(InnerPath);
            byte[] outerBytes = File.ReadAllBytes(OuterPath);
            DateTime innerTime = File.GetLastWriteTimeUtc(InnerPath);
            DateTime outerTime = File.GetLastWriteTimeUtc(OuterPath);

            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            CollectionAssert.AreEqual(innerBytes, File.ReadAllBytes(InnerPath));
            CollectionAssert.AreEqual(outerBytes, File.ReadAllBytes(OuterPath));
            Assert.AreEqual(innerTime, File.GetLastWriteTimeUtc(InnerPath));
            Assert.AreEqual(outerTime, File.GetLastWriteTimeUtc(OuterPath));
        }

        [Test]
        public void SpecFile_InstancesAreReadFromJson()
        {
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(OuterSpec());
            Assert.AreEqual(1, spec.instances.Length);
            Assert.AreEqual("Inst", spec.instances[0].name);
            Assert.AreEqual(InnerPath, spec.instances[0].prefab);
            Assert.AreEqual(3f, spec.instances[0].scaleX, 0.0001f);
        }

        [Test]
        public void FindPrefabInstance_SkipsANestedInstance_AndFindsTheOutermostOne()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec(false));
            string outer = WriteSpec("outer.spec.json", OuterSpec());
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            // Outer (with Inner nested in it) is placed in the open scene.
            GameObject outerAsset = Load(OuterPath);
            placedOuter = (GameObject)PrefabUtility.InstantiatePrefab(outerAsset);
            Assert.IsNotNull(placedOuter, "the prefab could not be placed in the open scene");

            // The nested Inner instance is a prefab instance root, but not an outermost one.
            Transform nested = placedOuter.transform.Find("Inst");
            Assert.IsNotNull(nested, "the placed Outer has no Inst child");
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(nested.gameObject), "the nested one is an instance root");
            Assert.IsFalse(PrefabUtility.IsOutermostPrefabInstanceRoot(nested.gameObject), "but not an outermost one");

            int innerCount;
            GameObject foundInner = PrefabSpecBuilder.FindPrefabInstance(InnerPath, out innerCount);
            Assert.IsNull(foundInner, "a nested instance is not matched");
            Assert.AreEqual(0, innerCount);

            int outerCount;
            GameObject foundOuter = PrefabSpecBuilder.FindPrefabInstance(OuterPath, out outerCount);
            Assert.AreSame(placedOuter, foundOuter, "the outermost instance is matched");
            Assert.AreEqual(1, outerCount);
        }

        [Test]
        public void FindPrefabInstance_FindsAnInstanceOfTheSamePrefabPlacedOnItsOwn()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec(false));
            string outer = WriteSpec("outer.spec.json", OuterSpec());
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            GameObject outerAsset = Load(OuterPath);
            placedOuter = (GameObject)PrefabUtility.InstantiatePrefab(outerAsset);
            GameObject innerAsset = Load(InnerPath);
            placedInner = (GameObject)PrefabUtility.InstantiatePrefab(innerAsset);
            Assert.IsNotNull(placedOuter);
            Assert.IsNotNull(placedInner);

            // Only the standalone Inner counts: the one nested in Outer is skipped.
            int count;
            GameObject found = PrefabSpecBuilder.FindPrefabInstance(InnerPath, out count);
            Assert.AreSame(placedInner, found);
            Assert.AreEqual(1, count);
        }
    }
}
