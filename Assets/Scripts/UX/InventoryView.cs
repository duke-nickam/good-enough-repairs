using System;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The parts of one inventory slot on the panel prefab. A plain data class, so
    /// it can live in this file. Every field is optional. The slot keeps only what
    /// is its own: the area, where a Part object sits, the bar area for the marks,
    /// the marks and the spare marker. The bar fill and the name belong to the Part.
    /// </summary>
    [Serializable]
    public sealed class InventorySlotRefs
    {
        [Tooltip("Sprite that is the slot's drop target. Its bounds are the hit area.")]
        public SpriteRenderer area;

        [Tooltip("Where the Part object of this slot sits. Empty means the area sprite's object.")]
        public Transform partAnchor;

        [Tooltip("The bar area of the slot (the bar track, sprite pivot on the left edge, 1 world unit wide at scale 1). The 60% and 70% marks are placed along it. Same parent as the marks.")]
        public Transform barArea;

        [Tooltip("Mark at the freighter's required level. Same parent as the bar area.")]
        public Transform freighterMark;

        [Tooltip("Mark at the fighter's required level. Same parent as the bar area.")]
        public Transform fighterMark;

        [Tooltip("Optional. Marker shown by the hint when the marked part is in this slot. Fitted to the area sprite's bounds.")]
        public SpriteRenderer spareMarker;
    }

    /// <summary>
    /// The inventory panel, on a prefab. It shows the stored parts as Part objects
    /// (made by the PartSpawner), the marks at the freighter and fighter levels
    /// from balance.json, and a bin target. It also runs the drag and drop for the
    /// whole station: a Part object can be dragged from an inventory slot or from a
    /// ship slot (ShipView.slotAreas) to a ship slot, an inventory slot, the panel
    /// (first free slot) or the bin. The Part object itself moves with the pointer,
    /// drawn above everything, and the slot it left looks empty.
    ///
    /// The pointer is read in Update through the Input System (Pointer.current, so
    /// mouse and touch both work; only the primary pointer counts). PointerDown,
    /// PointerDrag and PointerUp take a screen position, so tests can call them
    /// without a device. A press is ignored while a warning dialog is open.
    ///
    /// It holds no rules and no copy of the state. A drop calls PartMoves.Move or
    /// PartMoves.Bin. A refused move changes nothing, and the Part object snaps
    /// back. The panel redraws on the PartMoved and PartBinned events.
    ///
    /// The static event Redrawn fires after every redraw. The PartSpawner follows it.
    ///
    /// Spare markers all start hidden, and every redraw hides them again except
    /// the one of the slot marked as spare. That marker is fitted to its slot's
    /// area sprite (MarkerFrame).
    ///
    /// Bar marks: a mark is placed at the bar area's X + its X scale * level / 100,
    /// so the bar area sprite must be 1 world unit wide at scale 1.
    /// </summary>
    // Order -110 runs before ShipView (-100): the drag-before-click rule needs it.
    [DefaultExecutionOrder(-110)]
    public sealed class InventoryView : MonoBehaviour, ISampleView, IPartHost
    {
        private static InventoryView draggingView;

        /// <summary>True while any inventory view has a part in a drag.</summary>
        public static bool AnyDragging
        {
            get { return draggingView != null; }
        }

        /// <summary>Fires after every redraw of an inventory view.</summary>
        public static event Action Redrawn;

        [Tooltip("One entry per inventory slot (10), in slot order.")]
        public InventorySlotRefs[] slots = MakeSlots();

        [Tooltip("Dropping a part here bins it at once.")]
        public SpriteRenderer binArea;

        [Tooltip("Optional. Dropping a part on this sprite (not on a slot) puts it in the first free slot.")]
        public SpriteRenderer panelArea;

        private PartMoves moves;
        private int freighterLevel;
        private int fighterLevel;
        private PartView dragPart;
        private bool dragging;
        private PartSlot dragSource;
        private int spareIndex = -1;
        private readonly PartSlotHolder holder = new PartSlotHolder();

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

        // ---- part host

        /// <summary>How many inventory slots this view has.</summary>
        public int SlotCount
        {
            get { return slots == null ? 0 : slots.Length; }
        }

        /// <summary>The stored part of a slot, or null.</summary>
        public Part PartAt(int slot)
        {
            return moves == null ? null : moves.Inventory.GetPart(slot);
        }

        /// <summary>Bar color of a part in the inventory: below 60% red, below 70% green, else blue.</summary>
        public Color BarColorOf(Part part)
        {
            return ColorOf(part == null ? 0 : part.Condition);
        }

        /// <summary>The anchor of a slot: its partAnchor, else its area's object, else this view.</summary>
        public Transform PartAnchor(int slot)
        {
            if (slots != null && slot >= 0 && slot < slots.Length && slots[slot] != null)
            {
                InventorySlotRefs s = slots[slot];
                if (s.partAnchor != null) return s.partAnchor;
                if (s.area != null) return s.area.transform;
            }
            return transform;
        }

        /// <summary>Puts a Part object in a slot.</summary>
        public void Attach(int slot, PartView part)
        {
            if (part == null || slot < 0 || slot >= SlotCount) return;
            if (part.Host != null && PartView.IsAlive(part.Host)) part.Host.Detach(part);

            holder.Set(slot, part);
            Transform t = part.transform;
            t.SetParent(PartAnchor(slot), false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            part.SetHost(this, slot);
        }

        /// <summary>Lets go of a Part object. Its slot looks empty (and shows no name).</summary>
        public void Detach(PartView part)
        {
            if (part == null) return;
            holder.Remove(part);
            if (ReferenceEquals(part.Host, this)) part.SetHost(null, -1);
        }

        /// <summary>The Part object in a slot, or null.</summary>
        public PartView PartViewAt(int slot)
        {
            return holder.Get(slot);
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

        /// <summary>Redraws the markers and the bar marks, then tells the spawner (Redrawn).</summary>
        public void Refresh()
        {
            // All markers off first, then only the marked slot's marker on.
            HideSpareMarkers();
            int count = slots == null ? 0 : slots.Length;
            for (int i = 0; i < count; i++)
            {
                InventorySlotRefs s = slots[i];
                if (s == null) continue;

                if (s.spareMarker != null && i == spareIndex)
                {
                    s.spareMarker.enabled = true;
                    MarkerFrame.Fit(s.spareMarker, s.area);
                }
                PlaceMarks(s);
            }
            if (Redrawn != null) Redrawn();
        }

        private Color ColorOf(int condition)
        {
            if (condition < freighterLevel) return BarColors.Below;
            if (condition < fighterLevel) return BarColors.Passes;
            return BarColors.Surplus;
        }

        // The marks come from the slot's own bar area, since the fill belongs to the part.
        private void PlaceMarks(InventorySlotRefs s)
        {
            if (s.barArea == null) return;
            float start = s.barArea.localPosition.x;
            float width = s.barArea.localScale.x;
            PlaceMark(s.freighterMark, start, width, freighterLevel);
            PlaceMark(s.fighterMark, start, width, fighterLevel);
        }

        private static void PlaceMark(Transform mark, float start, float width, int level)
        {
            if (mark == null) return;
            Vector3 p = mark.localPosition;
            p.x = start + width * Mathf.Clamp01(level / (float)Part.MaxCondition);
            mark.localPosition = p;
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
            if (!dragging)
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
        /// Starts a drag when a Part object is under it (ship slots first, then
        /// inventory slots). Returns true when a drag started. Ignored while a
        /// warning is open or a drag is already on.
        /// </summary>
        public bool PointerDown(Vector2 screenPosition)
        {
            if (moves == null || dragging || WarningView.AnyOpen) return false;
            Vector3 world;
            if (!SpriteScreen.TryScreenToWorld(screenPosition, out world)) return false;
            return TryBeginDrag(world);
        }

        /// <summary>The pointer moved while held. Moves the dragged Part object.</summary>
        public void PointerDrag(Vector2 screenPosition)
        {
            if (!dragging || dragPart == null) return;
            Vector3 world;
            if (SpriteScreen.TryScreenToWorld(screenPosition, out world)) dragPart.DragTo(world);
        }

        /// <summary>
        /// The pointer went up at a screen position. Drops the part: on the bin it
        /// is binned, on a slot or the panel it is moved, anywhere else (or when the
        /// move is refused) it snaps back.
        /// </summary>
        public void PointerUp(Vector2 screenPosition)
        {
            if (!dragging) return;
            Vector3 world;
            bool known = SpriteScreen.TryScreenToWorld(screenPosition, out world);
            Drop(known, world);
        }

        /// <summary>Ends a drag at once and puts the part back. Nothing is moved.</summary>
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
                PartView pv = view.PartViewAt(shipSlot);
                if (pv == null) continue;
                Begin(PartSlot.OnShip(ship, type), pv, world);
                return true;
            }

            // Then inventory slots.
            int count = slots == null ? 0 : slots.Length;
            for (int i = 0; i < count; i++)
            {
                InventorySlotRefs s = slots[i];
                if (s == null || !DragVisual.Hits(s.area, world)) continue;
                if (moves.Inventory.GetPart(i) == null) continue;
                PartView pv = PartViewAt(i);
                if (pv == null) continue;
                Begin(PartSlot.InInventory(i), pv, world);
                return true;
            }
            return false;
        }

        private void Begin(PartSlot source, PartView part, Vector3 world)
        {
            dragSource = source;
            dragPart = part;
            dragging = true;
            part.BeginDrag(world);
            draggingView = this;
        }

        private void Drop(bool pointerKnown, Vector3 world)
        {
            PartSlot source = dragSource;
            // The dragged part goes home first. If the move works, the spawner
            // hands it to its new slot from the events. If it is refused, it is
            // already back.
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
            if (dragPart != null) dragPart.EndDrag();
            dragPart = null;
            dragging = false;
            dragSource = null;
            if (draggingView == this) draggingView = null;
        }
    }
}
