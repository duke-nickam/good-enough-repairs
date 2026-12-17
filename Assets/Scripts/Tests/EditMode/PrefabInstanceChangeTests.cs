using System;
using System.IO;
using System.Text;
using GoodEnoughRepairs.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Tests of changes inside a prefab instance (instances[].changes). Test prefabs
    /// and sprites are made in a test folder under Assets and the spec files in a
    /// temp folder; both are deleted afterwards. No game spec, prefab or scene is used.
    /// </summary>
    public sealed class PrefabInstanceChangeTests
    {
        private const string Folder = "Assets/__InstanceChangeTest";
        private const string InnerPath = Folder + "/Inner.prefab";
        private const string OuterPath = Folder + "/Outer.prefab";
        private const string BasePng = Folder + "/base.png";
        private const string OtherPng = Folder + "/other.png";
        private const string ChangedText = "Hello override";

        private string specDir;

        [SetUp]
        public void SetUp()
        {
            CleanFolder();
            specDir = Path.Combine(Path.GetTempPath(), "ger_instchg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(specDir);
        }

        [TearDown]
        public void TearDown()
        {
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

        private static string SpriteJson(string key, string path)
        {
            return "{\"key\":\"" + key + "\",\"path\":\"" + path +
                "\",\"pivotX\":0.5,\"pivotY\":0.5,\"pixelsPerUnit\":16}";
        }

        private static string InnerSpec(string artColor, string plainColor, int moverY)
        {
            return "{\"prefabPath\":\"" + InnerPath + "\",\"root\":{\"name\":\"Inner\"}," +
                "\"sprites\":[" + SpriteJson("base", BasePng) + "]," +
                "\"objects\":[" +
                "{\"name\":\"Label\",\"textKey\":\"probe_key\"}," +
                "{\"name\":\"Art\",\"sprite\":\"base\",\"color\":\"" + artColor + "\"}," +
                "{\"name\":\"Plain\",\"sprite\":\"base\",\"color\":\"" + plainColor + "\"}," +
                "{\"name\":\"Mover\",\"posX\":1,\"posY\":" + moverY + "}," +
                "{\"name\":\"Body\",\"components\":[\"Rigidbody2D\"]}]}";
        }

        private const string AllChanges =
            "{\"object\":\"Label\",\"kind\":\"text\",\"value\":\"" + ChangedText + "\"}," +
            "{\"object\":\"Art\",\"kind\":\"sprite\",\"value\":\"other\"}," +
            "{\"object\":\"Art\",\"kind\":\"color\",\"value\":\"#FF0000\"}," +
            "{\"object\":\"Mover\",\"kind\":\"position\",\"value\":\"7,8,0\"}," +
            "{\"object\":\"Body\",\"kind\":\"field\",\"component\":\"Rigidbody2D\",\"field\":\"m_Mass\",\"value\":\"3.5\"}";

        private static string OuterSpec(string changes)
        {
            return "{\"prefabPath\":\"" + OuterPath + "\",\"root\":{\"name\":\"Outer\"}," +
                "\"sprites\":[" + SpriteJson("other", OtherPng) + "]," +
                "\"instances\":[{\"name\":\"Inst\",\"prefab\":\"" + InnerPath + "\",\"posX\":2," +
                "\"changes\":[" + changes + "]}]}";
        }

        // Reads the outer prefab as it is on disk now, without building it again.
        private static Transform LoadInst()
        {
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(InnerPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(OuterPath, ImportAssetOptions.ForceUpdate);
            GameObject outer = AssetDatabase.LoadAssetAtPath<GameObject>(OuterPath);
            Assert.IsNotNull(outer, "outer prefab not found");
            Transform inst = outer.transform.Find("Inst");
            Assert.IsNotNull(inst, "instance not found");
            return inst;
        }

        private static Color Parse(string hex)
        {
            return PrefabSpecBuilder.ParseColor(hex, "test", "test");
        }

        private string BuildBoth(string innerJson, string outerJson)
        {
            string inner = WriteSpec("inner.spec.json", innerJson);
            string outer = WriteSpec("outer.spec.json", outerJson);
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);
            return outer;
        }

        private static string ModsText(PropertyModification[] mods)
        {
            StringBuilder sb = new StringBuilder();
            if (mods == null) return "(none)";
            for (int i = 0; i < mods.Length; i++)
            {
                Component c = mods[i].target as Component;
                GameObject g = mods[i].target as GameObject;
                string owner = c != null ? c.gameObject.name + "." + c.GetType().Name :
                    (g != null ? g.name : "?");
                sb.Append(owner).Append(' ').Append(mods[i].propertyPath).Append('=')
                    .Append(mods[i].value).Append("; ");
            }
            return sb.ToString();
        }

        // True when some override targets a component (or the object) named objectName inside the inner prefab.
        private static bool HasModOn(PropertyModification[] mods, string objectName)
        {
            if (mods == null) return false;
            for (int i = 0; i < mods.Length; i++)
            {
                Component c = mods[i].target as Component;
                GameObject g = mods[i].target as GameObject;
                string name = c != null ? c.gameObject.name : (g != null ? g.name : null);
                if (name == objectName) return true;
            }
            return false;
        }

        [Test]
        public void AllFiveKindsOfChange_AreAppliedAndReadBack()
        {
            BuildBoth(InnerSpec("#00FF00", "#0000FF", 1), OuterSpec(AllChanges));

            Transform inst = LoadInst();
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(inst.gameObject), "still a real instance");
            Assert.AreEqual(ChangedText, inst.Find("Label").GetComponent<TextMesh>().text, "text");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(OtherPng),
                inst.Find("Art").GetComponent<SpriteRenderer>().sprite, "sprite");
            Assert.AreEqual(Parse("#FF0000"), inst.Find("Art").GetComponent<SpriteRenderer>().color, "color");
            Assert.AreEqual(new Vector3(7f, 8f, 0f), inst.Find("Mover").localPosition, "position");
            Assert.AreEqual(3.5f, inst.Find("Body").GetComponent<Rigidbody2D>().mass, 0.0001f, "field");

            // They are real overrides, and only on what the spec changed.
            PropertyModification[] mods = PrefabUtility.GetPropertyModifications(inst.gameObject);
            string all = ModsText(mods);
            Assert.IsTrue(HasMod(mods, "m_Sprite"), "sprite override: " + all);
            Assert.IsTrue(HasMod(mods, "m_Mass"), "field override: " + all);
            Assert.IsTrue(HasMod(mods, "m_LocalPosition.x"), "position override: " + all);
            Assert.IsTrue(HasModOn(mods, "Art"), "Art is overridden: " + all);
            Assert.IsFalse(HasModOn(mods, "Plain"), "Plain has no override: " + all);
            Assert.AreEqual(Parse("#0000FF"), inst.Find("Plain").GetComponent<SpriteRenderer>().color,
                "an unchanged object keeps the inner value");
        }

        private static bool HasMod(PropertyModification[] mods, string path)
        {
            if (mods == null) return false;
            for (int i = 0; i < mods.Length; i++)
            {
                if (mods[i].propertyPath == path) return true;
            }
            return false;
        }

        [Test]
        public void InnerChange_ShowsThroughWithoutRebuildingTheOuterPrefab()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec("#00FF00", "#0000FF", 1));
            string outer = WriteSpec("outer.spec.json", OuterSpec(AllChanges));
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            // Change the inner prefab only. The outer spec is not built again.
            WriteSpec("inner.spec.json", InnerSpec("#111111", "#222222", 5));
            PrefabSpecBuilder.BuildSpecAt(inner);

            Transform inst = LoadInst();
            string mods = ModsText(PrefabUtility.GetPropertyModifications(inst.gameObject));
            Assert.AreEqual(Parse("#222222"), inst.Find("Plain").GetComponent<SpriteRenderer>().color,
                "an unchanged value follows the inner prefab. Overrides: " + mods);
            Assert.AreEqual(Parse("#FF0000"), inst.Find("Art").GetComponent<SpriteRenderer>().color,
                "the changed color stays. Overrides: " + mods);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(OtherPng),
                inst.Find("Art").GetComponent<SpriteRenderer>().sprite, "the changed sprite stays");
            Assert.AreEqual(new Vector3(7f, 8f, 0f), inst.Find("Mover").localPosition,
                "the changed position stays. Overrides: " + mods);
            Assert.AreEqual(3.5f, inst.Find("Body").GetComponent<Rigidbody2D>().mass, 0.0001f, "the field stays");
        }

        [Test]
        public void InnerChange_ShowsThroughWhereTheInstanceDidNotChange_AndChangedValuesStay()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec("#00FF00", "#0000FF", 1));
            string outer = WriteSpec("outer.spec.json", OuterSpec(AllChanges));
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            // Change the inner prefab: both colors and the position of Mover.
            WriteSpec("inner.spec.json", InnerSpec("#111111", "#222222", 5));
            PrefabSpecBuilder.BuildSpecAt(inner);

            // Before the outer rebuild, the unchanged value already follows.
            Assert.AreEqual(Parse("#222222"), LoadInst().Find("Plain").GetComponent<SpriteRenderer>().color,
                "follows the inner prefab before any outer rebuild");

            PrefabSpecBuilder.BuildSpecAt(outer);

            Transform inst = LoadInst();
            Assert.AreEqual(Parse("#FF0000"), inst.Find("Art").GetComponent<SpriteRenderer>().color,
                "the instance's changed color stays");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(OtherPng),
                inst.Find("Art").GetComponent<SpriteRenderer>().sprite, "the changed sprite stays");
            Assert.AreEqual(new Vector3(7f, 8f, 0f), inst.Find("Mover").localPosition, "the changed position stays");
            Assert.AreEqual(Parse("#222222"), inst.Find("Plain").GetComponent<SpriteRenderer>().color,
                "an unchanged value follows the inner prefab");
        }

        [Test]
        public void InnerPrefab_IsBuiltBeforeTheOuterOne_AndTheChangesApply()
        {
            string outer = WriteSpec("a_outer.spec.json", OuterSpec(AllChanges));
            string inner = WriteSpec("b_inner.spec.json", InnerSpec("#00FF00", "#0000FF", 1));

            string[] order = PrefabSpecBuilder.OrderSpecFiles(new[] { outer, inner });
            Assert.AreEqual(new[] { inner, outer }, order);

            // In the wrong order the outer spec stops: the inner prefab is not there yet.
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildSpecAt(outer));
            AssetDatabase.Refresh();
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(OuterPath), "no half prefab is saved");

            for (int i = 0; i < order.Length; i++) PrefabSpecBuilder.BuildSpecAt(order[i]);
            Assert.AreEqual(3.5f, LoadInst().Find("Body").GetComponent<Rigidbody2D>().mass, 0.0001f);
        }

        [Test]
        public void SecondBuild_WithoutSpecChange_LeavesFilesByteIdentical()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec("#00FF00", "#0000FF", 1));
            string outer = WriteSpec("outer.spec.json", OuterSpec(AllChanges));
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            byte[] innerBytes = File.ReadAllBytes(InnerPath);
            byte[] outerBytes = File.ReadAllBytes(OuterPath);
            DateTime outerTime = File.GetLastWriteTimeUtc(OuterPath);

            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);

            CollectionAssert.AreEqual(innerBytes, File.ReadAllBytes(InnerPath));
            CollectionAssert.AreEqual(outerBytes, File.ReadAllBytes(OuterPath));
            Assert.AreEqual(outerTime, File.GetLastWriteTimeUtc(OuterPath));
        }

        [Test]
        public void RemovingAChange_RevertsThatValueToTheInnerPrefabs()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec("#00FF00", "#0000FF", 1));
            string outer = WriteSpec("outer.spec.json", OuterSpec(AllChanges));
            PrefabSpecBuilder.BuildSpecAt(inner);
            PrefabSpecBuilder.BuildSpecAt(outer);
            Assert.AreEqual(Parse("#FF0000"), LoadInst().Find("Art").GetComponent<SpriteRenderer>().color);

            // Keep only the color change.
            WriteSpec("outer.spec.json",
                OuterSpec("{\"object\":\"Art\",\"kind\":\"color\",\"value\":\"#FF0000\"}"));
            PrefabSpecBuilder.BuildSpecAt(outer);

            Transform inst = LoadInst();
            Assert.AreEqual(Parse("#FF0000"), inst.Find("Art").GetComponent<SpriteRenderer>().color, "kept change");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(BasePng),
                inst.Find("Art").GetComponent<SpriteRenderer>().sprite, "sprite reverted");
            Assert.AreEqual(new Vector3(1f, 1f, 0f), inst.Find("Mover").localPosition, "position reverted");
            Assert.AreEqual(1f, inst.Find("Body").GetComponent<Rigidbody2D>().mass, 0.0001f, "field reverted");
            Assert.AreNotEqual(ChangedText, inst.Find("Label").GetComponent<TextMesh>().text, "text reverted");

            // Remove the last change too.
            WriteSpec("outer.spec.json", OuterSpec(""));
            PrefabSpecBuilder.BuildSpecAt(outer);
            Assert.AreEqual(Parse("#00FF00"), LoadInst().Find("Art").GetComponent<SpriteRenderer>().color);
            Assert.AreEqual(2f, LoadInst().localPosition.x, 0.0001f, "the instance's own position stays");
        }

        [Test]
        public void UnknownObject_StopsTheBuild_AndSavesNoPrefab()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec("#00FF00", "#0000FF", 1));
            string outer = WriteSpec("outer.spec.json",
                OuterSpec("{\"object\":\"Nope\",\"kind\":\"color\",\"value\":\"#FF0000\"}"));
            PrefabSpecBuilder.BuildSpecAt(inner);

            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildSpecAt(outer));
            AssetDatabase.Refresh();
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(OuterPath));
        }

        [Test]
        public void BadKind_AndRepeatedChange_StopTheBuild()
        {
            string inner = WriteSpec("inner.spec.json", InnerSpec("#00FF00", "#0000FF", 1));
            PrefabSpecBuilder.BuildSpecAt(inner);

            string badKind = WriteSpec("bad_kind.spec.json",
                OuterSpec("{\"object\":\"Art\",\"kind\":\"bogus\",\"value\":\"x\"}"));
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildSpecAt(badKind));

            string twice = WriteSpec("twice.spec.json", OuterSpec(
                "{\"object\":\"Art\",\"kind\":\"color\",\"value\":\"#FF0000\"}," +
                "{\"object\":\"Art\",\"kind\":\"color\",\"value\":\"#00FFFF\"}"));
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildSpecAt(twice));
        }

        [Test]
        public void SpecFile_ChangesAreReadFromJson()
        {
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(OuterSpec(AllChanges));
            Assert.AreEqual(5, spec.instances[0].changes.Length);
            Assert.AreEqual("Label", spec.instances[0].changes[0].@object);
            Assert.AreEqual("text", spec.instances[0].changes[0].kind);
            Assert.AreEqual("m_Mass", spec.instances[0].changes[4].field);
        }
    }
}
