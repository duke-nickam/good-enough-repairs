using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace GoodEnoughRepairs
{
    public sealed class FallbackHintTests
    {
        private const string HintLine = "Spare line from the test content.";
        private const int MaxSeedsToTry = 50;

        private sealed class Rig
        {
            public Run Run;
            public Ship A;
            public Ship B;
            public Ship C;
            public int Start;
            public readonly List<FallbackHintInfo> Hints = new List<FallbackHintInfo>();
        }

        private static Rig NewRig()
        {
            return NewRig(1);
        }

        private static Rig NewRig(int seed)
        {
            string path = Path.Combine(Application.dataPath, "GameData/balance.json");
            string error;
            BalanceData balance = BalanceLoader.Parse(File.ReadAllText(path), out error);
            Assert.IsNotNull(balance, error);

            // Exactly 3 ships a day, so a release docks no new ship.
            for (int i = 0; i < balance.days.Length; i++)
            {
                if (balance.days[i] != null) balance.days[i].ships = 3;
            }

            MechanicLinesFile lines = new MechanicLinesFile
            {
                moments = new MomentLines { fallback_hint = new[] { HintLine } }
            };
            ContentData content = new ContentData(lines, null, null);

            Rig rig = new Rig();
            rig.Run = RunFactory.Create(balance, content, seed);
            rig.Run.FallbackHint += h => rig.Hints.Add(h);
            Assert.IsTrue(rig.Run.StartDay().Success);
            Assert.IsTrue(rig.Run.Bays.IsFull);
            rig.A = rig.Run.Bays.GetShip(0);
            rig.B = rig.Run.Bays.GetShip(1);
            rig.C = rig.Run.Bays.GetShip(2);
            rig.Start = rig.Run.Credits;
            return rig;
        }

        // A rig where at least two docked ships have different required levels.
        private static Rig NewMixedRig()
        {
            for (int seed = 1; seed <= MaxSeedsToTry; seed++)
            {
                Rig rig = NewRig(seed);
                if (rig.A.RequiredLevel != rig.B.RequiredLevel ||
                    rig.A.RequiredLevel != rig.C.RequiredLevel) return rig;
            }
            Assert.Fail("No seed gives ships with different required levels.");
            return null;
        }

        // Splits the three ships into the lowest level, the highest level and the third.
        private static void PickShips(Rig rig, out Ship lo, out Ship hi, out Ship third)
        {
            Ship[] ships = { rig.A, rig.B, rig.C };
            lo = ships[0];
            hi = ships[0];
            for (int i = 1; i < ships.Length; i++)
            {
                if (ships[i].RequiredLevel < lo.RequiredLevel) lo = ships[i];
                if (ships[i].RequiredLevel > hi.RequiredLevel) hi = ships[i];
            }
            third = null;
            for (int i = 0; i < ships.Length; i++)
            {
                if (ships[i] != lo && ships[i] != hi) third = ships[i];
            }
            Assert.IsNotNull(third);
        }

        // Test setup only: sets a part without any command or event.
        private static void SetPart(Ship ship, PartType type, Part part)
        {
            MethodInfo m = typeof(Ship).GetMethod("SetPart", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(m);
            m.Invoke(ship, new object[] { type, part });
        }

        // Every slot exactly at the ship's required level: nothing to move.
        private static void Neutralize(Ship ship)
        {
            PartType[] types = PartTypes.All;
            for (int i = 0; i < types.Length; i++)
            {
                SetPart(ship, types[i], new Part(types[i], ship.RequiredLevel));
            }
        }

        private static void Empty(Ship ship)
        {
            PartType[] types = PartTypes.All;
            for (int i = 0; i < types.Length; i++) SetPart(ship, types[i], null);
        }

        // Ship C has a weak thruster and the inventory holds a good thruster.
        private static Part SetUpInventoryFix(Rig rig)
        {
            Neutralize(rig.B);
            Neutralize(rig.C);
            SetPart(rig.C, PartType.Thruster, new Part(PartType.Thruster, 0));
            Part spare = new Part(PartType.Thruster, 100);
            int slot;
            Assert.IsTrue(rig.Run.Inventory.TryAdd(spare, out slot));
            return spare;
        }

        // Releases a ship with empty slots: the penalty fills make credits drop.
        private static void DropByRelease(Rig rig, Ship ship)
        {
            Empty(ship);
            rig.Run.Release(ship);
            Assert.Less(rig.Run.Credits, rig.Start);
        }

        // Buys a part for a weak slot: credits drop by the price.
        private static void DropByBuy(Rig rig, Ship ship)
        {
            SetPart(ship, PartType.Thruster, new Part(PartType.Thruster, 0));
            int before = rig.Run.Credits;
            rig.Run.Buy(ship, PartType.Thruster);
            Assert.Less(rig.Run.Credits, before);
        }

        private static void AssertReal(Rig rig, FallbackHintInfo hint)
        {
            Assert.IsNotNull(hint.Part);
            if (hint.IsInventory)
            {
                Assert.AreSame(hint.Part, rig.Run.Inventory.GetPart(hint.InventoryIndex));
                return;
            }
            Assert.AreSame(hint.Part, hint.Ship.GetPart(hint.PartType));
            bool docked = false;
            for (int b = 0; b < rig.Run.Bays.BayCount; b++)
            {
                if (rig.Run.Bays.GetShip(b) == hint.Ship) docked = true;
            }
            Assert.IsTrue(docked);
        }

        [Test]
        public void HintFiresOnceOnFirstDrop()
        {
            Rig rig = NewRig();
            SetUpInventoryFix(rig);

            DropByRelease(rig, rig.A);
            Assert.AreEqual(1, rig.Hints.Count);
            Assert.AreEqual(HintLine, rig.Hints[0].Line);
            Assert.IsTrue(rig.Run.HintFired);

            DropByBuy(rig, rig.B);
            Assert.AreEqual(1, rig.Hints.Count);
        }

        [Test]
        public void NoHintAfterMovingAPartBetweenShips()
        {
            Rig rig = NewRig();
            MoveResult moved = rig.Run.Move(
                PartSlot.OnShip(rig.A, PartType.Engine), PartSlot.OnShip(rig.B, PartType.Engine));
            Assert.IsTrue(moved.Success);
            Assert.IsTrue(rig.Run.PartsMovedBetweenShips);

            SetUpInventoryFix(rig);
            DropByRelease(rig, rig.A);
            Assert.AreEqual(0, rig.Hints.Count);
            Assert.IsFalse(rig.Run.HintFired);
        }

        [Test]
        public void NoHintWithoutADropBelowTheStartBalance()
        {
            Rig rig = NewRig();
            SetUpInventoryFix(rig);

            rig.Run.Bin(PartSlot.OnShip(rig.B, PartType.Engine));
            Assert.GreaterOrEqual(rig.Run.Credits, rig.Start);
            Assert.AreEqual(0, rig.Hints.Count);
        }

        [Test]
        public void SurplusPartWhoseSwapBreaksItsOwnShipIsNeverMarked()
        {
            Rig rig = NewRig();
            Neutralize(rig.B);
            Neutralize(rig.C);
            // B holds a surplus engine, C a weak one. Swapping would leave B weak.
            SetPart(rig.B, PartType.Engine, new Part(PartType.Engine, 100));
            SetPart(rig.C, PartType.Engine, new Part(PartType.Engine, 0));

            DropByRelease(rig, rig.A);
            Assert.AreEqual(0, rig.Hints.Count);
            Assert.IsFalse(rig.Run.HintFired);
        }

        [Test]
        public void InventoryPartThatPassesAnotherShipsWeakSlotIsMarked()
        {
            Rig rig = NewRig();
            Part spare = SetUpInventoryFix(rig);

            DropByRelease(rig, rig.A);
            Assert.AreEqual(1, rig.Hints.Count);
            FallbackHintInfo hint = rig.Hints[0];
            AssertReal(rig, hint);
            Assert.IsTrue(hint.IsInventory);
            Assert.AreSame(spare, hint.Part);
            Assert.IsTrue(hint.FixesOtherShip);
            Assert.IsTrue(hint.Part.Passes(rig.C.RequiredLevel));
        }

        [Test]
        public void SwapWhereBothSlotsPassMarksTheWeakPart()
        {
            Rig rig = NewMixedRig();
            Ship lo, hi, third;
            PickShips(rig, out lo, out hi, out third);

            Neutralize(lo);
            Neutralize(hi);
            Neutralize(third);
            // hi has a weak engine that still passes lo. lo has an engine that passes hi.
            SetPart(hi, PartType.Engine, new Part(PartType.Engine, hi.RequiredLevel - 1));
            SetPart(lo, PartType.Engine, new Part(PartType.Engine, hi.RequiredLevel));
            Part marked = hi.GetPart(PartType.Engine);
            Part donor = lo.GetPart(PartType.Engine);
            Assert.IsTrue(marked.Passes(lo.RequiredLevel));
            Assert.IsFalse(marked.Passes(hi.RequiredLevel));

            DropByRelease(rig, third);
            Assert.AreEqual(1, rig.Hints.Count);
            FallbackHintInfo hint = rig.Hints[0];
            AssertReal(rig, hint);
            Assert.IsFalse(hint.IsInventory);
            Assert.AreSame(hi, hint.Ship);
            Assert.AreEqual(PartType.Engine, hint.PartType);
            Assert.AreSame(marked, hint.Part);
            Assert.AreNotSame(donor, hint.Part);
            Assert.IsTrue(hint.FixesOtherShip);
            Assert.IsFalse(hint.Part.Passes(hi.RequiredLevel));
            Assert.IsTrue(hint.Part.Passes(lo.RequiredLevel));
        }

        [Test]
        public void WeakThrusterOfTheStricterShipThatFitsTheLooserShipIsMarked()
        {
            // The Dec 5 case: a fighter's weak thruster that passes a freighter,
            // and a freighter with a surplus thruster. The fighter's thruster is marked.
            Rig rig = NewMixedRig();
            Ship loose, strict, third;
            PickShips(rig, out loose, out strict, out third);

            Neutralize(loose);
            Neutralize(strict);
            Neutralize(third);
            SetPart(strict, PartType.Thruster, new Part(PartType.Thruster, loose.RequiredLevel));
            SetPart(loose, PartType.Thruster, new Part(PartType.Thruster, 100));
            Part weak = strict.GetPart(PartType.Thruster);
            Part surplus = loose.GetPart(PartType.Thruster);
            Assert.IsFalse(weak.Passes(strict.RequiredLevel));
            Assert.IsTrue(weak.Passes(loose.RequiredLevel));
            Assert.IsTrue(surplus.Passes(strict.RequiredLevel));

            DropByRelease(rig, third);
            Assert.AreEqual(1, rig.Hints.Count);
            FallbackHintInfo hint = rig.Hints[0];
            AssertReal(rig, hint);
            Assert.IsFalse(hint.IsInventory);
            Assert.AreSame(strict, hint.Ship);
            Assert.AreEqual(PartType.Thruster, hint.PartType);
            Assert.AreSame(weak, hint.Part);
            Assert.AreNotSame(surplus, hint.Part);
        }

        [Test]
        public void HintWaitsWhileNoPassingMoveExists()
        {
            Rig rig = NewRig();
            Neutralize(rig.B);
            Neutralize(rig.C);

            DropByRelease(rig, rig.A);
            Assert.AreEqual(0, rig.Hints.Count);
            Assert.IsFalse(rig.Run.HintFired);

            // A passing move appears, then the next drop fires the hint.
            SetUpInventoryFix(rig);
            DropByBuy(rig, rig.B);
            Assert.AreEqual(1, rig.Hints.Count);
            AssertReal(rig, rig.Hints[0]);
            Assert.IsTrue(rig.Run.HintFired);
        }
    }
}
