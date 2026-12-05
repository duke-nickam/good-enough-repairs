using System;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The parts of one inventory slot on the panel prefab. A plain data class, so
    /// it can live in this file. Every field is optional.
    /// </summary>
    [Serializable]
    public sealed class InventorySlotRefs
    {
        [Tooltip("Sprite that is the slot's drag handle and drop target. Its bounds are the hit area.")]
        public SpriteRenderer area;

        [Tooltip("Optional. What moves with the pointer when the part is dragged. Empty means the area sprite.")]
        public Transform dragRoot;

        [Tooltip("Condition bar fill. Sprite pivot on the left edge. Its X scale at start is the full bar (100%).")]
        public SpriteRenderer fill;

        [Tooltip("Mark at the freighter's required level. Same parent as the fill.")]
        public Transform freighterMark;

        [Tooltip("Mark at the fighter's required level. Same parent as the fill.")]
        public Transform fighterMark;

        [Tooltip("Optional. Marker shown by the hint when the marked part is in this slot. Fitted to the area sprite's bounds.")]
        public SpriteRenderer spareMarker;

        [Tooltip("Optional. Shows the name of the part in this slot. Empty slot shows no name.")]
        public PartLabelView nameLabel;
    }

    /// <summary>
    /// The inventory panel, on a prefab. It shows the stored parts with condition
    /// bars (marks at the freighter and fighter levels from balance.json) and a bin
    /// target. It also runs the drag and drop for the whole station: a part can be
    /// dragged from an inventory slot or from a ship slot (ShipView.slotAreas) to a
    /// ship slot, an inventory slot, the panel (first free slot) or the bin.
    ///
    /// The pointer is read in Update through the Input System (Pointer.current, so
    /// mouse and touch both work; only the primary pointer counts). PointerDown,
    /// PointerDrag and PointerUp take a screen position, so tests can call them
    /// without a device. A press is ignored while a warning dialog is open.
    ///
    /// It holds no rules and no copy of the state. A drop calls PartMoves.Move or
    /// PartMoves.Bin. A refused move changes nothing, and the dragged sprite
    /// snaps back to where it was. The panel redraws on the PartMoved and
    /// PartBinned events.
    ///
    /// Spare markers all start hidden, and every redraw hides them again except
    /// the one of the slot marked as spare. That marker is fitted to its slot's
    /// area sprite (MarkerFrame), so it frames exactly one slot and is not drawn
    /// above the slot's label.
    ///
    /// Part names: every redraw calls the slot's PartLabelView (nameLabel) with
    /// the stored part, so a filled slot shows its name and an empty one none.
    ///
    /// Bar marks: a mark is placed at fill X + full fill scale X * level / 100, so
    /// the bar sprite must be 1 world unit wide at scale 1 (like the ship bars).
    /// </summary>
    // Order -110 runs before ShipView (-100): the drag-before-click rule needs it.
    [DefaultExecutionOrder(-110)]
    public sealed class InventoryView : MonoBehaviour, ISampleView
    {
        private static InventoryView draggingView;

        /// <summary>True while any inventory view has a part in a drag.</summary>
        public static bool AnyDragging
        {
            get { return draggingView != null; }
        }

        [Tooltip("One entry per inventory slot (10), in slot order.")]
        public InventorySlotRefs[] slots = MakeSlots();

        [Tooltip("Dropping a part here bins it at once.")]
        public SpriteRenderer binArea;

        [Tooltip("Optional. Dropping a part on this sprite (not on a slot) puts it in the first free slot.")]
        public SpriteRenderer panelArea;

        private PartMoves moves;
        private int freighterLevel;
        private int fighterLevel;
        private Vector3[] fullScales;
        private DragVisual drag;
        private PartSlot dragSource;
        private int spareIndex = -1;

        private static InventorySlotRefs[] MakeSlots()
        {
            InventorySlotRefs[] result = new InventorySlotRefs[GameRules.InventorySlots];
            for (int n = 0; n < result.Length; n++) result[n] = new InventorySlotRefs();
            return result;
        }

        // Every spare marker starts hidden.
        private void Awake()
        {
            HideSpareMarkers();
        }

        private void HideSpareMarkers()
        {
            int count = slots == null ? 0 : slots.Length;
            for (int i = 0; i < count; i++)
            {
                InventorySlotRefs s = slots[i];
                if (s != null && s.spareMarker != null) s.spareMarker.enabled = false;
            }
        }

        /// <summary>
        /// Connects the panel to the move and bin commands and the balance (for the
        /// bar marks), then draws it. Call again to connect to other commands.
        /// </summary>
        public void Bind(PartMoves partMoves, BalanceData balance)
        {
            if (moves != null)
            {
                moves.PartMoved -= OnMoved;
                moves.PartBinned -= OnBinned;
            }
            moves = partMoves;
            if (balance != null)
            {
                freighterLevel = balance.requiredFreighterPercent;
                fighterLevel = balance.requiredFighterPercent;
            }
            if (moves != null)
            {
                moves.PartMoved += OnMoved;
                moves.PartBinned += OnBinned;
            }
            Refresh();
        }

        /// <summary>
        /// Sample for screenshots. Only the subject shows content: the five parts of
        /// the sample ship go into inventory slots 1-5, with the sample conditions
        /// where given, and the spare-part marker on slot 1. A view that is not the
        /// subject is left as it is.
        /// </summary>
        public void ShowSample(Run run, BalanceData balance, bool isSubject, string dialog, int[] conditions)
        {
            if (!isSubject) return;
            Ship ship = SampleSupport.DockFirst(run);
            PartType[] types = PartTypes.All;
            for (int i = 0; i < types.Length; i++)
            {
                Part real = ship.GetPart(types[i]);
                int condition = conditions != null && i < conditions.Length && conditions[i] >= 0
                    ? conditions[i]
                    : (real == null ? 0 : real.Condition);
                int slot;
                run.Moves.Inventory.TryAdd(new Part(types[i], condition), out slot);
            }
            Bind(run.Moves, balance);
            MarkSpare(0);
        }

        /// <summary>Nothing to center.</summary>
        public void CenterOn(Vector3 worldPoint)
        {
        }

        /// <summary>Shows the spare-part marker on one inventory slot (and hides any other).</summary>
        public void MarkSpare(int slotIndex)
        {
            spareIndex = slotIndex;
            Refresh();
        }

        /// <summary>Hides the spare-part marker.</summary>
        public void ClearSpareMark()
        {
            spareIndex = -1;
            Refresh();
        }

        /// <summary>Redraws every slot from the inventory.</summary>
        public void Refresh()
        {
            // All markers off first, then only the marked slot's marker on.
            HideSpareMarkers();
            CaptureScales();
            int count = slots == null ? 0 : slots.Length;
            for (int i = 0; i < count; i++)
            {
                InventorySlotRefs s = slots[i];
                if (s == null) continue;

                Part part = moves == null ? null : moves.Inventory.GetPart(i);
                if (s.nameLabel != null) s.nameLabel.Show(part);
                if (s.spareMarker != null && i == spareIndex)
                {
                    s.spareMarker.enabled = true;
                    MarkerFrame.Fit(s.spareMarker, s.area);
                }
                PlaceMarks(s, i);
                if (s.fill == null) continue;

                if (part == null)
                {
                    s.fill.enabled = false;
                    continue;
                }
                s.fill.enabled = true;
                float fraction = Mathf.Clamp01(part.Condition / (float)Part.MaxCondition);
                Vector3 full = fullScales[i];
                s.fill.transform.localScale = new Vector3(full.x * fraction, full.y, full.z);
                s.fill.color = ColorOf(part.Condition);
            }
        }

        private Color ColorOf(int condition)
        {
            if (condition < freighterLevel) return BarColors.Below;
            if (condition < fighterLevel) return BarColors.Passes;
            return BarColors.Surplus;
        }

        private void PlaceMarks(InventorySlotRefs s, int index)
        {
            if (s.fill == null) return;
            Vector3 fillPos = s.fill.transform.localPosition;
            float width = fullScales[index].x;
            PlaceMark(s.freighterMark, fillPos, width, freighterLevel);
            PlaceMark(s.fighterMark, fillPos, width, fighterLevel);
        }

        private static void PlaceMark(Transform mark, Vector3 fillPos, float width, int level)
        {
            if (mark == null) return;
            Vector3 p = mark.localPosition;
            p.x = fillPos.x + width * Mathf.Clamp01(level / (float)Part.MaxCondition);
            mark.localPosition = p;
        }

        private void CaptureScales()
        {
            int count = slots == null ? 0 : slots.Length;
            if (fullScales != null && fullScales.Length == count) return;
            fullScales = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                InventorySlotRefs s = slots[i];
                fullScales[i] = s == null || s.fill == null ? Vector3.one : s.fill.transform.localScale;
            }
        }

        private void OnMoved(MoveResult result)
        {
            Refresh();
        }

        private void OnBinned(BinResult result)
        {
            Refresh();
        }

        private void OnDestroy()
        {
            CancelDrag();
            if (moves == null) return;
            moves.PartMoved -= OnMoved;
            moves.PartBinned -= OnBinned;
        }

        private void OnDisable()
        {
            CancelDrag();
        }

        // Reads the primary pointer. Down starts a drag, holding moves the part,
        // and letting go drops it.
        private void Update()
        {
            if (moves == null) return;
            UnityEngine.InputSystem.Pointer pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer == null) return;

            Vector2 position = pointer.position.ReadValue();
            if (drag == null)
            {
                if (pointer.press.wasPressedThisFrame) PointerDown(position);
            }
            else if (pointer.press.isPressed)
            {
                PointerDrag(position);
            }
            else
            {
                PointerUp(position);
            }
        }

        /// <summary>
        /// The pointer went down at a screen position (pixels, origin bottom left).
        /// Starts a drag when a part handle is under it (ship slots first, then
        /// inventory slots). Returns true when a drag started. Ignored while a
        /// warning is open or a drag is already on.
        /// </summary>
        public bool PointerDown(Vector2 screenPosition)
        {
            if (moves == null || drag != null || WarningView.AnyOpen) return false;
            Vector3 world;
            if (!SpriteScreen.TryScreenToWorld(screenPosition, out world)) return false;
            return TryBeginDrag(world);
        }

        /// <summary>The pointer moved while held. Moves the dragged sprite.</summary>
        public void PointerDrag(Vector2 screenPosition)
        {
            if (drag == null) return;
            Vector3 world;
            if (SpriteScreen.TryScreenToWorld(screenPosition, out world)) drag.MoveTo(world);
        }

        /// <summary>
        /// The pointer went up at a screen position. Drops the part: on the bin it
        /// is binned, on a slot or the panel it is moved, anywhere else (or when the
        /// move is refused) it snaps back.
        /// </summary>
        public void PointerUp(Vector2 screenPosition)
        {
            if (drag == null) return;
            Vector3 world;
            bool known = SpriteScreen.TryScreenToWorld(screenPosition, out world);
            Drop(known, world);
        }

        /// <summary>Ends a drag at once and puts the sprite back. Nothing is moved.</summary>
        public void PointerCancel()
        {
            CancelDrag();
        }

        private bool TryBeginDrag(Vector3 world)
        {
            // Ship slots first.
            for (int v = 0; v < ShipView.Active.Count; v++)
            {
                ShipView view = ShipView.Active[v];
                Ship ship = view.CurrentShip;
                if (ship == null) continue;
                int shipSlot = view.SlotAt(world);
                if (shipSlot < 0) continue;
                PartType type = PartTypes.All[shipSlot];
                if (ship.GetPart(type) == null) continue;
                Begin(PartSlot.OnShip(ship, type), view.slotAreas[shipSlot].transform, world);
                return true;
            }

            // Then inventory slots.
            int count = slots == null ? 0 : slots.Length;
            for (int i = 0; i < count; i++)
            {
                InventorySlotRefs s = slots[i];
                if (s == null || !DragVisual.Hits(s.area, world)) continue;
                if (moves.Inventory.GetPart(i) == null) continue;
                Transform handle = s.dragRoot != null ? s.dragRoot : s.area.transform;
                Begin(PartSlot.InInventory(i), handle, world);
                return true;
            }
            return false;
        }

        private void Begin(PartSlot source, Transform handle, Vector3 world)
        {
            dragSource = source;
            drag = new DragVisual(handle, world);
            draggingView = this;
        }

        private void Drop(bool pointerKnown, Vector3 world)
        {
            PartSlot source = dragSource;
            // The dragged sprite goes home first. If the move works, the views
            // redraw from the events. If it is refused, it is already back.
            CancelDrag();
            if (!pointerKnown || source == null) return;

            if (DragVisual.Hits(binArea, world))
            {
                moves.Bin(source);
                return;
            }

            PartSlot target = FindTarget(world);
            if (target != null) moves.Move(source, target);
        }

        private PartSlot FindTarget(Vector3 world)
        {
            for (int v = 0; v < ShipView.Active.Count; v++)
            {
                ShipView view = ShipView.Active[v];
                Ship ship = view.CurrentShip;
                if (ship == null) continue;
                int shipSlot = view.SlotAt(world);
                if (shipSlot >= 0) return PartSlot.OnShip(ship, PartTypes.All[shipSlot]);
            }

            int count = slots == null ? 0 : slots.Length;
            for (int i = 0; i < count; i++)
            {
                InventorySlotRefs s = slots[i];
                if (s != null && DragVisual.Hits(s.area, world)) return PartSlot.InInventory(i);
            }

            if (DragVisual.Hits(panelArea, world)) return PartSlot.InInventoryAny();
            return null;
        }

        private void CancelDrag()
        {
            if (drag != null) drag.End();
            drag = null;
            dragSource = null;
            if (draggingView == this) draggingView = null;
        }
    }
}
