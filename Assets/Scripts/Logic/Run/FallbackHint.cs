using System;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The fallback hint: a mechanic line and one spare part that is on screen.
    /// The part is on a docked ship (Ship, PartType) or in the inventory
    /// (IsInventory, InventoryIndex). Read-only for listeners.
    /// </summary>
    public sealed class FallbackHintInfo
    {
        /// <summary>The line from mechanic_lines.json (fallback_hint moment).</summary>
        public string Line { get; internal set; }

        /// <summary>The spare part.</summary>
        public Part Part { get; private set; }

        /// <summary>The ship carrying the spare part, or null when it is in the inventory.</summary>
        public Ship Ship { get; private set; }

        /// <summary>The slot type of the spare part on its ship.</summary>
        public PartType PartType { get; private set; }

        /// <summary>The inventory slot of the spare part, or -1 when it is on a ship.</summary>
        public int InventoryIndex { get; private set; }

        /// <summary>True when the spare part is in the inventory.</summary>
        public bool IsInventory { get; private set; }

        /// <summary>True when the part would pass an empty or too-weak slot of another docked ship.</summary>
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
    /// Finds a spare part that is on screen: on a docked ship or in the inventory.
    /// A part is spare when it would pass an empty or too-weak slot of a different
    /// docked ship, or when it sits on its own ship above what that ship needs.
    /// Order: parts that fix another ship first (ships by bay and slot, then the
    /// inventory), then parts above their own ship's need (by bay and slot).
    /// </summary>
    public static class SpareFinder
    {
        /// <summary>The spare part, or null when none is on screen. Changes nothing.</summary>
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
                    if (FixesAnother(bays, ship, p)) return FallbackHintInfo.OnShip(ship, p, types[t], true);
                }
            }

            if (inventory != null)
            {
                for (int i = 0; i < inventory.SlotCount; i++)
                {
                    Part p = inventory.GetPart(i);
                    if (p == null) continue;
                    if (FixesAnother(bays, null, p)) return FallbackHintInfo.InInventory(i, p, true);
                }
            }

            for (int b = 0; b < bays.BayCount; b++)
            {
                Ship ship = bays.GetShip(b);
                if (ship == null) continue;
                for (int t = 0; t < types.Length; t++)
                {
                    Part p = ship.GetPart(types[t]);
                    if (p == null) continue;
                    if (p.Condition > ship.RequiredLevel) return FallbackHintInfo.OnShip(ship, p, types[t], false);
                }
            }
            return null;
        }

        private static bool FixesAnother(DockingBays bays, Ship owner, Part part)
        {
            for (int b = 0; b < bays.BayCount; b++)
            {
                Ship other = bays.GetShip(b);
                if (other == null || other == owner) continue;
                if (!part.Passes(other.RequiredLevel)) continue;
                Part there = other.GetPart(part.Type);
                if (there == null || !there.Passes(other.RequiredLevel)) return true;
            }
            return false;
        }
    }
}
