using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using GoodEnoughRepairs.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Tests of Save layout to specs for a variant spec (basePrefab + changes) and for an
    /// instance that has changes. Test prefabs are made in a test folder under Assets and
    /// the specs in a temp folder; both are removed afterwards. Most tests make the hand
    /// move on the prefab asset (the saver reads the asset when the open scenes hold no
    /// single instance of it). One test places the variant in the open scene and moves an
    /// object there, as the designer does in Main.unity; the placed object is destroyed
    /// afterwards. No game spec, prefab or scene is used.
    /// </summary>
    public sealed class PrefabVariantSaveTests
    {
        private const string Folder = "Assets/__VariantSaveTest";
        private const string BasePath = Folder + "/Base.prefab";
        private const string VariantPath = Folder + "/Variant.prefab";
        private const string OuterPath = Folder + "/Outer.prefab";

        private string specDir;
        private GameObject placed;

        [SetUp]
        public void SetUp()
        {
            CleanFolder();
            specDir = Path.Combine(Path.GetTempPath(), "ger_varsave_" + Guid.NewGuid().ToString("N"));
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

        private const string Changes =
            "{\"object\":\"Label\",\"kind\":\"text\",\"value\":\"Hello\"}," +
            "{\"object\":\"Still\",\"kind\":\"position\",\"value\":\"6,7,0\"}," +
            "{\"object\":\"Body\",\"kind\":\"field\",\"component\":\"Rigidbody2D\",\"field\":\"m_Mass\",\"value\":\"3.5\"}";

        private static string BaseJson()
        {
            return "{\"prefabPath\":\"" + BasePath + "\",\"root\":{\"name\":\"Base\"}," +
                "\"objects\":[" +
                "{\"name\":\"Label\",\"textKey\":\"probe_key\"}," +
                "{\"name\":\"Mover\",\"posX\":1,\"posY\":1}," +
                "{\"name\":\"Still\",\"posX\":3,\"posY\":3}," +
                "{\"name\":\"Fixed\",\"posX\":4,\"posY\":4}," +
                "{\"name\":\"Body\",\"components\":[\"Rigidbody2D\"]}]}";
        }

        private static string VariantJson()
        {
            return "{\"prefabPath\":\"" + VariantPath + "\",\"basePrefab\":\"" + BasePath +
                "\",\"root\":{\"name\":\"Variant\"},\"changes\":[" + Changes + "]}";
        }

        private static string OuterJson()
        {
            return "{\"prefabPath\":\"" + OuterPath + "\",\"root\":{\"name\":\"Outer\"}," +
                "\"objects\":[{\"name\":\"Holder\",\"posX\":1}]," +
                "\"instances\":[{\"name\":\"Inst\",\"prefab\":\"" + BasePath + "\",\"posX\":2," +
                "\"changes\":[" + Changes + "]}]}";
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

        // Moves an object and records it as an override, as the editor does.
        private static void Move(Transform t, Vector3 position)
        {
            Assert.IsNotNull(t, "object to move not found");
            t.localPosition = position;
            if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
        }

        private static int PositionEntries(string text)
        {
            return Regex.Matches(text, "\"kind\"\\s*:\\s*\"position\"").Count;
        }

        private static string PositionValue(string text, string objectName)
        {
            Match m = Regex.Match(text, "\"object\"\\s*:\\s*\"" + objectName +
                "\"\\s*,\\s*\"kind\"\\s*:\\s*\"position\"\\s*,\\s*\"value\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        private string BuildVariant(out string variantSpec)
        {
            string b = WriteSpec("base.spec.json", BaseJson());
            variantSpec = WriteSpec("variant.spec.json", VariantJson());
            PrefabSpecBuilder.BuildSpecAt(b);
            PrefabSpecBuilder.BuildSpecAt(variantSpec);
            return b;
        }

        private string BuildOuter(out string outerSpec)
        {
            string b = WriteSpec("base.spec.json", BaseJson());
            outerSpec = WriteSpec("outer.spec.json", OuterJson());
            PrefabSpecBuilder.BuildSpecAt(b);
            PrefabSpecBuilder.BuildSpecAt(outerSpec);
            return b;
        }

        [Test]
        public void MoveInVariant_IsWrittenAsPositionChange_AndEverythingElseStays()
        {
            string variantSpec;
            string baseSpec = BuildVariant(out variantSpec);
            string baseBefore = File.ReadAllText(baseSpec);

            EditPrefab(VariantPath, root =>
            {
                Move(root.Find("Still"), new Vector3(9f, -4f, 0f));
                Move(root.Find("Mover"), new Vector3(5f, 2f, 0f));
            });

            List<string> changes = SpecLayoutSaver.SaveLayout(specDir);

            string text = File.ReadAllText(variantSpec);
            string report = "changes: [" + string.Join(" | ", changes) + "] spec: " + text;
            Assert.IsNotEmpty(changes, report);
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(text);
            Assert.AreEqual(BasePath, spec.basePrefab, report);
            Assert.AreEqual("Variant", spec.root.name, report);
            Assert.AreEqual(4, spec.changes.Length, report);
            Assert.AreEqual("9,-4,0", PositionValue(text, "Still"), report);
            Assert.AreEqual("5,2,0", PositionValue(text, "Mover"), report);
            StringAssert.Contains("{\"object\":\"Label\",\"kind\":\"text\",\"value\":\"Hello\"}", text, report);
            StringAssert.Contains("\"field\":\"m_Mass\",\"value\":\"3.5\"}", text, report);
            Assert.IsTrue(spec.objects == null || spec.objects.Length == 0, "no object is copied from the base");
            StringAssert.DoesNotContain("Fixed", text, "a value only the base holds is not copied");
            Assert.AreEqual(baseBefore, File.ReadAllText(baseSpec), "the base spec is not touched");
        }

        [Test]
        public void MoveInVariantPlacedInAnOpenScene_IsWrittenAsPositionChange()
        {
            string variantSpec;
            BuildVariant(out variantSpec);

            // Placed in the scene that is open (no new scene), removed again in TearDown.
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath);
            Assert.IsNotNull(asset);
            placed = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            Assert.IsNotNull(placed, "the variant could not be placed in the open scene");
            Move(placed.transform.Find("Still"), new Vector3(9f, -4f, 0f));

            List<string> changes = SpecLayoutSaver.SaveLayout(specDir);

            string text = File.ReadAllText(variantSpec);
            string report = "changes: [" + string.Join(" | ", changes) + "] spec: " + text;
            Assert.IsNotEmpty(changes, report);
            Assert.AreEqual("9,-4,0", PositionValue(text, "Still"), report);
            Assert.AreEqual(BasePath, JsonUtility.FromJson<PrefabSpec>(text).basePrefab, report);
            StringAssert.Contains("\"value\":\"Hello\"", text, report);
        }

        [Test]
        public void VariantObjectMovedBackToTheBaseValue_LosesItsPositionChange()
        {
            string variantSpec;
            BuildVariant(out variantSpec);

            EditPrefab(VariantPath, root => Move(root.Find("Still"), new Vector3(3f, 3f, 0f)));
            SpecLayoutSaver.SaveLayout(specDir);

            string text = File.ReadAllText(variantSpec);
            Assert.AreEqual(0, PositionEntries(text), text);
            StringAssert.Contains("\"value\":\"Hello\"", text);
            Assert.AreEqual(2, JsonUtility.FromJson<PrefabSpec>(text).changes.Length, text);
        }

        [Test]
        public void VariantWithNothingMoved_ChangesNoSpecText()
        {
            string variantSpec;
            string baseSpec = BuildVariant(out variantSpec);

            List<string> changes = SpecLayoutSaver.SaveLayout(specDir);

            Assert.IsEmpty(changes);
            Assert.AreEqual(VariantJson(), File.ReadAllText(variantSpec));
            Assert.AreEqual(BaseJson(), File.ReadAllText(baseSpec));
        }

        [Test]
        public void MoveInChangedInstance_IsWrittenAsPositionChange_AndEveryInstanceChangeStays()
        {
            string outerSpec;
            string baseSpec = BuildOuter(out outerSpec);
            string baseBefore = File.ReadAllText(baseSpec);

            EditPrefab(OuterPath, root =>
            {
                Move(root.Find("Inst"), new Vector3(4f, 0f, 0f));
                Move(root.Find("Inst/Still"), new Vector3(9f, -4f, 0f));
                Move(root.Find("Inst/Mover"), new Vector3(5f, 2f, 0f));
            });

            List<string> changes = SpecLayoutSaver.SaveLayout(specDir);

            string text = File.ReadAllText(outerSpec);
            string report = "changes: [" + string.Join(" | ", changes) + "] spec: " + text;
            Assert.IsNotEmpty(changes, report);
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(text);
            Assert.AreEqual(1, spec.instances.Length, report);
            Assert.AreEqual(BasePath, spec.instances[0].prefab, report);
            Assert.AreEqual(4f, spec.instances[0].posX, 0.001f, report);
            Assert.AreEqual(4, spec.instances[0].changes.Length, report);
            Assert.AreEqual("9,-4,0", PositionValue(text, "Still"), report);
            Assert.AreEqual("5,2,0", PositionValue(text, "Mover"), report);
            StringAssert.Contains("{\"object\":\"Label\",\"kind\":\"text\",\"value\":\"Hello\"}", text, report);
            StringAssert.Contains("\"field\":\"m_Mass\",\"value\":\"3.5\"}", text, report);
            Assert.AreEqual(1, spec.objects.Length, "no inner object is copied into the outer spec");
            Assert.AreEqual("Holder", spec.objects[0].name);
            StringAssert.DoesNotContain("Fixed", text, "a value only the inner prefab holds is not copied");
            Assert.AreEqual(baseBefore, File.ReadAllText(baseSpec), "the inner spec is not touched");
        }

        [Test]
        public void ChangedInstanceWithNothingMoved_ChangesNoSpecText()
        {
            string outerSpec;
            string baseSpec = BuildOuter(out outerSpec);

            List<string> changes = SpecLayoutSaver.SaveLayout(specDir);

            Assert.IsEmpty(changes);
            Assert.AreEqual(OuterJson(), File.ReadAllText(outerSpec));
            Assert.AreEqual(BaseJson(), File.ReadAllText(baseSpec));
        }
    }
}
