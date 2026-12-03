using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs
{
    public class HintViewTests
    {
        private GameObject go;
        private HintView view;
        private TextMesh text;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("HintViewTest");
            text = go.AddComponent<TextMesh>();
            view = go.AddComponent<HintView>();
            view.lineText = text;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
        }

        [Test]
        public void ShowLine_AppearsInTextMesh()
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
    }
}
