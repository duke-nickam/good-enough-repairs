using System;
using System.IO;
using GoodEnoughRepairs.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// Tests of prefab variants in specs (basePrefab and changes). Test prefabs and
    /// sprites are made in a test folder under Assets and the spec files in a temp
    /// folder; both are deleted afterwards. No game spec, prefab or scene is used.
    /// </summary>
    public sealed class PrefabVariantTests
    {
        private const string Folder = "Assets/__VariantTest";
        private const string BasePath = Folder + "/Base.prefab";
        private const string VariantPath = Folder + "/Variant.prefab";
        private const string BasePng = Folder + "/base.png";
        private const string OtherPng = Folder + "/other.png";
        private const string ChangedText = "Hello variant";

        private string specDir;

        [SetUp]
        public void SetUp()
        {
            CleanFolder();
            specDir = Path.Combine(Path.GetTempPath(), "ger_variant_" + Guid.NewGuid().ToString("N"));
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

        private static string BaseSpec(string artColor, string plainColor, int moverY)
        {
            return "{\"prefabPath\":\"" + BasePath + "\",\"root\":{\"name\":\"Base\"}," +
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

        private static string VariantSpec(string changes)
        {
            return VariantSpecOf(BasePath, VariantPath, changes);
        }

        private static string VariantSpecOf(string basePath, string variantPath, string changes)
        {
            return "{\"prefabPath\":\"" + variantPath + "\",\"basePrefab\":\"" + basePath +
                "\",\"root\":{\"name\":\"Variant\"}," +
                "\"sprites\":[" + SpriteJson("other", OtherPng) + "]," +
                "\"changes\":[" + changes + "]}";
        }

        // Reads the variant as it is on disk now, without building it again.
        private static GameObject LoadVariant()
        {
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(BasePath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(VariantPath, ImportAssetOptions.ForceUpdate);
            GameObject variant = AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath);
            Assert.IsNotNull(variant, "variant prefab not found");
            return variant;
        }

        private static Color Parse(string hex)
        {
            return PrefabSpecBuilder.ParseColor(hex, "test", "test");
        }

        private void BuildBoth(string baseJson, string variantJson, out string basePath, out string variantPath)
        {
            basePath = WriteSpec("base.spec.json", baseJson);
            variantPath = WriteSpec("variant.spec.json", variantJson);
            PrefabSpecBuilder.BuildSpecAt(basePath);
            PrefabSpecBuilder.BuildSpecAt(variantPath);
        }

        [Test]
        public void Variant_IsARealVariantOfItsBase_WithItsOwnChanges()
        {
            string b, v;
            BuildBoth(BaseSpec("#00FF00", "#0000FF", 1), VariantSpec(AllChanges), out b, out v);

            GameObject variant = LoadVariant();
            Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(variant), "a variant");
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(variant);
            Assert.IsNotNull(source, "has a base");
            Assert.AreEqual(BasePath, AssetDatabase.GetAssetPath(source), "the base is the named prefab");
            Assert.AreEqual("Variant", variant.name);

            Assert.AreEqual(ChangedText, variant.transform.Find("Label").GetComponent<TextMesh>().text, "text");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(OtherPng),
                variant.transform.Find("Art").GetComponent<SpriteRenderer>().sprite, "sprite");
            Assert.AreEqual(Parse("#FF0000"),
                variant.transform.Find("Art").GetComponent<SpriteRenderer>().color, "color");
            Assert.AreEqual(new Vector3(7f, 8f, 0f), variant.transform.Find("Mover").localPosition, "position");
            Assert.AreEqual(3.5f, variant.transform.Find("Body").GetComponent<Rigidbody2D>().mass, 0.0001f, "field");
            Assert.AreEqual(Parse("#0000FF"),
                variant.transform.Find("Plain").GetComponent<SpriteRenderer>().color, "unchanged follows the base");
        }

        [Test]
        public void BaseChange_ShowsInTheVariant_WhereTheVariantDidNotChange()
        {
            string b, v;
            BuildBoth(BaseSpec("#00FF00", "#0000FF", 1), VariantSpec(AllChanges), out b, out v);

            // Change the base only. The variant spec is not built again.
            WriteSpec("base.spec.json", BaseSpec("#111111", "#222222", 5));
            PrefabSpecBuilder.BuildSpecAt(b);

            GameObject variant = LoadVariant();
            Assert.AreEqual(Parse("#222222"),
                variant.transform.Find("Plain").GetComponent<SpriteRenderer>().color,
                "an unchanged value follows the base");
        }

        [Test]
        public void VariantValues_StayWhenTheBaseChanges()
        {
            string b, v;
            BuildBoth(BaseSpec("#00FF00", "#0000FF", 1), VariantSpec(AllChanges), out b, out v);

            WriteSpec("base.spec.json", BaseSpec("#111111", "#222222", 5));
            PrefabSpecBuilder.BuildSpecAt(b);

            GameObject variant = LoadVariant();
            Assert.AreEqual(Parse("#FF0000"),
                variant.transform.Find("Art").GetComponent<SpriteRenderer>().color, "color stays");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(OtherPng),
                variant.transform.Find("Art").GetComponent<SpriteRenderer>().sprite, "sprite stays");
            Assert.AreEqual(new Vector3(7f, 8f, 0f), variant.transform.Find("Mover").localPosition, "position stays");
            Assert.AreEqual(3.5f, variant.transform.Find("Body").GetComponent<Rigidbody2D>().mass, 0.0001f, "field stays");
            Assert.AreEqual(ChangedText, variant.transform.Find("Label").GetComponent<TextMesh>().text, "text stays");
        }

        [Test]
        public void VariantValue_EqualToTheBase_StaysWhenTheBaseChanges()
        {
            string b, v;
            // The variant sets Plain to the very color the base has now.
            BuildBoth(BaseSpec("#00FF00", "#0000FF", 1),
                VariantSpec("{\"object\":\"Plain\",\"kind\":\"color\",\"value\":\"#0000FF\"}"), out b, out v);

            WriteSpec("base.spec.json", BaseSpec("#00FF00", "#222222", 1));
            PrefabSpecBuilder.BuildSpecAt(b);

            Assert.AreEqual(Parse("#0000FF"),
                LoadVariant().transform.Find("Plain").GetComponent<SpriteRenderer>().color,
                "the variant's own value stays, also when it equaled the base's");
        }

        [Test]
        public void RemovingAChange_GivesTheValueBackToTheBase()
        {
            string b, v;
            BuildBoth(BaseSpec("#00FF00", "#0000FF", 1), VariantSpec(AllChanges), out b, out v);

            WriteSpec("variant.spec.json",
                VariantSpec("{\"object\":\"Art\",\"kind\":\"color\",\"value\":\"#FF0000\"}"));
            PrefabSpecBuilder.BuildSpecAt(v);

            GameObject variant = LoadVariant();
            Assert.AreEqual(Parse("#FF0000"),
                variant.transform.Find("Art").GetComponent<SpriteRenderer>().color, "kept change");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(BasePng),
                variant.transform.Find("Art").GetComponent<SpriteRenderer>().sprite, "sprite back to the base");
            Assert.AreEqual(new Vector3(1f, 1f, 0f), variant.transform.Find("Mover").localPosition, "position back");
            Assert.AreEqual(1f, variant.transform.Find("Body").GetComponent<Rigidbody2D>().mass, 0.0001f, "field back");
            Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(variant), "still a variant");
        }

        [Test]
        public void BaseIsBuiltBeforeItsVariant_AlsoWhenTheVariantPathSortsFirst()
        {
            string variant = WriteSpec("a_variant.spec.json", VariantSpec(AllChanges));
            string baseSpec = WriteSpec("b_base.spec.json", BaseSpec("#00FF00", "#0000FF", 1));

            string[] order = PrefabSpecBuilder.OrderSpecFiles(new[] { variant, baseSpec });
            Assert.AreEqual(new[] { baseSpec, variant }, order);
            order = PrefabSpecBuilder.OrderSpecFiles(new[] { baseSpec, variant });
            Assert.AreEqual(new[] { baseSpec, variant }, order);

            // In the wrong order the variant spec stops: the base is not there yet.
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildSpecAt(variant));
            AssetDatabase.Refresh();
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath), "no half prefab is saved");

            string[] ordered = PrefabSpecBuilder.OrderSpecFiles(new[] { variant, baseSpec });
            for (int i = 0; i < ordered.Length; i++) PrefabSpecBuilder.BuildSpecAt(ordered[i]);
            Assert.AreEqual(3.5f, LoadVariant().transform.Find("Body").GetComponent<Rigidbody2D>().mass, 0.0001f);
        }

        [Test]
        public void SecondBuild_WithoutSpecChange_ChangesNothing()
        {
            string b, v;
            BuildBoth(BaseSpec("#00FF00", "#0000FF", 1), VariantSpec(AllChanges), out b, out v);

            byte[] baseBytes = File.ReadAllBytes(BasePath);
            byte[] variantBytes = File.ReadAllBytes(VariantPath);
            DateTime baseTime = File.GetLastWriteTimeUtc(BasePath);
            DateTime variantTime = File.GetLastWriteTimeUtc(VariantPath);

            PrefabSpecBuilder.BuildSpecAt(b);
            PrefabSpecBuilder.BuildSpecAt(v);

            CollectionAssert.AreEqual(baseBytes, File.ReadAllBytes(BasePath));
            CollectionAssert.AreEqual(variantBytes, File.ReadAllBytes(VariantPath));
            Assert.AreEqual(baseTime, File.GetLastWriteTimeUtc(BasePath));
            Assert.AreEqual(variantTime, File.GetLastWriteTimeUtc(VariantPath));
        }

        [Test]
        public void MissingBase_StopsTheBuild_AndNamesTheBase()
        {
            string v = WriteSpec("variant.spec.json", VariantSpec(AllChanges));
            InvalidOperationException e = Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.BuildSpecAt(v));
            StringAssert.Contains(BasePath, e.Message);
            StringAssert.Contains(v, e.Message);

            // The order step lets it pass (the file may exist): the build is what stops.
            Assert.DoesNotThrow(() => PrefabSpecBuilder.OrderSpecFiles(new[] { v }));
        }

        [Test]
        public void LoopBetweenVariants_IsRefusedWithTheLoopInTheMessage()
        {
            string otherPath = Folder + "/Other.prefab";
            string a = WriteSpec("a.spec.json", VariantSpecOf(otherPath, VariantPath, AllChanges));
            string b = WriteSpec("b.spec.json", VariantSpecOf(VariantPath, otherPath, AllChanges));

            InvalidOperationException e = Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.OrderSpecFiles(new[] { a, b }));
            StringAssert.Contains("loop", e.Message);
            StringAssert.Contains(a, e.Message);
            StringAssert.Contains(b, e.Message);
        }

        [Test]
        public void VariantSpec_WithObjects_OrWithoutBase_StopsTheBuild()
        {
            string b = WriteSpec("base.spec.json", BaseSpec("#00FF00", "#0000FF", 1));
            PrefabSpecBuilder.BuildSpecAt(b);

            string withObjects = WriteSpec("objects.spec.json",
                "{\"prefabPath\":\"" + VariantPath + "\",\"basePrefab\":\"" + BasePath +
                "\",\"root\":{\"name\":\"Variant\"},\"objects\":[{\"name\":\"Extra\"}]}");
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildSpecAt(withObjects));

            string noBase = WriteSpec("nobase.spec.json",
                "{\"prefabPath\":\"" + VariantPath + "\",\"root\":{\"name\":\"Variant\"}," +
                "\"changes\":[{\"object\":\"Art\",\"kind\":\"color\",\"value\":\"#FF0000\"}]}");
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildSpecAt(noBase));
            AssetDatabase.Refresh();
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath), "nothing was saved");
        }

        [Test]
        public void SpecFile_BasePrefabAndChangesAreReadFromJson()
        {
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(VariantSpec(AllChanges));
            Assert.AreEqual(BasePath, spec.basePrefab);
            Assert.AreEqual(5, spec.changes.Length);
            Assert.AreEqual("Label", spec.changes[0].@object);
            Assert.AreEqual("m_Mass", spec.changes[4].field);
        }
    }
}
