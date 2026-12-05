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
    /// Shared drag helper for sprites. A drag lifts a sprite (and its children)
    /// above the others and moves it with the pointer. End puts it back exactly
    /// where it was, which is the snap back of a refused move. No rules here.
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
    /// A ship shown with sprites. Put it on a prefab. It shows a ship body and five
    /// part condition bars (in PartTypes.All order: engine, hull plate, shield
    /// generator, thruster, power core), a buy button next to each slot and a
    /// release button. It only displays what it is given and holds no rules: the
    /// buy buttons are active when the #101 buy preview says CanBuy, and a click
    /// asks the WarningView to show the warning.
    ///
    /// Clicks come from the Input System (the primary pointer, so touch works too).
    /// HandlePress takes a screen position, so tests can call it without a device.
    /// A press is ignored while a warning dialog is open, and when it has started
    /// a drag in the inventory view.
    ///
    /// All words come from ui_text.json, shown in text elements on the prefab
    /// (TextKeyView). This view sets their numbers.
    ///
    /// Each bar fill is a SpriteRenderer whose sprite pivot is on the left edge.
    /// Its X scale at start is the full bar (100%); Show scales it to the part's
    /// condition and colors it.
    ///
    /// slotAreas are the five part slots as drag handles and drop targets, in the
    /// same order. The drag itself is run by InventoryView.
    ///
    /// spareMarkers are five optional marker sprites, same order. All start
    /// hidden. The HintView turns one on with MarkSpare to point at the marked
    /// part. The marker is fitted to the bounds of its slot area (MarkerFrame),
    /// so it frames exactly one slot. It draws just above the slot area and
    /// below the bar fill and the labels.
    /// </summary>
    // Order -100 runs after InventoryView (-110): the drag-before-click rule needs it.
    [DefaultExecutionOrder(-100)]
    public sealed class ShipView : MonoBehaviour, ISampleView
    {
        private static readonly List<ShipView> active = new List<ShipView>();

        /// <summary>The ship views that are on screen now (active).</summary>
        public static IReadOnlyList<ShipView> Active
        {
            get { return active; }
        }

        [Header("Sprites")]
        public SpriteRenderer body;

        [Tooltip("Five bar fills, in order: engine, hull plate, shield generator, thruster, power core.")]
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

        private Vector3[] fullScales;
        private BuyRelease buyRelease;
        private WarningView warning;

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
        public void Show(Ship ship, int surplusMargin, int[] conditionOverrides)
        {
            if (ship != CurrentShip) ClearSpareMark();
            CurrentShip = ship;
            if (ship == null)
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
                return;
            }
            if (!gameObject.activeSelf) gameObject.SetActive(true);

            CaptureScales();
            UpdateTexts(ship);

            PartType[] types = PartTypes.All;
            int count = barFills == null ? 0 : barFills.Length;
            for (int i = 0; i < types.Length && i < count; i++)
            {
                SpriteRenderer fill = barFills[i];
                if (fill == null) continue;

                Part part = ship.GetPart(types[i]);
                bool overridden = conditionOverrides != null && i < conditionOverrides.Length &&
                    conditionOverrides[i] >= Part.MinCondition;

                int condition;
                BarBandKind band;
                if (overridden)
                {
                    condition = Mathf.Clamp(conditionOverrides[i], Part.MinCondition, Part.MaxCondition);
                    band = BarBand.Of(condition, ship.RequiredLevel, surplusMargin);
                }
                else
                {
                    condition = part == null ? Part.MinCondition : part.Condition;
                    band = BarBand.Of(part, ship.RequiredLevel, surplusMargin);
                }
                float fraction = Mathf.Clamp01(condition / (float)Part.MaxCondition);

                Vector3 full = fullScales[i];
                fill.transform.localScale = new Vector3(full.x * fraction, full.y, full.z);
                fill.color = BarColors.ColorOf(band, belowColor, passesColor, surplusColor);
            }

            RefreshButtons();
        }

        /// <summary>
        /// World bounds of the ship's content: the body and all bar fills at full
        /// length (so the bounds do not change with the conditions shown). The one
        /// place that defines what "the ship" covers when it is centered. Returns
        /// false when there is nothing to measure.
        /// </summary>
        public bool TryGetContentBounds(out Bounds bounds)
        {
            bounds = new Bounds(transform.position, Vector3.zero);
            bool any = false;

            if (body != null && body.sprite != null)
            {
                bounds = body.bounds;
                any = true;
            }

            CaptureScales();
            int count = barFills == null ? 0 : barFills.Length;
            for (int i = 0; i < count; i++)
            {
                SpriteRenderer fill = barFills[i];
                if (fill == null || fill.sprite == null) continue;

                Transform ft = fill.transform;
                Matrix4x4 parentToWorld = ft.parent == null ? Matrix4x4.identity : ft.parent.localToWorldMatrix;
                Matrix4x4 fullToWorld = parentToWorld *
                    Matrix4x4.TRS(ft.localPosition, ft.localRotation, fullScales[i]);

                Bounds local = fill.sprite.bounds;
                Vector3 c = local.center;
                Vector3 e = local.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        Vector3 corner = fullToWorld.MultiplyPoint3x4(
                            new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z));
                        if (!any)
                        {
                            bounds = new Bounds(corner, Vector3.zero);
                            any = true;
                        }
                        else
                        {
                            bounds.Encapsulate(corner);
                        }
                    }
                }
            }
            return any;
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

        private void CaptureScales()
        {
            if (fullScales != null && barFills != null && fullScales.Length == barFills.Length) return;
            int count = barFills == null ? 0 : barFills.Length;
            fullScales = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                fullScales[i] = barFills[i] == null ? Vector3.one : barFills[i].transform.localScale;
            }
        }
    }
}
