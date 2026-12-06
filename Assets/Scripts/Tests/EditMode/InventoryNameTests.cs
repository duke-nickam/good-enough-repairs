using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    /// <summary>
    /// The name of a stored part is shown by its Part object (made by the
    /// PartSpawner). A filled slot shows its name, an empty one shows none.
    /// </summary>
    public sealed class InventoryNameTests
    {
        [System.Serializable]
        private sealed class UiEntry
        {
            public string key = "";
            public string text = "";
        }

        [System.Serializable]
        private sealed class UiFile
        {
            public UiEntry[] entries = new UiEntry[0];
        }

        private GameObject root;
        private GameObject template;
        private InventoryView view;
        private PartSpawner spawner;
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
            for (int i = 0; i < view.slots.Length; i++)
            {
                GameObject anchor = new GameObject("Anchor" + i);
                anchor.transform.SetParent(root.transform);
                view.slots[i].partAnchor = anchor.transform;
            }

            // A Part template that stands in for the Part prefab.
            template = new GameObject("PartTemplate");
            PartView pv = template.AddComponent<PartView>();
            GameObject label = new GameObject("Name");
            label.transform.SetParent(template.transform);
            pv.nameLabel = label.AddComponent<PartLabelView>();

            spawner = root.AddComponent<PartSpawner>();
            spawner.partPrefab = template;

            view.Bind(run.Moves, balance);
            spawner.Bind(run, view);
        }

        [TearDown]
        public void TearDown()
        {
            if (spawner != null) spawner.Unbind();
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(template);
            TextKeyView.SetShared(null);
            if (asset != null) Object.DestroyImmediate(asset);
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

        // The name shown in a slot: its Part object's name, or "" for an empty slot.
        private string NameAt(int slot)
        {
            PartView pv = view.PartViewAt(slot);
            if (pv == null || pv.nameLabel == null) return "";
            return pv.nameLabel.ShownText;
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
            Assert.AreEqual(Literal(NameKey(PartType.Engine)), NameAt(0));
            Assert.IsNotEmpty(NameAt(0));
        }

        [Test]
        public void EmptySlotShowsNoName()
        {
            Put(PartType.Engine, 50);
            Assert.AreEqual("", NameAt(1));
            Assert.AreEqual("", NameAt(9));
            Assert.IsNull(view.PartViewAt(1));
        }

        [Test]
        public void SwapChangesNames()
        {
            Put(PartType.Engine, 50);
            Put(PartType.Thruster, 60);
            string engine = Literal(NameKey(PartType.Engine));
            string thruster = Literal(NameKey(PartType.Thruster));
            Assert.AreNotEqual(engine, thruster);
            Assert.AreEqual(engine, NameAt(0));
            Assert.AreEqual(thruster, NameAt(1));
            run.Moves.Move(PartSlot.InInventory(0), PartSlot.InInventory(1));
            Assert.AreEqual(thruster, NameAt(0));
            Assert.AreEqual(engine, NameAt(1));
        }

        [Test]
        public void BinClearsName()
        {
            Put(PartType.Engine, 50);
            Assert.IsNotEmpty(NameAt(0));
            run.Moves.Bin(PartSlot.InInventory(0));
            Assert.AreEqual("", NameAt(0));
            Assert.IsNull(view.PartViewAt(0));
        }
    }
}
