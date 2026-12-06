using UnityEngine;
using UnityEngine.Rendering;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// A place that holds Part objects: a ship view or the inventory panel. A slot
    /// only holds a Part object and hands it over. It keeps no look of the part.
    /// </summary>
    public interface IPartHost
    {
        /// <summary>The object the part of this slot sits under.</summary>
        Transform PartAnchor(int slot);

        /// <summary>Puts the part in the slot (taking it from its old host first).</summary>
        void Attach(int slot, PartView part);

        /// <summary>Lets go of the part. The slot looks empty afterwards.</summary>
        void Detach(PartView part);
    }

    /// <summary>
    /// Remembers which Part object sits in which slot of one host. No rules.
    /// </summary>
    public sealed class PartSlotHolder
    {
        private PartView[] held = new PartView[0];

        /// <summary>The Part object in a slot, or null.</summary>
        public PartView Get(int slot)
        {
            if (slot < 0 || slot >= held.Length) return null;
            PartView v = held[slot];
            return v != null ? v : null;
        }

        /// <summary>Puts a Part object in a slot.</summary>
        public void Set(int slot, PartView view)
        {
            if (slot < 0) return;
            if (slot >= held.Length) System.Array.Resize(ref held, slot + 1);
            held[slot] = view;
        }

        /// <summary>Takes a Part object out of every slot it is in. True when it was in one.</summary>
        public bool Remove(PartView view)
        {
            bool any = false;
            for (int i = 0; i < held.Length; i++)
            {
                if (held[i] == view)
                {
                    held[i] = null;
                    any = true;
                }
            }
            return any;
        }
    }

    /// <summary>
    /// One Part object: back, condition bar, name and a spare-part marker. It is
    /// the same object, with the same size and layout, on a ship slot and in an
    /// inventory slot. The bar color is given by the place it sits in (the place's
    /// rule), the name comes from PartLabelView. It decides no game rules and
    /// holds no player text.
    ///
    /// The marker is a child of the part, so it moves with the part wherever it is
    /// (ship slot, inventory slot or in a drag). It is shown only while the part
    /// is marked (SetMarked), which the PartSpawner does for the part the hint
    /// points at. It is optional: with no marker linked, marking changes nothing
    /// but IsMarked.
    ///
    /// A SortingGroup on the root keeps the part's sprites together, so the whole
    /// part is drawn above or below other things as one. While it is dragged, its
    /// sorting order is raised by dragOrderBoost (a default of 100, which the Part
    /// prefab spec can set), so it is drawn above ships, the inventory and the buy
    /// buttons. The bar fill's X scale at start is the full bar (100%), and its
    /// sprite pivot is on the left edge.
    ///
    /// Everything is set up on first use, not in Awake, so it also works in edit mode.
    /// </summary>
    [RequireComponent(typeof(SortingGroup))]
    public sealed class PartView : MonoBehaviour
    {
        [Tooltip("Back sprite of the part.")]
        public SpriteRenderer back;

        [Tooltip("Condition bar fill. Sprite pivot on the left edge. Its X scale at start is the full bar (100%).")]
        public SpriteRenderer barFill;

        [Tooltip("Shows the part name (TextMeshPro).")]
        public PartLabelView nameLabel;

        [Tooltip("Optional. The spare-part marker. Shown only while this part is marked by the hint.")]
        public SpriteRenderer marker;

        [Tooltip("How far the sorting order is raised while the part is dragged. Default 100; the Part prefab spec can set it.")]
        public int dragOrderBoost = 100;

        private Vector3 fullBarScale = Vector3.one;
        private bool captured;
        private SortingGroup group;
        private int baseOrder;
        private Vector3 grabOffset;
        private IPartHost dragHost;
        private int dragSlot = -1;

        /// <summary>The game part shown, or null.</summary>
        public Part ShownPart { get; private set; }

        /// <summary>The host that holds this part now, or null (for example while dragged).</summary>
        public IPartHost Host { get; private set; }

        /// <summary>The slot of the host, or -1.</summary>
        public int HostSlot { get; private set; }

        /// <summary>True while the part is being dragged.</summary>
        public bool IsDragging { get; private set; }

        /// <summary>Bar fill, 0 to 1.</summary>
        public float BarFraction { get; private set; }

        /// <summary>Bar color given by the place the part is in.</summary>
        public Color BarColor { get; private set; }

        /// <summary>True while this part is the one the hint marks.</summary>
        public bool IsMarked { get; private set; }

        private SortingGroup Group
        {
            get
            {
                if (group == null)
                {
                    group = GetComponent<SortingGroup>();
                    if (group == null) group = gameObject.AddComponent<SortingGroup>();
                }
                return group;
            }
        }

        private void Capture()
        {
            if (captured) return;
            captured = true;
            if (barFill != null) fullBarScale = barFill.transform.localScale;
            if (marker != null) marker.enabled = IsMarked;
            baseOrder = Group.sortingOrder;
        }

        /// <summary>
        /// True when the host exists. A host that is not a Unity object counts as
        /// alive. A Unity object that was destroyed is not alive. Null is not alive.
        /// </summary>
        public static bool IsAlive(IPartHost host)
        {
            if (host == null) return false;
            UnityEngine.Object o = host as UnityEngine.Object;
            if (ReferenceEquals(o, null)) return true;
            return o != null;
        }

        /// <summary>Called by hosts only.</summary>
        internal void SetHost(IPartHost host, int slot)
        {
            Host = host;
            HostSlot = host == null ? -1 : slot;
        }

        /// <summary>Shows or hides the spare-part marker of this part.</summary>
        public void SetMarked(bool on)
        {
            Capture();
            IsMarked = on;
            if (marker != null) marker.enabled = on;
        }

        /// <summary>
        /// Shows a part: bar length from its condition, the bar color of the place,
        /// and its name. Pass null to show an empty part.
        /// </summary>
        public void Show(Part part, Color barColor)
        {
            Capture();
            ShownPart = part;
            BarColor = barColor;
            BarFraction = part == null ? 0f : Mathf.Clamp01(part.Condition / (float)Part.MaxCondition);
            if (barFill != null)
            {
                barFill.transform.localScale = new Vector3(
                    fullBarScale.x * BarFraction, fullBarScale.y, fullBarScale.z);
                barFill.color = barColor;
            }
            if (nameLabel != null) nameLabel.Show(part);
        }

        /// <summary>
        /// Starts a drag. The part lets go of its slot (the slot looks empty), keeps
        /// its world size and is drawn above everything.
        /// </summary>
        public void BeginDrag(Vector3 pointerWorld)
        {
            if (IsDragging) return;
            Capture();
            dragHost = Host;
            dragSlot = HostSlot;
            if (IsAlive(Host)) Host.Detach(this);
            SetHost(null, -1);
            transform.SetParent(null, true);
            grabOffset = transform.position - pointerWorld;
            grabOffset.z = 0f;
            Group.sortingOrder = baseOrder + dragOrderBoost;
            IsDragging = true;
        }

        /// <summary>Moves the dragged part so it keeps its offset from the pointer.</summary>
        public void DragTo(Vector3 pointerWorld)
        {
            if (!IsDragging) return;
            Vector3 p = pointerWorld + grabOffset;
            p.z = transform.position.z;
            transform.position = p;
        }

        /// <summary>
        /// Ends the drag: the part goes back to the slot it left (the snap back of a
        /// refused move). When the move worked, the PartSpawner re-homes the part in
        /// its new slot from the PartMoved event (it reconciles and attaches the
        /// part to the slot that now holds it). If the old host is gone, the part
        /// stays without a host.
        /// </summary>
        public void EndDrag()
        {
            if (!IsDragging) return;
            IsDragging = false;
            Group.sortingOrder = baseOrder;
            IPartHost home = dragHost;
            int slot = dragSlot;
            dragHost = null;
            dragSlot = -1;
            if (IsAlive(home)) home.Attach(slot, this);
        }
    }
}
