using System;
using System.Collections.Generic;
using System.IO;
using GoodEnoughRepairs.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Tests of Save layout to specs for a spec that holds a prefab instance. Test prefabs
    /// are made in a test folder under Assets and the specs in a temp folder; both are
    /// removed afterwards. Most tests make the hand move on the prefab asset (the saver
    /// reads the prefab asset when the open scenes hold no single instance of it). One
    /// test places the prefab in the open scene and moves the instance there, as the
    /// designer does in Main.unity; the placed object is destroyed afterwards.
    /// </summary>
    public sealed class PrefabInstanceSaveTests
    {
        private const string Folder = "Assets/__InstanceSaveTest";
        private const string InnerPath = Folder + "/Inner.prefab";
        private const string OuterPath = Folder + "/Outer.prefab";

        private string specDir;
        private GameObject placed;

        [SetUp]
        public void SetUp()
        {
            CleanFolder();
            specDir = Path.Combine(Path.GetTempPath(), "ger_instsave_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(specDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (placed != null) UnityEngine.Object.DestroyImmediate(placed);
            placed = null;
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

        private static string InnerJson()
        {
            return "{\"prefabPath\":\"" + InnerPath + "\",\"root\":{\"name\":\"Inner\"}," +
                "\"objects\":[{\"name\":\"Child\"},{\"name\":\"Holder\",\"posX\":9}]}";
        }

        private static string OuterJson()
        {
            return "{\"prefabPath\":\"" + OuterPath + "\",\"root\":{\"name\":\"Outer\"}," +
                "\"objects\":[{\"name\":\"Holder\",\"posX\":1}]," +
                "\"instances\":[{\"name\":\"Inst\",\"prefab\":\"" + InnerPath + "\"," +
                "\"posX\":2,\"posY\":1,\"scaleX\":3,\"scaleY\":3}]}";
        }

        private static string PlainJson()
        {
            return "{\"prefabPath\":\"" + OuterPath + "\",\"root\":{\"name\":\"Outer\"}," +
                "\"objects\":[{\"name\":\"Holder\",\"posX\":1}]}";
        }

        // Edits the prefab by hand (as the designer would) and saves it.
        private static void EditPrefab(string prefabPath, Action<Transform> edit)
        {
            AssetDatabase.Refresh();
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                edit(contents.transform);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            AssetDatabase.Refresh();
        }

        [Test]
        public void MovedInstance_IsWrittenToTheSpec_AndInnerObjectsAreNot()
        {
            string inner = WriteSpec("inner.spec.json", InnerJson());
            string outer = WriteSpec("outer.spec.json", OuterJson());
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);
            string innerBefore = File.ReadAllText(inner);

            EditPrefab(OuterPath, root =>
            {
                Transform inst = root.Find("Inst");
                Assert.IsNotNull(inst);
                inst.localPosition = new Vector3(5f, -2f, 0f);
                inst.localScale = new Vector3(4f, 4f, 1f);
                // The outer object named like an inner one must still be saved.
                root.Find("Holder").localPosition = new Vector3(3f, 0f, 0f);
            });

            List<string> changes = SpecLayoutSaver.SaveLayout(specDir);

            Assert.IsNotEmpty(changes);
            string outerText = File.ReadAllText(outer);
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(outerText);
            Assert.AreEqual(1, spec.instances.Length);
            Assert.AreEqual(5f, spec.instances[0].posX, 0.001f);
            Assert.AreEqual(-2f, spec.instances[0].posY, 0.001f);
            Assert.AreEqual(4f, spec.instances[0].scaleX, 0.001f);
            Assert.AreEqual(4f, spec.instances[0].scaleY, 0.001f);
            Assert.AreEqual(InnerPath, spec.instances[0].prefab);
            Assert.AreEqual(1, spec.objects.Length, "no inner object is copied into the outer spec");
            Assert.AreEqual("Holder", spec.objects[0].name);
            Assert.AreEqual(3f, spec.objects[0].posX, 0.001f);
            StringAssert.DoesNotContain("Child", outerText);
            Assert.AreEqual(innerBefore, File.ReadAllText(inner), "the inner spec is not touched");
        }

        [Test]
        public void InstanceMovedInAnOpenScene_IsWrittenToTheSpec()
        {
            string inner = WriteSpec("inner.spec.json", InnerJson());
            string outer = WriteSpec("outer.spec.json", OuterJson());
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);
            string innerBefore = File.ReadAllText(inner);

            // Placed in the scene that is open (no new scene), removed again in TearDown.
            GameObject outerAsset = AssetDatabase.LoadAssetAtPath<GameObject>(OuterPath);
            Assert.IsNotNull(outerAsset);
            placed = (GameObject)PrefabUtility.InstantiatePrefab(outerAsset);
            Assert.IsNotNull(placed, "the prefab could not be placed in the open scene");

            Transform inst = placed.transform.Find("Inst");
            Assert.IsNotNull(inst, "the placed instance has no Inst child");
            inst.localPosition = new Vector3(5f, -2f, 0f);
            inst.localScale = new Vector3(4f, 4f, 1f);

            List<string> changes = SpecLayoutSaver.SaveLayout(specDir);

            string outerText = File.ReadAllText(outer);
            string report = "changes: [" + string.Join(" | ", changes) + "] outer spec: " + outerText;
            Assert.IsNotEmpty(changes, report);
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(outerText);
            Assert.AreEqual(1, spec.instances.Length, report);
            Assert.AreEqual(5f, spec.instances[0].posX, 0.001f, report);
            Assert.AreEqual(-2f, spec.instances[0].posY, 0.001f, report);
            Assert.AreEqual(4f, spec.instances[0].scaleX, 0.001f, report);
            Assert.AreEqual(4f, spec.instances[0].scaleY, 0.001f, report);
            Assert.AreEqual(1, spec.objects.Length, "no inner object is copied into the outer spec");
            Assert.AreEqual(1f, spec.objects[0].posX, 0.001f, "the outer Holder is not mixed up with the inner one");
            StringAssert.DoesNotContain("Child", outerText);
            Assert.AreEqual(innerBefore, File.ReadAllText(inner), "the inner spec is not touched");
        }

        [Test]
        public void RebuildAfterSave_ChangesNothingMore()
        {
            string inner = WriteSpec("inner.spec.json", InnerJson());
            string outer = WriteSpec("outer.spec.json", OuterJson());
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            EditPrefab(OuterPath, root =>
            {
                Transform inst = root.Find("Inst");
                inst.localPosition = new Vector3(5f, -2f, 0f);
                inst.localScale = new Vector3(4f, 4f, 1f);
            });
            SpecLayoutSaver.SaveLayout(specDir);

            // The rebuild applies the saved layout to the prefab.
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);
            AssetDatabase.Refresh();
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(OuterPath);
            Transform builtInst = asset.transform.Find("Inst");
            Assert.AreEqual(new Vector3(5f, -2f, 0f), builtInst.localPosition);
            Assert.AreEqual(new Vector3(4f, 4f, 1f), builtInst.localScale);

            byte[] innerBytes = File.ReadAllBytes(InnerPath);
            byte[] outerBytes = File.ReadAllBytes(OuterPath);
            byte[] specBytes = File.ReadAllBytes(outer);

            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);
            List<string> again = SpecLayoutSaver.SaveLayout(specDir);

            Assert.IsEmpty(again, "saving the rebuilt prefab finds nothing to change");
            CollectionAssert.AreEqual(innerBytes, File.ReadAllBytes(InnerPath));
            CollectionAssert.AreEqual(outerBytes, File.ReadAllBytes(OuterPath));
            CollectionAssert.AreEqual(specBytes, File.ReadAllBytes(outer));
        }

        [Test]
        public void SpecWithoutInstance_SavesAsBefore()
        {
            string plain = WriteSpec("plain.spec.json", PlainJson());
            PrefabSpecBuilder.BuildSpecAt(plain);

            EditPrefab(OuterPath, root => root.Find("Holder").localPosition = new Vector3(4f, 0f, 0f));
            List<string> changes = SpecLayoutSaver.SaveLayout(specDir);

            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(PlainJson().Replace("\"posX\":1", "\"posX\":4"), File.ReadAllText(plain));
        }

        [Test]
        public void UnmovedInstance_ChangesNothing()
        {
            string inner = WriteSpec("inner.spec.json", InnerJson());
            string outer = WriteSpec("outer.spec.json", OuterJson());
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            List<string> changes = SpecLayoutSaver.SaveLayout(specDir);

            Assert.IsEmpty(changes);
            Assert.AreEqual(OuterJson(), File.ReadAllText(outer));
            Assert.AreEqual(InnerJson(), File.ReadAllText(inner));
        }
    }
}
