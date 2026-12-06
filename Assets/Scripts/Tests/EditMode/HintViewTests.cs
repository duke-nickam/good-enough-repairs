using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace GoodEnoughRepairs
{
    public class HintViewTests
    {
        private GameObject go;
        private HintView view;
        private TextMeshPro text;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("HintViewTest");
            text = go.AddComponent<TextMeshPro>();
            view = go.AddComponent<HintView>();
            view.lineText = text;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
        }

        [Test]
        public void ShowLine_AppearsInTextMeshPro()
        {
            view.ShowLine("Try the spare engine.");
            Assert.AreEqual("Try the spare engine.", text.text);
            Assert.IsTrue(go.activeSelf);
        }

        [Test]
        public void ShowLine_Null_GivesEmptyText()
        {
            view.ShowLine(null);
            Assert.AreEqual("", text.text);
        }

        [Test]
        public void Unbind_ClearsTextAndHides()
        {
            view.ShowLine("A line.");
            view.Unbind();
            Assert.AreEqual("", text.text);
            Assert.IsFalse(go.activeSelf);
        }

        [Test]
        public void Unbind_ClearsTheMarkOnTheSpawner()
        {
            GameObject spawnerGo = new GameObject("SpawnerTest");
            try
            {
                PartSpawner spawner = spawnerGo.AddComponent<PartSpawner>();
                view.spawner = spawner;
                spawner.Mark(new Part(PartType.Engine, 50));
                Assert.IsNotNull(spawner.MarkedPart);

                view.Unbind();

                Assert.IsNull(spawner.MarkedPart);
            }
            finally
            {
                Object.DestroyImmediate(spawnerGo);
            }
        }

        [Test]
        public void LongestLine_PicksTheLongestFallbackHint()
        {
            MechanicLinesFile file = new MechanicLinesFile();
            file.moments = new MomentLines();
            file.moments.fallback_hint = new[] { "Short.", "A much longer fallback line here.", "Medium line." };
            ContentData content = new ContentData(file, null, null);
            Assert.AreEqual("A much longer fallback line here.", content.LongestLine(MomentKeys.FallbackHint));
            Assert.AreEqual("", content.LongestLine("no_such_moment"));
            Assert.AreEqual("", ContentData.Empty().LongestLine(MomentKeys.FallbackHint));
        }

        [Test]
        public void ShowSample_ShowsTheLongestFallbackHint()
        {
            BalanceData balance = EditorTools.PrefabSpecBuilder.LoadBalance();
            if (balance == null) Assert.Inconclusive("balance.json could not be loaded");

            MechanicLinesFile file = new MechanicLinesFile();
            file.moments = new MomentLines();
            file.moments.fallback_hint = new[] { "Short.", "The longest fallback hint of them all.", "Mid line." };
            ContentData content = new ContentData(file, null, null);
            Run run = RunFactory.Create(balance, content, 1);

            view.ShowSample(run, balance, true, "release", null);

            Assert.AreEqual("The longest fallback hint of them all.", text.text);
            Assert.IsTrue(go.activeSelf);
        }
    }
}
