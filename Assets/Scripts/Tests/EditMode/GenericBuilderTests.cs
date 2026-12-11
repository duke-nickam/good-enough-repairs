using System;
using System.Collections.Generic;
using System.IO;
using GoodEnoughRepairs.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>Tests of the generic rules of the prefab builder.</summary>
    public sealed class GenericBuilderTests
    {
        private const string LinkTestPrefab = "Assets/__GenericBuilderLinkTest.prefab";

        private sealed class SampleDouble : ISampleView
        {
            public readonly List<string> Log;
            public readonly string Name;
            public int LastSeed;
            public bool LastSubject;
            public string LastDialog;
            public IList<SampleValue> LastValues;
            public int Calls;

            public SampleDouble(string name, List<string> log)
            {
                Name = name;
                Log = log;
            }

            public void ShowSample(SampleRequest request)
            {
                Calls++;
                LastSeed = request.Seed;
                LastSubject = request.IsSubject;
                LastDialog = request.Dialog;
                LastValues = request.Values;
                Log.Add(Name);
            }

            public void CenterOn(Vector3 worldPoint)
            {
            }
        }

        private readonly List<GameObject> made = new List<GameObject>();
        private readonly List<string> tempDirs = new List<string>();

        private GameObject Make(string name)
        {
            GameObject go = new GameObject(name);
            made.Add(go);
            return go;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < made.Count; i++)
            {
                if (made[i] != null) UnityEngine.Object.DestroyImmediate(made[i]);
            }
            made.Clear();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LinkTestPrefab) != null)
            {
                AssetDatabase.DeleteAsset(LinkTestPrefab);
            }
            for (int i = 0; i < tempDirs.Count; i++)
            {
                if (Directory.Exists(tempDirs[i])) Directory.Delete(tempDirs[i], true);
            }
            tempDirs.Clear();
        }

        // ---- build order of specs

        private string MakeTempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ger_order_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            tempDirs.Add(dir);
            return dir;
        }

        // Writes a minimal spec file: it makes prefabName and links to each prefab in links.
        private static string WriteSpec(string dir, string fileName, string prefabName, params string[] links)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("{\"prefabPath\":\"Assets/__Order/").Append(prefabName).Append(".prefab\",");
            sb.Append("\"root\":{\"name\":\"").Append(prefabName).Append("\"},\"links\":[");
            for (int i = 0; i < links.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"owner\":\"").Append(prefabName).Append("\",\"component\":\"Transform\",");
                sb.Append("\"field\":\"f\",\"index\":-1,\"targetPrefab\":\"Assets/__Order/")
                    .Append(links[i]).Append(".prefab\",\"targetType\":\"GameObject\"}");
            }
            sb.Append("]}");
            string path = Path.Combine(dir, fileName).Replace('\\', '/');
            File.WriteAllText(path, sb.ToString());
            return path;
        }

        [Test]
        public void OrderSpecFiles_LinkedMakerComesFirst_EvenWhenItSortsLater()
        {
            string dir = MakeTempDir();
            string a = WriteSpec(dir, "a.spec.json", "Needs", "Maker");
            string b = WriteSpec(dir, "b.spec.json", "Maker");

            string[] order = PrefabSpecBuilder.OrderSpecFiles(new[] { a, b });

            Assert.AreEqual(new[] { b, a }, order);
        }

        [Test]
        public void OrderSpecFiles_NoLinks_KeepsPathOrder()
        {
            string dir = MakeTempDir();
            string c = WriteSpec(dir, "c.spec.json", "C");
            string a = WriteSpec(dir, "a.spec.json", "A");
            string b = WriteSpec(dir, "b.spec.json", "B");

            string[] order = PrefabSpecBuilder.OrderSpecFiles(new[] { c, a, b });

            Assert.AreEqual(new[] { a, b, c }, order);
        }

        [Test]
        public void OrderSpecFiles_MakerIsPulledOnlyAsFarAsNeeded()
        {
            string dir = MakeTempDir();
            string a = WriteSpec(dir, "a.spec.json", "A", "D");
            string b = WriteSpec(dir, "b.spec.json", "B");
            string c = WriteSpec(dir, "c.spec.json", "C");
            string d = WriteSpec(dir, "d.spec.json", "D");

            string[] order = PrefabSpecBuilder.OrderSpecFiles(new[] { a, b, c, d });

            Assert.AreEqual(new[] { d, a, b, c }, order);
        }

        [Test]
        public void OrderSpecFiles_LinkToPrefabNoSpecMakes_IsLeftToTheBuild()
        {
            string dir = MakeTempDir();
            string a = WriteSpec(dir, "a.spec.json", "A", "NobodyMakesThis");

            string[] order = PrefabSpecBuilder.OrderSpecFiles(new[] { a });

            Assert.AreEqual(new[] { a }, order);
        }

        [Test]
        public void OrderSpecFiles_LinkLoop_IsRefusedWithTheLoopInTheMessage()
        {
            string dir = MakeTempDir();
            string a = WriteSpec(dir, "a.spec.json", "A", "B");
            string b = WriteSpec(dir, "b.spec.json", "B", "A");

            InvalidOperationException e = Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.OrderSpecFiles(new[] { a, b }));

            StringAssert.Contains("loop", e.Message);
            StringAssert.Contains(a, e.Message);
            StringAssert.Contains(b, e.Message);
            StringAssert.Contains(" -> ", e.Message);
        }

        [Test]
        public void OrderSpecFiles_SpecLinkingToItsOwnPrefab_IsALoop()
        {
            string dir = MakeTempDir();
            string a = WriteSpec(dir, "a.spec.json", "A", "A");

            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.OrderSpecFiles(new[] { a }));
        }

        [Test]
        public void OrderSpecFiles_TwoSpecsMakingTheSamePrefab_IsRefused()
        {
            string dir = MakeTempDir();
            string a = WriteSpec(dir, "a.spec.json", "Same");
            string b = WriteSpec(dir, "b.spec.json", "Same");

            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.OrderSpecFiles(new[] { a, b }));
        }

        // ---- components found by type name

        [Test]
        public void FindComponentType_FindsUnityAndProjectTypesByName()
        {
            Assert.AreEqual(typeof(SpriteRenderer), PrefabSpecBuilder.FindComponentType("SpriteRenderer"));
            Assert.AreEqual(typeof(TextKeyView), PrefabSpecBuilder.FindComponentType("TextKeyView"));
            Assert.AreEqual(typeof(DayView), PrefabSpecBuilder.FindComponentType("DayView"));
        }

        [Test]
        public void FindComponentType_UnknownOrNotAComponent_IsNull()
        {
            Assert.IsNull(PrefabSpecBuilder.FindComponentType("NoSuchComponentAnywhere"));
            Assert.IsNull(PrefabSpecBuilder.FindComponentType("BalanceData"));
            Assert.IsNull(PrefabSpecBuilder.FindComponentType(""));
        }

        [Test]
        public void AddComponentByName_AddsByTypeName_AndOnlyOnce()
        {
            GameObject go = Make("A");
            PrefabSpecBuilder.AddComponentByName(go, "DayView", 0, "t");
            PrefabSpecBuilder.AddComponentByName(go, "DayView", 0, "t");
            Assert.AreEqual(1, go.GetComponents<DayView>().Length);
        }

        [Test]
        public void AddComponentByName_UnknownName_Throws()
        {
            GameObject go = Make("A");
            Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.AddComponentByName(go, "NoSuchComponentAnywhere", 0, "t"));
        }

        [Test]
        public void ApplyComponentList_RemovesProjectComponentsNotListed()
        {
            GameObject go = Make("A");
            go.AddComponent<CreditsView>();
            go.AddComponent<DayView>();
            SpecObject o = new SpecObject();
            o.name = "A";
            o.components = new[] { "DayView" };
            PrefabSpecBuilder.ApplyComponentList(go, o, "t");
            Assert.IsNull(go.GetComponent<CreditsView>());
            Assert.IsNotNull(go.GetComponent<DayView>());
        }

        [Test]
        public void ApplyComponentList_LeavesNonProjectComponentsAlone()
        {
            GameObject go = Make("A");
            go.AddComponent<SpriteRenderer>();
            go.AddComponent<CreditsView>();
            SpecObject o = new SpecObject();
            o.name = "A";
            o.components = new string[0];
            PrefabSpecBuilder.ApplyComponentList(go, o, "t");
            Assert.IsNotNull(go.GetComponent<SpriteRenderer>());
            Assert.IsNull(go.GetComponent<CreditsView>());
        }

        // ---- a link can point at a prefab file

        [Test]
        public void Link_TargetPrefab_PointsAtThePrefabFile()
        {
            GameObject source = new GameObject("LinkTarget");
            try
            {
                PrefabUtility.SaveAsPrefabAsset(source, LinkTestPrefab);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(LinkTestPrefab);
            Assert.IsNotNull(loaded);

            GameObject owner = Make("Owner");
            PartSpawner holder = owner.AddComponent<PartSpawner>();
            Dictionary<string, GameObject> map = new Dictionary<string, GameObject>();
            map["Owner"] = owner;

            SpecLink link = new SpecLink();
            link.owner = "Owner";
            link.component = "PartSpawner";
            link.field = "partPrefab";
            link.index = -1;
            link.targetPrefab = LinkTestPrefab;
            link.targetType = "GameObject";

            PrefabSpecBuilder.ApplyLink(link, map, "t");

            Assert.AreEqual(loaded, holder.partPrefab);
            Assert.IsTrue(EditorUtility.IsPersistent(holder.partPrefab), "the field holds the prefab asset");

            // Linking again changes nothing.
            PrefabSpecBuilder.ApplyLink(link, map, "t");
            Assert.AreEqual(loaded, holder.partPrefab);
        }

        [Test]
        public void Link_TargetPrefab_MissingFileOrBadPath_Throws()
        {
            GameObject owner = Make("Owner");
            owner.AddComponent<PartSpawner>();
            Dictionary<string, GameObject> map = new Dictionary<string, GameObject>();
            map["Owner"] = owner;

            SpecLink link = new SpecLink();
            link.owner = "Owner";
            link.component = "PartSpawner";
            link.field = "partPrefab";
            link.index = -1;
            link.targetType = "GameObject";

            link.targetPrefab = "Assets/__NoSuchPrefabAnywhere.prefab";
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.ApplyLink(link, map, "t"));

            link.targetPrefab = "Assets/NotAPrefab.png";
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.ApplyLink(link, map, "t"));
        }

        [Test]
        public void SpecFile_TargetPrefabIsReadFromJson()
        {
            string json = "{\"prefabPath\":\"Assets/X.prefab\",\"root\":{\"name\":\"X\"}," +
                "\"links\":[{\"owner\":\"X\",\"component\":\"C\",\"field\":\"f\",\"index\":-1," +
                "\"targetPrefab\":\"Assets/Y.prefab\",\"targetType\":\"GameObject\"}]}";
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(json);
            Assert.AreEqual("Assets/Y.prefab", spec.links[0].targetPrefab);
            Assert.AreEqual("GameObject", spec.links[0].targetType);
        }

        // ---- TextMeshPro text from a spec

        [Test]
        public void TmpText_BuildsTextMeshProWithWrapAndProjectFont()
        {
            GameObject go = Make("Line");
            SpecObject o = new SpecObject();
            o.name = "Line";
            o.textMeshPro = true;
            o.textWidth = 7.5f;
            o.textHeight = 0.8f;
            o.textSize = 0.22f;
            o.textAlign = "left";
            o.sortingOrder = 11;

            PrefabSpecBuilder.BuildTextElement(go, o, "t");

            TMPro.TextMeshPro tmp = go.GetComponent<TMPro.TextMeshPro>();
            Assert.IsNotNull(tmp);
            Assert.AreEqual(TMPro.TextWrappingModes.Normal, tmp.textWrappingMode);
            Assert.IsNotNull(TMPro.TMP_Settings.defaultFontAsset);
            Assert.AreSame(TMPro.TMP_Settings.defaultFontAsset, tmp.font);
            Assert.AreEqual(7.5f, tmp.rectTransform.sizeDelta.x, 0.0001f);
            Assert.AreEqual(0.8f, tmp.rectTransform.sizeDelta.y, 0.0001f);
            Assert.AreEqual(TMPro.TextAlignmentOptions.MidlineLeft, tmp.alignment);
            Assert.AreEqual(11, go.GetComponent<MeshRenderer>().sortingOrder);
            Assert.IsNull(go.GetComponent<TextKeyView>());
            Assert.IsNull(go.GetComponent<TextMesh>());
        }

        [Test]
        public void TmpText_BuildingAgain_ChangesNothing()
        {
            GameObject go = Make("Line");
            SpecObject o = new SpecObject();
            o.name = "Line";
            o.textMeshPro = true;
            o.textWidth = 4f;
            o.textHeight = 1f;
            PrefabSpecBuilder.BuildTextElement(go, o, "t");
            PrefabSpecBuilder.BuildTextElement(go, o, "t");
            Assert.AreEqual(1, go.GetComponents<TMPro.TextMeshPro>().Length);
        }

        [Test]
        public void TmpText_WithoutSize_Throws()
        {
            GameObject go = Make("Line");
            SpecObject o = new SpecObject();
            o.name = "Line";
            o.textMeshPro = true;
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildTextElement(go, o, "t"));
        }

        [Test]
        public void TmpText_WithTextKey_Throws()
        {
            GameObject go = Make("Line");
            SpecObject o = new SpecObject();
            o.name = "Line";
            o.textMeshPro = true;
            o.textWidth = 4f;
            o.textHeight = 1f;
            o.textKey = "credits";
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.BuildTextElement(go, o, "t"));
        }

        [Test]
        public void TextKey_StillBuildsTextMesh()
        {
            GameObject go = Make("Label");
            SpecObject o = new SpecObject();
            o.name = "Label";
            o.textKey = "credits";
            PrefabSpecBuilder.BuildTextElement(go, o, "t");
            Assert.IsNotNull(go.GetComponent<TextMesh>());
            Assert.IsNull(go.GetComponent<TMPro.TextMeshPro>());
        }

        [Test]
        public void SpecFile_TmpFieldsAreReadFromJson()
        {
            string json = "{\"prefabPath\":\"Assets/X.prefab\",\"root\":{\"name\":\"X\"}," +
                "\"objects\":[{\"name\":\"T\",\"textMeshPro\":true,\"textWidth\":7.5,\"textHeight\":0.8}]}";
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(json);
            Assert.IsTrue(spec.objects[0].textMeshPro);
            Assert.AreEqual(7.5f, spec.objects[0].textWidth, 0.0001f);
            Assert.AreEqual(0.8f, spec.objects[0].textHeight, 0.0001f);
        }

        // ---- station fields by name

        [Test]
        public void ConnectStationField_SetsComponentFieldByName()
        {
            GameObject stationGo = Make("Station");
            Component station = stationGo.AddComponent<StationView>();
            GameObject instance = Make("Ship");
            ShipView ship = instance.AddComponent<ShipView>();

            Assert.IsTrue(PrefabSpecBuilder.ConnectStationField(station, "bay1View", instance, "t"));
            Assert.AreSame(ship, ((StationView)station).bay1View);
            Assert.IsFalse(PrefabSpecBuilder.ConnectStationField(station, "bay1View", instance, "t"));
        }

        [Test]
        public void ConnectStationField_GameObjectField_GetsTheObject()
        {
            GameObject stationGo = Make("Station");
            Component station = stationGo.AddComponent<StationView>();
            GameObject instance = Make("Box");

            Assert.IsTrue(PrefabSpecBuilder.ConnectStationField(station, "bay2Empty", instance, "t"));
            Assert.AreSame(instance, ((StationView)station).bay2Empty);
        }

        [Test]
        public void ConnectStationField_MissingField_Throws()
        {
            GameObject stationGo = Make("Station");
            Component station = stationGo.AddComponent<StationView>();
            GameObject instance = Make("Ship");
            instance.AddComponent<ShipView>();
            Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.ConnectStationField(station, "noSuchField", instance, "t"));
        }

        [Test]
        public void ConnectStationField_InstanceWithoutTheComponent_Throws()
        {
            GameObject stationGo = Make("Station");
            Component station = stationGo.AddComponent<StationView>();
            GameObject instance = Make("Plain");
            Assert.Throws<InvalidOperationException>(
                () => PrefabSpecBuilder.ConnectStationField(station, "bay1View", instance, "t"));
        }

        [Test]
        public void SpecFile_StationFieldsAreReadFromJson()
        {
            string json = "{\"prefabPath\":\"Assets/X.prefab\",\"root\":{\"name\":\"X\"}," +
                "\"scene\":{\"path\":\"Assets/S.unity\",\"station_component\":\"MyStation\"," +
                "\"stationField\":\"someField\"," +
                "\"bays\":[{\"bay\":1,\"stationField\":\"f1\",\"station_component\":\"Other\"}]}}";
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(json);
            Assert.AreEqual("MyStation", spec.scene.station_component);
            Assert.AreEqual("someField", spec.scene.stationField);
            Assert.AreEqual("f1", spec.scene.bays[0].stationField);
            Assert.AreEqual("Other", spec.scene.bays[0].station_component);
        }

        // ---- part names and colors read by name

        [Test]
        public void PartIndex_ReadsEnumNames_InGameOrder()
        {
            PartType[] all = PartTypes.All;
            for (int i = 0; i < all.Length; i++)
            {
                Assert.AreEqual(i, SampleSupport.PartIndex(all[i].ToString()));
            }
            Assert.AreEqual(-1, SampleSupport.PartIndex("Bogus"));
            Assert.AreEqual(-1, SampleSupport.PartIndex("0"));
            Assert.AreEqual(-1, SampleSupport.PartIndex(""));
        }

        [Test]
        public void ParseColor_ReadsBarColorsByName_AnyCase()
        {
            Assert.AreEqual(BarColors.Below, PrefabSpecBuilder.ParseColor("below", "t", "o"));
            Assert.AreEqual(BarColors.Surplus, PrefabSpecBuilder.ParseColor("Surplus", "t", "o"));
            Assert.AreEqual(BarColors.Track, PrefabSpecBuilder.ParseColor("TRACK", "t", "o"));
            Assert.AreEqual(BarColors.Panel, PrefabSpecBuilder.ParseColor("panel", "t", "o"));
        }

        [Test]
        public void ParseColor_HexEmptyAndBad()
        {
            Assert.AreEqual(Color.white, PrefabSpecBuilder.ParseColor("", "t", "o"));
            Color red = PrefabSpecBuilder.ParseColor("#FF0000", "t", "o");
            Assert.AreEqual(1f, red.r, 0.001f);
            Assert.AreEqual(0f, red.g, 0.001f);
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.ParseColor("nocolor", "t", "o"));
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.ParseColor("#zzz", "t", "o"));
            // A static member of BarColors that is not a color is not a color name.
            Assert.Throws<InvalidOperationException>(() => PrefabSpecBuilder.ParseColor("ColorOf", "t", "o"));
        }

        // ---- samples reach the views through ISampleView

        [Test]
        public void ShowSamples_PassesOptions_SubjectsLast_OwnSeeds()
        {
            List<string> log = new List<string>();
            SampleDouble a = new SampleDouble("a", log);
            SampleDouble subject = new SampleDouble("subject", log);
            SampleDouble b = new SampleDouble("b", log);
            SampleValue[] values = { new SampleValue("Engine", 35), new SampleValue("Hull", 100) };

            PrefabSpecBuilder.ShowSamples(new ISampleView[] { a, subject, b },
                new ISampleView[] { subject }, "buy", values);

            Assert.AreEqual(new[] { "a", "b", "subject" }, log.ToArray());
            Assert.IsFalse(a.LastSubject);
            Assert.IsFalse(b.LastSubject);
            Assert.IsTrue(subject.LastSubject);
            Assert.AreEqual("buy", a.LastDialog);
            Assert.AreEqual("buy", subject.LastDialog);
            Assert.AreSame(values, a.LastValues);
            Assert.AreSame(values, subject.LastValues);
            Assert.AreEqual(2, a.LastSeed);
            Assert.AreEqual(3, b.LastSeed);
            Assert.AreEqual(1, subject.LastSeed);
            Assert.AreEqual(1, a.Calls);
            Assert.AreEqual(1, subject.Calls);
        }

        [Test]
        public void ShowSamples_EmptyDialog_StaysEmpty_TheGameMakesItRelease()
        {
            List<string> log = new List<string>();
            SampleDouble only = new SampleDouble("only", log);
            PrefabSpecBuilder.ShowSamples(new ISampleView[] { only }, new ISampleView[] { only }, "", null);
            Assert.AreEqual("", only.LastDialog);
            Assert.IsTrue(only.LastSubject);
            Assert.AreEqual(0, only.LastValues.Count);
            Assert.AreEqual("release", SampleSupport.Dialog(new SampleRequest(1, true, "", null)));
        }

        [Test]
        public void SampleSupport_Conditions_FollowPartOrder()
        {
            PartType[] all = PartTypes.All;
            SampleValue[] values = { new SampleValue(all[all.Length - 1].ToString(), 100), new SampleValue(all[0].ToString(), 35) };
            int[] conditions = SampleSupport.Conditions(new SampleRequest(1, true, "", values));
            Assert.AreEqual(all.Length, conditions.Length);
            Assert.AreEqual(35, conditions[0]);
            Assert.AreEqual(100, conditions[all.Length - 1]);
            for (int i = 1; i < all.Length - 1; i++) Assert.AreEqual(-1, conditions[i]);
        }

        // ---- the builder source names no game view

        [Test]
        public void BuilderSource_NamesNoGameViewAndNoDefaultField()
        {
            string path = PrefabSpecBuilder.BuilderSourceFile();
            if (!File.Exists(path)) Assert.Inconclusive("builder source not found: " + path);
            string text = File.ReadAllText(path);
            string[] banned =
            {
                "ShipView", "InventoryView", "WarningView", "CreditsView", "DayView", "DaySummaryView",
                "StationView", "HintView", "PartView", "PartSpawner", "PartLabelView",
                "bay1View", "bay2View", "bay3View", "partPrefab"
            };
            for (int i = 0; i < banned.Length; i++)
            {
                Assert.IsFalse(text.Contains(banned[i]), "the builder names " + banned[i]);
            }
        }
    }
}
