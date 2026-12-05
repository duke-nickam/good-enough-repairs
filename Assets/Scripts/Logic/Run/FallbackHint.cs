using System;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The fallback hint: a mechanic line and one part that is on screen.
    /// The part is on a docked ship (Ship, PartType) or in the inventory
    /// (IsInventory, InventoryIndex). Read-only for listeners.
    /// </summary>
    public sealed class FallbackHintInfo
    {
        /// <summary>The line from mechanic_lines.json (fallback_hint moment).</summary>
        public string Line { get; internal set; }

        /// <summary>The marked part.</summary>
        public Part Part { get; private set; }

        /// <summary>The ship carrying the marked part, or null when it is in the inventory.</summary>
        public Ship Ship { get; private set; }

        /// <summary>The slot type of the marked part on its ship.</summary>
        public PartType PartType { get; private set; }

        /// <summary>The inventory slot of the marked part, or -1 when it is on a ship.</summary>
        public int InventoryIndex { get; private set; }

        /// <summary>True when the marked part is in the inventory.</summary>
        public bool IsInventory { get; private set; }

        /// <summary>True when the move fixes a ship: the part would pass an empty or too-weak slot of another docked ship, or (on a ship) the swap fixes the part's own ship.</summary>
        public bool FixesOtherShip { get; private set; }

        private FallbackHintInfo()
        {
            Line = "";
            InventoryIndex = -1;
        }

        internal static FallbackHintInfo OnShip(Ship ship, Part part, PartType type, bool fixesOther)
        {
            return new FallbackHintInfo
            {
                Ship = ship,
                Part = part,
                PartType = type,
                FixesOtherShip = fixesOther
            };
        }

        internal static FallbackHintInfo InInventory(int index, Part part, bool fixesOther)
        {
            return new FallbackHintInfo
            {
                Part = part,
                IsInventory = true,
                InventoryIndex = index,
                FixesOtherShip = fixesOther
            };
        }
    }

    /// <summary>
    /// Finds a part worth marking, on screen: on a docked ship or in the inventory.
    /// Only a move that leaves every ship involved passing is marked:
    /// (a) an inventory part that passes an empty or too-weak slot of a docked ship, or
    /// (b) a part on a docked ship that is below its own ship's required level but
    /// passes another docked ship's level, where that other ship's same-type part
    /// passes the first ship's level (so a swap leaves both slots passing).
    /// The marked part is the weak one, not the surplus donor part.
    /// Order: ship parts by bay and slot, then the inventory.
    /// </summary>
    public static class SpareFinder
    {
        /// <summary>The part to mark, or null when no such move exists. Changes nothing.</summary>
        public static FallbackHintInfo Find(DockingBays bays, Inventory inventory)
        {
            if (bays == null) return null;
            PartType[] types = PartTypes.All;

            for (int b = 0; b < bays.BayCount; b++)
            {
                Ship ship = bays.GetShip(b);
                if (ship == null) continue;
                for (int t = 0; t < types.Length; t++)
                {
                    Part p = ship.GetPart(types[t]);
                    if (p == null) continue;
                    if (WeakPartFitsOther(bays, ship, p)) return FallbackHintInfo.OnShip(ship, p, types[t], true);
                }
            }

            if (inventory != null)
            {
                for (int i = 0; i < inventory.SlotCount; i++)
                {
                    Part p = inventory.GetPart(i);
                    if (p == null) continue;
                    if (FixesAnother(bays, p)) return FallbackHintInfo.InInventory(i, p, true);
                }
            }
            return null;
        }

        // An inventory part that passes an empty or weak slot of any docked ship.
        private static bool FixesAnother(DockingBays bays, Part part)
        {
            for (int b = 0; b < bays.BayCount; b++)
            {
                Ship other = bays.GetShip(b);
                if (other == null) continue;
                if (!part.Passes(other.RequiredLevel)) continue;
                Part there = other.GetPart(part.Type);
                if (there == null || !there.Passes(other.RequiredLevel)) return true;
            }
            return false;
        }

        // True when the part (on 'owner') is below the owner's level, passes another
        // docked ship's level, and that ship's same-type part passes the owner's level.
        // After the swap both slots pass.
        private static bool WeakPartFitsOther(DockingBays bays, Ship owner, Part part)
        {
            if (part.Passes(owner.RequiredLevel)) return false;
            for (int b = 0; b < bays.BayCount; b++)
            {
                Ship other = bays.GetShip(b);
                if (other == null || other == owner) continue;
                if (!part.Passes(other.RequiredLevel)) continue;
                Part there = other.GetPart(part.Type);
                if (there == null) continue;
                if (!there.Passes(owner.RequiredLevel)) continue;
                return true;
            }
            return false;
        }
    }
}
