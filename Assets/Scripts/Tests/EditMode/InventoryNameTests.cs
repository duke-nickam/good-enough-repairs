using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    public sealed class InventoryNameTests
    {
        [Serializable]
        private sealed class UiEntry
        {
            public string key = "";
            public string text = "";
        }

        [Serializable]
        private sealed class UiFile
        {
            public UiEntry[] entries = new UiEntry[0];
        }

        private GameObject root;
        private InventoryView view;
        private PartLabelView[] labels;
        private Run run;
        private GameDataAsset asset;
        private UiFile uiFile;

        private static string ReadData(string relative)
        {
            return File.ReadAllText(Path.Combine(Application.dataPath, relative));
        }

        private static TextAsset Text(string relative)
        {
            return new TextAsset(ReadData(relative));
        }

        [SetUp]
        public void SetUp()
        {
            string json = ReadData("GameData/balance.json");
            string error;
            BalanceData balance = BalanceLoader.Parse(json, out error);
            Assert.IsNotNull(balance, error);

            // Content is loaded from the real files here, never from hidden global state.
            asset = ScriptableObject.CreateInstance<GameDataAsset>();
            asset.balance = Text("GameData/balance.json");
            asset.dayBriefs = Text("GameData/content/day_briefs.json");
            asset.mechanicLines = Text("GameData/content/mechanic_lines.json");
            asset.partCatalog = Text("GameData/content/part_catalog.json");
            asset.uiText = Text("GameData/content/ui_text.json");
            ContentData content = ContentLoader.Load(asset);
            TextKeyView.SetShared(content);

            uiFile = JsonUtility.FromJson<UiFile>(ReadData("GameData/content/ui_text.json"));
            Assert.IsNotNull(uiFile);

            run = RunFactory.Create(balance, content, 1);

            root = new GameObject("InventoryNameTests");
            view = root.AddComponent<InventoryView>();
            labels = new PartLabelView[view.slots.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                GameObject g = new GameObject("Name" + i);
                g.transform.SetParent(root.transform);
                labels[i] = g.AddComponent<PartLabelView>();
                view.slots[i].nameLabel = labels[i];
            }
            view.Bind(run.Moves, balance);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(root);
            TextKeyView.SetShared(null);
            if (asset != null) UnityEngine.Object.DestroyImmediate(asset);
        }

        // The literal text of the ui_text.json entry, read straight from the file.
        private string Literal(string key)
        {
            for (int i = 0; i < uiFile.entries.Length; i++)
            {
                if (uiFile.entries[i].key == key) return uiFile.entries[i].text;
            }
            Assert.Fail("Missing ui_text key " + key);
            return "";
        }

        private static string NameKey(PartType type)
        {
            return "part_" + PartTypes.Key(type);
        }

        private void Put(PartType type, int condition)
        {
            int slot;
            Assert.IsTrue(run.Moves.Inventory.TryAdd(new Part(type, condition), out slot));
            view.Refresh();
        }

        [Test]
        public void FilledSlotShowsPartName()
        {
            Put(PartType.Engine, 50);
            Assert.AreEqual("Engine", Literal(NameKey(PartType.Engine)));
            Assert.AreEqual(Literal(NameKey(PartType.Engine)), labels[0].ShownText);
            Assert.IsNotEmpty(labels[0].ShownText);
        }

        [Test]
        public void EmptySlotShowsNoName()
        {
            Put(PartType.Engine, 50);
            Assert.AreEqual("", labels[1].ShownText);
            Assert.AreEqual("", labels[9].ShownText);
        }

        [Test]
        public void SwapChangesNames()
        {
            Put(PartType.Engine, 50);
            Put(PartType.Thruster, 60);
            string engine = Literal(NameKey(PartType.Engine));
            string thruster = Literal(NameKey(PartType.Thruster));
            Assert.AreNotEqual(engine, thruster);
            Assert.AreEqual(engine, labels[0].ShownText);
            Assert.AreEqual(thruster, labels[1].ShownText);
            run.Moves.Move(PartSlot.InInventory(0), PartSlot.InInventory(1));
            Assert.AreEqual(thruster, labels[0].ShownText);
            Assert.AreEqual(engine, labels[1].ShownText);
        }

        [Test]
        public void BinClearsName()
        {
            Put(PartType.Engine, 50);
            Assert.IsNotEmpty(labels[0].ShownText);
            run.Moves.Bin(PartSlot.InInventory(0));
            Assert.AreEqual("", labels[0].ShownText);
        }
    }
}
