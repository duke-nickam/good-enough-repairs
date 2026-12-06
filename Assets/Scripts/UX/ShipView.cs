using System;
using System.Collections.Generic;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// Colors of the condition bars and panels, in one place so the designer can
    /// change them. It only maps a band from BarBand to a color. The decision
    /// itself lives in BarBand.
    /// </summary>
    public static class BarColors
    {
        public static readonly Color Below = new Color(0.85f, 0.20f, 0.18f);
        public static readonly Color Passes = new Color(0.25f, 0.75f, 0.35f);
        public static readonly Color Surplus = new Color(0.25f, 0.55f, 0.95f);
        public static readonly Color Track = new Color(0.10f, 0.10f, 0.12f);
        public static readonly Color Marker = Color.white;
        public static readonly Color Panel = new Color(0.16f, 0.17f, 0.20f, 0.95f);

        /// <summary>Color of a band.</summary>
        public static Color ColorOf(BarBandKind band)
        {
            return ColorOf(band, Below, Passes, Surplus);
        }

        /// <summary>Color of a band, with chosen colors.</summary>
        public static Color ColorOf(BarBandKind band, Color below, Color passes, Color surplus)
        {
            switch (band)
            {
                case BarBandKind.Red: return below;
                case BarBandKind.Blue: return surplus;
                default: return passes;
            }
        }

        /// <summary>Bar color of a part in a ship. A missing part is red.</summary>
        public static Color ColorFor(Part part, int requiredLevel, int surplusMargin)
        {
            return ColorOf(BarBand.Of(part, requiredLevel, surplusMargin));
        }
    }

    /// <summary>
    /// Fits the spare-part marker frame to one part slot. The frame is scaled and
    /// moved so its bounds equal the bounds of the slot sprite, so it frames
    /// exactly that slot and nothing wider. It takes the slot's sorting layer and
    /// draws just above the slot area (area order plus one), so an opaque slot
    /// area does not cover it, while the slot's bar fill and labels (higher
    /// orders in the specs) stay on top of it. The frame size is therefore set by
    /// the slot sprite, not by a number in the spec: the marker sprite only gives
    /// the look of the frame.
    /// </summary>
    public static class MarkerFrame
    {
        /// <summary>How far above the slot area the marker is drawn.</summary>
        public const int OrderAboveSlot = 1;

        /// <summary>Fits the marker to the slot. Does nothing when either has no sprite.</summary>
        public static void Fit(SpriteRenderer marker, SpriteRenderer slot)
        {
            if (marker == null || slot == null) return;
            if (marker.sprite == null || slot.sprite == null) return;

            Bounds target = slot.bounds;
            Bounds now = marker.bounds;
            if (now.size.x <= 0f || now.size.y <= 0f) return;

            Vector3 s = marker.transform.localScale;
            marker.transform.localScale = new Vector3(
                s.x * target.size.x / now.size.x,
                s.y * target.size.y / now.size.y,
                s.z);

            Vector3 shift = target.center - marker.bounds.center;
            shift.z = 0f;
            marker.transform.position += shift;

            marker.sortingLayerID = slot.sortingLayerID;
            marker.sortingOrder = slot.sortingOrder + OrderAboveSlot;
        }
    }

    /// <summary>
    /// Helper that connects the pointer with the sprites on screen: it turns a
    /// screen position (pixels, origin at the bottom left, as the Input System
    /// gives it) into a world point.
    /// </summary>
    public static class SpriteScreen
    {
        /// <summary>World point under a screen position. False without a main camera.</summary>
        public static bool TryScreenToWorld(Vector2 screenPoint, out Vector3 world)
        {
            world = Vector3.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;
            float depth = Mathf.Abs(cam.transform.position.z);
            world = cam.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, depth));
            world.z = 0f;
            return true;
        }
    }

    /// <summary>
    /// Sprite helper. Hits tells whether a world point is inside a sprite's
    /// bounds. The old sprite drag of this class is kept for other callers: part
    /// drags now move the PartView itself.
    /// </summary>
    public sealed class DragVisual
    {
        private const int RaisedBy = 100;

        private readonly Transform target;
        private readonly Vector3 homeLocal;
        private readonly Vector3 grabOffset;
        private readonly SpriteRenderer[] renderers;
        private readonly int[] orders;

        public DragVisual(Transform target, Vector3 pointerWorld)
        {
            this.target = target;
            homeLocal = target.localPosition;
            grabOffset = target.position - pointerWorld;
            grabOffset.z = 0f;
            renderers = target.GetComponentsInChildren<SpriteRenderer>(true);
            orders = new int[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                orders[i] = renderers[i].sortingOrder;
                renderers[i].sortingOrder = orders[i] + RaisedBy;
            }
        }

        /// <summary>Moves the dragged sprite so it keeps its offset from the pointer.</summary>
        public void MoveTo(Vector3 pointerWorld)
        {
            if (target == null) return;
            Vector3 p = pointerWorld + grabOffset;
            p.z = target.position.z;
            target.position = p;
        }

        /// <summary>Puts the sprite back at its home position and sorting order.</summary>
        public void End()
        {
            if (target == null) return;
            target.localPosition = homeLocal;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].sortingOrder = orders[i];
            }
        }

        /// <summary>True when the world point is inside the sprite's bounds (X and Y).</summary>
        public static bool Hits(SpriteRenderer area, Vector3 world)
        {
            if (area == null || area.sprite == null || !area.gameObject.activeInHierarchy) return false;
            Bounds b = area.bounds;
            return world.x >= b.min.x && world.x <= b.max.x && world.y >= b.min.y && world.y <= b.max.y;
        }
    }

    /// <summary>
    /// A ship shown with sprites. Put it on a prefab. It shows a ship body, five
    /// part slots (in PartTypes.All order: engine, hull plate, shield generator,
    /// thruster, power core), a buy button next to each slot and a release button.
    /// It only displays what it is given and holds no rules: the buy buttons are
    /// active when the #101 buy preview says CanBuy, and a click asks the
    /// WarningView to show the warning.
    ///
    /// The parts themselves are Part objects (PartView) made by the PartSpawner.
    /// A slot only holds a Part object and hands it over (IPartHost): the part sits
    /// under the slot's anchor (partAnchors) and covers the slot's fixed name
    /// (slotNames). A slot with no Part object shows its fixed name. The bar color
    /// of a part on a ship follows this ship's required level (BarColorOf).
    ///
    /// Clicks come from the Input System (the primary pointer, so touch works too).
    /// HandlePress takes a screen position, so tests can call it without a device.
    /// A press is ignored while a warning dialog is open, and when it has started
    /// a drag in the inventory view.
    ///
    /// All words come from ui_text.json, shown in text elements on the prefab
    /// (TextKeyView). This view sets their numbers.
    ///
    /// slotAreas are the five part slots as drag handles and drop targets, in the
    /// same order. The drag itself is run by InventoryView and moves the Part object.
    ///
    /// spareMarkers are five optional marker sprites, same order. All start
    /// hidden. The HintView turns one on with MarkSpare to point at the marked
    /// part. The marker is fitted to the bounds of its slot area (MarkerFrame),
    /// so it frames exactly one slot. It draws just above the slot area.
    ///
    /// The static event Redrawn fires when a ship view shows another ship (or hides
    /// its ship) and when a sample is shown. The PartSpawner follows it.
    /// </summary>
    // Order -100 runs after InventoryView (-110): the drag-before-click rule needs it.
    [DefaultExecutionOrder(-100)]
    public sealed class ShipView : MonoBehaviour, ISampleView, IPartHost
    {
        private static readonly List<ShipView> active = new List<ShipView>();

        /// <summary>The ship views that are on screen now (active).</summary>
        public static IReadOnlyList<ShipView> Active
        {
            get { return active; }
        }

        /// <summary>Fires after any ship view changed the ship it shows (or a sample was shown).</summary>
        public static event Action Redrawn;

        [Header("Sprites")]
        public SpriteRenderer body;

        [Header("Parts")]
        [Tooltip("Five anchors, in order: engine, hull plate, shield generator, thruster, power core. The Part object of the slot sits under its anchor.")]
        public Transform[] partAnchors = new Transform[GameRules.PartSlotsPerShip];

        [Tooltip("Five fixed slot name objects, same order. Shown while the slot has no Part object, hidden while a part covers it.")]
        public GameObject[] slotNames = new GameObject[GameRules.PartSlotsPerShip];

        [Tooltip("Legacy. The old bar fill sprites, kept only so older specs and editor tools still compile and link. The Part draws the bar now. This view does not use them.")]
        public SpriteRenderer[] barFills = new SpriteRenderer[GameRules.PartSlotsPerShip];

        [Header("Drag and drop")]
        [Tooltip("Five part slot sprites, same order. Each is a drag handle (its bounds are the hit area) and a drop target.")]
        public SpriteRenderer[] slotAreas = new SpriteRenderer[GameRules.PartSlotsPerShip];

        [Header("Spare part marker")]
        [Tooltip("Five marker sprites, same order. Shown by the hint on the marked part's slot and fitted to that slot area's bounds. Optional.")]
        public SpriteRenderer[] spareMarkers = new SpriteRenderer[GameRules.PartSlotsPerShip];

        [Header("Buy and release")]
        [Tooltip("Five buy button sprites, same order. Each is a click area. Active only for an empty or weak slot.")]
        public SpriteRenderer[] buyButtons = new SpriteRenderer[GameRules.PartSlotsPerShip];

        [Tooltip("The release button sprite. Click area of the release button.")]
        public SpriteRenderer releaseButton;

        public Color buyActiveColor = Color.white;
        public Color buyInactiveColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);

        [Header("Text elements (optional)")]
        [Tooltip("Five text elements for the buy buttons, same order. Key buy_button, {0} is the price.")]
        public TextKeyView[] buyTexts = new TextKeyView[GameRules.PartSlotsPerShip];

        [Tooltip("Text on the release button (key release_button).")]
        public TextKeyView releaseText;

        [Tooltip("Ship type name. This view sets its key (type_fighter or type_freighter).")]
        public TextKeyView typeText;

        [Tooltip("Payment. Key payment, {0} is the payment. This view sets the number.")]
        public TextKeyView paymentText;

        [Tooltip("Required level. Key needs, {0} is the level. This view sets the number.")]
        public TextKeyView requiredText;

        [Header("Colors")]
        public Color belowColor = BarColors.Below;
        public Color passesColor = BarColors.Passes;
        [Tooltip("Blue by default. Switch to purple if the ship art is blue.")]
        public Color surplusColor = BarColors.Surplus;

        private BuyRelease buyRelease;
        private WarningView warning;
        private readonly PartSlotHolder holder = new PartSlotHolder();
        private Part[] overrideParts;
        private int surplusMargin;

        /// <summary>The ship shown now, or null for an empty bay.</summary>
        public Ship CurrentShip { get; private set; }

        // Every spare marker starts hidden.
        private void Awake()
        {
            ClearSpareMark();
        }

        private void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
        }

        private void OnDisable()
        {
            active.Remove(this);
        }

        // ---- part host

        /// <summary>The anchor of a slot. Falls back to this view's own object.</summary>
        public Transform PartAnchor(int slot)
        {
            if (partAnchors != null && slot >= 0 && slot < partAnchors.Length && partAnchors[slot] != null)
            {
                return partAnchors[slot];
            }
            return transform;
        }

        /// <summary>Puts a Part object in a slot. It covers the slot's fixed name.</summary>
        public void Attach(int slot, PartView part)
        {
            if (part == null || slot < 0 || slot >= GameRules.PartSlotsPerShip) return;
            if (part.Host != null && PartView.IsAlive(part.Host)) part.Host.Detach(part);

            holder.Set(slot, part);
            Transform t = part.transform;
            t.SetParent(PartAnchor(slot), false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            part.SetHost(this, slot);
            UpdateSlotNames();
        }

        /// <summary>Lets go of a Part object. Its slot looks empty and shows its name.</summary>
        public void Detach(PartView part)
        {
            if (part == null) return;
            holder.Remove(part);
            if (ReferenceEquals(part.Host, this)) part.SetHost(null, -1);
            UpdateSlotNames();
        }

        /// <summary>The Part object in a slot (PartTypes.All order), or null.</summary>
        public PartView PartViewAt(int slot)
        {
            return holder.Get(slot);
        }

        /// <summary>
        /// The part to show in a slot: the ship's part, or the sample part when a
        /// sample condition is shown. Null for an empty slot or an empty bay.
        /// </summary>
        public Part DisplayPart(int slot)
        {
            if (CurrentShip == null || slot < 0 || slot >= GameRules.PartSlotsPerShip) return null;
            if (overrideParts != null && slot < overrideParts.Length && overrideParts[slot] != null)
            {
                return overrideParts[slot];
            }
            return CurrentShip.GetPart(PartTypes.All[slot]);
        }

        /// <summary>Bar color of a part on this ship: the rule of this ship's required level.</summary>
        public Color BarColorOf(Part part)
        {
            if (CurrentShip == null) return belowColor;
            BarBandKind band = BarBand.Of(part, CurrentShip.RequiredLevel, surplusMargin);
            return BarColors.ColorOf(band, belowColor, passesColor, surplusColor);
        }

        private void UpdateSlotNames()
        {
            if (slotNames == null) return;
            for (int i = 0; i < slotNames.Length && i < GameRules.PartSlotsPerShip; i++)
            {
                GameObject go = slotNames[i];
                if (go == null) continue;
                bool want = holder.Get(i) == null;
                if (go.activeSelf != want) go.SetActive(want);
            }
        }

        /// <summary>
        /// Connects the buy and release buttons to the commands and the shared
        /// warning dialog. Call again to connect to others.
        /// </summary>
        public void Bind(BuyRelease commands, WarningView warningView)
        {
            Bind(commands, warningView, null);
        }

        /// <summary>
        /// Like Bind. The content parameter is kept for callers: the text elements
        /// read the shared content of TextKeyView.
        /// </summary>
        public void Bind(BuyRelease commands, WarningView warningView, ContentData contentData)
        {
            buyRelease = commands;
            warning = warningView;
            RefreshButtons();
        }

        /// <summary>
        /// Sample for screenshots: shows the first docked ship of the sample run,
        /// with the sample conditions where given. Only the subject shows the
        /// spare-part marker, on the engine slot. The ship of the run is not changed.
        /// </summary>
        public void ShowSample(Run run, BalanceData balance, bool isSubject, string dialog, int[] conditions)
        {
            Ship ship = SampleSupport.DockFirst(run);
            Bind(run.Commands, null);
            Show(ship, SampleSupport.SurplusMargin(balance), conditions);
            ApplySampleMarker(isSubject);
        }

        /// <summary>
        /// The marker rule of the sample: the subject shows the marker on the
        /// engine slot, any other view shows none.
        /// </summary>
        public void ApplySampleMarker(bool isSubject)
        {
            if (isSubject) MarkSpare(PartType.Engine);
            else ClearSpareMark();
        }

        /// <summary>
        /// Shows the spare-part marker on the slot of a part type (and hides any
        /// other). The marker is fitted to that slot's bounds.
        /// </summary>
        public void MarkSpare(PartType type)
        {
            ClearSpareMark();
            int index = Array.IndexOf(PartTypes.All, type);
            if (index < 0 || spareMarkers == null || index >= spareMarkers.Length) return;
            SpriteRenderer marker = spareMarkers[index];
            if (marker == null) return;
            marker.enabled = true;
            SpriteRenderer area = slotAreas != null && index < slotAreas.Length ? slotAreas[index] : null;
            MarkerFrame.Fit(marker, area);
        }

        /// <summary>Hides every spare-part marker.</summary>
        public void ClearSpareMark()
        {
            if (spareMarkers == null) return;
            for (int i = 0; i < spareMarkers.Length; i++)
            {
                if (spareMarkers[i] != null) spareMarkers[i].enabled = false;
            }
        }

        private void Update()
        {
            RefreshButtons();

            UnityEngine.InputSystem.Pointer pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame)
            {
                HandlePress(pointer.position.ReadValue());
            }
        }

        /// <summary>True when the buy button of slot i (PartTypes.All order) is active.</summary>
        public bool IsBuyActive(int i)
        {
            if (buyRelease == null || CurrentShip == null) return false;
            if (i < 0 || i >= GameRules.PartSlotsPerShip) return false;
            return buyRelease.PreviewBuy(CurrentShip, PartTypes.All[i]).CanBuy;
        }

        private void RefreshButtons()
        {
            if (buyRelease == null || CurrentShip == null) return;

            if (buyTexts != null)
            {
                for (int i = 0; i < buyTexts.Length && i < GameRules.PartSlotsPerShip; i++)
                {
                    if (buyTexts[i] == null) continue;
                    BuyPreview p = buyRelease.PreviewBuy(CurrentShip, PartTypes.All[i]);
                    buyTexts[i].SetArgs(p.Price);
                }
            }

            if (buyButtons == null) return;
            for (int i = 0; i < buyButtons.Length && i < GameRules.PartSlotsPerShip; i++)
            {
                SpriteRenderer b = buyButtons[i];
                if (b == null) continue;
                b.color = IsBuyActive(i) ? buyActiveColor : buyInactiveColor;
            }
        }

        // Sets the keys and numbers of the optional text elements.
        private void UpdateTexts(Ship ship)
        {
            if (typeText != null) typeText.SetKey(UiKeys.ShipTypeKey(ship.Type));
            if (paymentText != null) paymentText.SetArgs(ship.Payment);
            if (requiredText != null) requiredText.SetArgs(ship.RequiredLevel);
        }

        /// <summary>
        /// A press at a screen position (pixels, origin bottom left). Returns true
        /// when it hit a buy or release button. Does nothing while a warning is
        /// open, or when the press started a drag in the inventory view. A press on
        /// an inactive buy button is used up but buys nothing.
        /// </summary>
        public bool HandlePress(Vector2 screenPosition)
        {
            if (buyRelease == null || CurrentShip == null || warning == null) return false;
            if (warning.IsOpen || WarningView.AnyOpen || InventoryView.AnyDragging) return false;

            Vector3 world;
            if (!SpriteScreen.TryScreenToWorld(screenPosition, out world)) return false;

            int count = buyButtons == null ? 0 : buyButtons.Length;
            for (int i = 0; i < count && i < GameRules.PartSlotsPerShip; i++)
            {
                if (!DragVisual.Hits(buyButtons[i], world)) continue;
                if (IsBuyActive(i)) warning.RequestBuy(CurrentShip, PartTypes.All[i]);
                return true;
            }

            if (DragVisual.Hits(releaseButton, world))
            {
                warning.RequestRelease(CurrentShip);
                return true;
            }
            return false;
        }

        /// <summary>Index (PartTypes.All order) of the slot under a world point, or -1.</summary>
        public int SlotAt(Vector3 world)
        {
            int count = slotAreas == null ? 0 : slotAreas.Length;
            for (int i = 0; i < count && i < GameRules.PartSlotsPerShip; i++)
            {
                if (DragVisual.Hits(slotAreas[i], world)) return i;
            }
            return -1;
        }

        /// <summary>
        /// Shows the ship. Pass null to hide the view (empty bay). surplusMargin is
        /// how far above the required level a part counts as surplus.
        /// </summary>
        public void Show(Ship ship, int surplusMargin)
        {
            Show(ship, surplusMargin, null);
        }

        /// <summary>
        /// Shows the ship, with optional sample conditions for the prefab builder's
        /// screenshot. conditionOverrides has one entry per part slot (PartTypes.All
        /// order): 0-100 to show that condition instead of the part's, or -1 to show
        /// the real part. Pass null to show the real parts. The ship is not changed.
        /// </summary>
        public void Show(Ship ship, int margin, int[] conditionOverrides)
        {
            bool shipChanged = ship != CurrentShip;
            if (shipChanged) ClearSpareMark();
            surplusMargin = margin;
            SetOverrides(ship, conditionOverrides);
            CurrentShip = ship;

            if (ship == null)
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
                if (shipChanged && Redrawn != null) Redrawn();
                return;
            }
            if (!gameObject.activeSelf) gameObject.SetActive(true);

            UpdateTexts(ship);
            UpdateSlotNames();
            RefreshButtons();

            if ((shipChanged || conditionOverrides != null) && Redrawn != null) Redrawn();
        }

        private void SetOverrides(Ship ship, int[] conditionOverrides)
        {
            if (ship == null || conditionOverrides == null)
            {
                overrideParts = null;
                return;
            }
            overrideParts = new Part[GameRules.PartSlotsPerShip];
            for (int i = 0; i < overrideParts.Length; i++)
            {
                if (i < conditionOverrides.Length && conditionOverrides[i] >= Part.MinCondition)
                {
                    int condition = Mathf.Clamp(conditionOverrides[i], Part.MinCondition, Part.MaxCondition);
                    overrideParts[i] = new Part(PartTypes.All[i], condition);
                }
            }
        }

        /// <summary>
        /// World bounds of the ship's content: the body and the five slot areas
        /// (static sprites, so the bounds do not change with the parts shown). The
        /// one place that defines what "the ship" covers when it is centered.
        /// Returns false when there is nothing to measure.
        /// </summary>
        public bool TryGetContentBounds(out Bounds bounds)
        {
            bounds = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            Encapsulate(ref bounds, ref any, body);
            int count = slotAreas == null ? 0 : slotAreas.Length;
            for (int i = 0; i < count; i++) Encapsulate(ref bounds, ref any, slotAreas[i]);
            return any;
        }

        private static void Encapsulate(ref Bounds bounds, ref bool any, SpriteRenderer sr)
        {
            if (sr == null || sr.sprite == null) return;
            if (!any)
            {
                bounds = sr.bounds;
                any = true;
            }
            else
            {
                bounds.Encapsulate(sr.bounds);
            }
        }

        /// <summary>
        /// Moves the ship so the center of its content bounds (TryGetContentBounds)
        /// is at worldPoint, in X and Y. Used by both the station view and the prefab
        /// builder, so they center the ship the same way.
        /// </summary>
        public void CenterOn(Vector3 worldPoint)
        {
            Bounds bounds;
            if (!TryGetContentBounds(out bounds)) return;
            Vector3 offset = worldPoint - bounds.center;
            offset.z = 0f;
            transform.position += offset;
        }
    }
}
