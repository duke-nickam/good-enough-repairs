using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs.Tests
{
    public sealed class InventoryNameTests
    {
        private GameObject root;
        private InventoryView view;
        private PartLabelView[] labels;
        private Run run;

        [SetUp]
        public void SetUp()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "GameData/balance.json"));
            string error;
            BalanceData balance = BalanceLoader.Parse(json, out error);
            Assert.IsNotNull(balance, error);
            run = RunFactory.Create(balance, TextKeyView.Shared, 1);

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
            Object.DestroyImmediate(root);
        }

        private static string NameOf(PartType type)
        {
            return TextKeyView.Shared.Text("part_" + PartTypes.Key(type));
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
            Assert.AreEqual(NameOf(PartType.Engine), labels[0].ShownText);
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
            Assert.AreNotEqual(NameOf(PartType.Engine), NameOf(PartType.Thruster));
            run.Moves.Move(PartSlot.InInventory(0), PartSlot.InInventory(1));
            Assert.AreEqual(NameOf(PartType.Thruster), labels[0].ShownText);
            Assert.AreEqual(NameOf(PartType.Engine), labels[1].ShownText);
        }

        [Test]
        public void BinClearsName()
        {
            Put(PartType.Engine, 50);
            run.Moves.Bin(PartSlot.InInventory(0));
            Assert.AreEqual("", labels[0].ShownText);
        }
    }
}
