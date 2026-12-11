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
    /// The ship picture: fighterPicture and freighterPicture are two sprite
    /// renderers. Only the one that matches the shown ship's type is shown. An
    /// empty bay shows neither. A picture that is not connected is skipped.
    ///
    /// Flight (show layer only): a newly docked ship's picture starts off the left
    /// screen edge and flies to its pad. The ship's UI group (every direct child of
    /// this object except the two pictures: panel, parts, buy and release buttons)
    /// is shown only after it has landed. On release the group hides and the
    /// picture flies off to the right edge; the picture and ship shown during the
    /// fly-out are the released ship's. A ship that docks meanwhile in the same bay
    /// is held back and starts flying in only after the released one has left.
    /// While a ship flies, this bay refuses drag, buy and release (IsFlying). The
    /// times are in flightSettings. The screen edges come from the main camera. Without
    /// a camera (or outside play mode) there is no flight: the ship shows at once.
    ///
    /// The parts themselves are Part objects (PartView) made by the PartSpawner.
    /// A slot only holds a Part object and hands it over (IPartHost): the part sits
    /// under the slot's anchor (partAnchors) and covers the slot's fixed name
    /// (slotNames). A slot with no Part object shows its fixed name. The bar color
    /// of a part on a ship follows this ship's required level (BarColorOf). The
    /// spare-part marker belongs to the Part object, not to the slot.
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

        [Tooltip("Picture of a fighter. Shown only while a fighter is docked.")]
        public SpriteRenderer fighterPicture;

        [Tooltip("Picture of a freighter. Shown only while a freighter is docked.")]
        public SpriteRenderer freighterPicture;

        [Header("Flight")]
        [Tooltip("Fly-in and fly-out times in seconds.")]
        public ShipFlightSettings flightSettings = new ShipFlightSettings();

        [SerializeField] private AnimationCurve flightX;
        [SerializeField] private AnimationCurve flightY;
        [SerializeField] private float flightEndWidth = 20f;
        [SerializeField] private float flightEndHeight = 8f;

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

        // flight
        private ShipFlight flight;
        private bool edgesFixed;
        private float edgeLeftX;
        private float edgeRightX;
        private Ship pendingShip;
        private int pendingMargin;
        private int[] pendingOverrides;
        private bool homeCaptured;
        private Vector3 homeFighter;
        private Vector3 homeFreighter;
        private readonly List<Transform> groupChildren = new List<Transform>();
        private readonly List<bool> groupStates = new List<bool>();
        private bool groupHidden;

        /// <summary>The ship shown now, or null for an empty bay.</summary>
        public Ship CurrentShip { get; private set; }

        /// <summary>True while this bay's ship flies in or out. Drag, buy and release are refused.</summary>
        public bool IsFlying
        {
            get { return flight != null && flight.IsLocked; }
        }

        /// <summary>The phase of this bay's flight.</summary>
        public FlightPhase FlightState
        {
            get { return flight == null ? FlightPhase.Empty : flight.Phase; }
        }

        /// <summary>True while the ship's UI group (panel, parts, buttons) is hidden for the flight.</summary>
        public bool UiHidden
        {
            get { return groupHidden; }
        }

        private void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
        }

        private void OnDisable()
        {
            active.Remove(this);
        }

        // ---- flight

        /// <summary>
        /// Uses fixed world X values for the left and right screen edges instead of
        /// the camera, and turns the flight on even outside play mode. For tests.
        /// </summary>
        public void UseFlightEdges(float leftX, float rightX)
        {
            edgesFixed = true;
            edgeLeftX = leftX;
            edgeRightX = rightX;
        }

        private bool FlightAvailable()
        {
            if (flightSettings == null) return false;
            if (edgesFixed) return true;
            return Application.isPlaying && Camera.main != null;
        }

        private bool TryGetEdges(out float left, out float right)
        {
            if (edgesFixed)
            {
                left = edgeLeftX;
                right = edgeRightX;
                return true;
            }
            left = 0f;
            right = 0f;
            Camera cam = Camera.main;
            if (cam == null) return false;
            float depth = Mathf.Abs(cam.transform.position.z);
            left = cam.ViewportToWorldPoint(new Vector3(0f, 0.5f, depth)).x;
            right = cam.ViewportToWorldPoint(new Vector3(1f, 0.5f, depth)).x;
            return true;
        }

        private void EnsureFlight()
        {
            if (flight == null) flight = new ShipFlight(flightSettings);
            CaptureHome();
        }

        private void CaptureHome()
        {
            if (homeCaptured) return;
            homeCaptured = true;
            if (fighterPicture != null) homeFighter = fighterPicture.transform.localPosition;
            if (freighterPicture != null) homeFreighter = freighterPicture.transform.localPosition;
        }

        private void PutPicturesHome()
        {
            if (!homeCaptured) return;
            if (fighterPicture != null) fighterPicture.transform.localPosition = homeFighter;
            if (freighterPicture != null) freighterPicture.transform.localPosition = homeFreighter;
        }

        // Puts both pictures at the flight position, between the edges and the pad.
        private void PlacePictures()
        {
            if (flight == null) return;
            PlacePicturesAt(flight.Position);
        }

        // Puts both pictures at a flight position: 0 left edge, 1 pad, 2 right edge.
        private void PlacePicturesAt(float pos)
        {
            float left;
            float right;
            if (!TryGetEdges(out left, out right))
            {
                PutPicturesHome();
                return;
            }
            PlacePicture(fighterPicture, homeFighter, left, right, pos);
            PlacePicture(freighterPicture, homeFreighter, left, right, pos);
        }

        private void PlacePicture(SpriteRenderer picture, Vector3 homeLocal, float left, float right, float pos)
        {
            if (picture == null) return;
            Vector3 pad = transform.TransformPoint(homeLocal);
            float half = picture.sprite != null
                ? picture.sprite.bounds.size.x * Mathf.Abs(picture.transform.lossyScale.x) * 0.5f
                : 0f;
            //float x = pos <= 1f
            //    ? Mathf.Lerp(left - half, pad.x, pos)
            //    : Mathf.Lerp(pad.x, right + half, pos - 1f);

            float posX = pos <= 1
                ? flightX.Evaluate(pos)
                : flightX.Evaluate(2 - pos);

            float x = pos <= 1f
                ? Mathf.Lerp(pad.x - flightEndWidth, pad.x, posX)
                : Mathf.Lerp(pad.x + flightEndWidth, pad.x, posX);

            float posY = pos < 1
                ? flightY.Evaluate(pos)
                : flightY.Evaluate(2 - pos);

            float y = pos <= 1f
                ? Mathf.Lerp(pad.y + flightEndHeight, pad.y, posY)
                : Mathf.Lerp(pad.y + flightEndHeight, pad.y, posY);

            //picture.transform.position = new Vector3(x, pad.y, pad.z);
            picture.transform.position = new Vector3(x, y, pad.z);
        }

        // Hides or shows the UI group: every direct child except the two pictures.
        // The old active states are kept and restored.
        private void SetGroupVisible(bool visible)
        {
            if (visible == !groupHidden) return;
            if (!visible)
            {
                groupChildren.Clear();
                groupStates.Clear();
                Transform fp = fighterPicture != null ? fighterPicture.transform : null;
                Transform gp = freighterPicture != null ? freighterPicture.transform : null;
                for (int i = 0; i < transform.childCount; i++)
                {
                    Transform c = transform.GetChild(i);
                    if (c == fp || c == gp) continue;
                    groupChildren.Add(c);
                    groupStates.Add(c.gameObject.activeSelf);
                    c.gameObject.SetActive(false);
                }
                groupHidden = true;
            }
            else
            {
                for (int i = 0; i < groupChildren.Count; i++)
                {
                    if (groupChildren[i] != null) groupChildren[i].gameObject.SetActive(groupStates[i]);
                }
                groupChildren.Clear();
                groupStates.Clear();
                groupHidden = false;
                UpdateSlotNames();
            }
        }

        private void BeginArrival()
        {
            flight.Arrive();
            SetGroupVisible(false);
            PlacePictures();
        }

        private void BeginDeparture()
        {
            flight.Depart();
            SetGroupVisible(false);
            PlacePictures();
        }

        // Leaves flight mode: everything shows at once, as without flight.
        private void LeaveFlight()
        {
            if (flight == null) return;
            flight.Reset();
            pendingShip = null;
            pendingOverrides = null;
            SetGroupVisible(true);
            PutPicturesHome();
        }

        /// <summary>
        /// Moves the flight on by deltaTime seconds. Update calls it with the frame
        /// time; tests call it with a chosen time.
        /// </summary>
        public void Step(float deltaTime)
        {
            if (flight == null || !FlightAvailable()) return;
            FlightPhase before = flight.Phase;
            if (before == FlightPhase.Empty || before == FlightPhase.Landed) return;

            flight.Step(deltaTime);
            FlightPhase after = flight.Phase;

            if (before == FlightPhase.FlyingIn && after == FlightPhase.Landed)
            {
                SetGroupVisible(true);
            }
            else if (before == FlightPhase.FlyingOut && after != FlightPhase.FlyingOut)
            {
                if (after == FlightPhase.FlyingIn && pendingShip != null)
                {
                    Ship next = pendingShip;
                    int margin = pendingMargin;
                    int[] overrides = pendingOverrides;
                    pendingShip = null;
                    pendingOverrides = null;
                    ShowNow(next, margin, overrides);
                }
                else
                {
                    pendingShip = null;
                    pendingOverrides = null;
                    // The picture ends off the right edge, also when the view hides.
                    PlacePicturesAt(2f);
                    ShowNow(null, surplusMargin, null);
                }
            }

            if (gameObject.activeSelf) PlacePictures();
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
            // While the UI group is hidden for the flight, the names stay hidden too.
            if (groupHidden) return;
            if (slotNames == null) return;
            for (int i = 0; i < slotNames.Length && i < GameRules.PartSlotsPerShip; i++)
            {
                GameObject go = slotNames[i];
                if (go == null) continue;
                bool want = holder.Get(i) == null;
                if (go.activeSelf != want) go.SetActive(want);
            }
        }

        // Shows the picture that matches the ship's type, and hides the other.
        // A null ship (empty bay) hides both. A picture that is not connected is skipped.
        private void UpdatePicture(Ship ship)
        {
            bool fighter = ship != null && ship.Type == ShipType.Fighter;
            bool freighter = ship != null && ship.Type == ShipType.Freighter;
            if (fighterPicture != null) fighterPicture.enabled = fighter;
            if (freighterPicture != null) freighterPicture.enabled = freighter;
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

        /// <summary>The builder's sample request, shown as this view's game sample below.</summary>
        public void ShowSample(SampleRequest request)
        {
            ShowSample(SampleSupport.NewRun(request.Seed), SampleSupport.Balance, request.IsSubject,
                SampleSupport.Dialog(request), SampleSupport.Conditions(request));
        }

        /// <summary>
        /// Sample for screenshots: shows the first docked ship of the sample run,
        /// with the sample conditions where given. Only the subject shows the
        /// spare-part marker, on the Part object of the engine. The ship of the run
        /// is not changed.
        /// </summary>
        public void ShowSample(Run run, BalanceData balance, bool isSubject, string dialog, int[] conditions)
        {
            Ship ship = SampleSupport.DockFirst(run);
            Bind(run.Commands, null);
            Show(ship, SampleSupport.SurplusMargin(balance), conditions);
            if (!isSubject) return;

            PartSpawner spawner = PartSpawner.FindInScene();
            if (spawner != null) spawner.Mark(DisplayPart(Array.IndexOf(PartTypes.All, PartType.Engine)));
        }

        private void Update()
        {
            Step(Time.deltaTime);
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
        /// open, while this bay's ship flies, or when the press started a drag in
        /// the inventory view. A press on an inactive buy button is used up but buys
        /// nothing.
        /// </summary>
        public bool HandlePress(Vector2 screenPosition)
        {
            if (buyRelease == null || CurrentShip == null || warning == null) return false;
            if (IsFlying) return false;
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

        /// <summary>Index (PartTypes.All order) of the slot under a world point, or -1. Always -1 while the ship flies.</summary>
        public int SlotAt(Vector3 world)
        {
            if (IsFlying) return -1;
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
        ///
        /// With flight: a new ship starts flying in, null sends the shown ship off
        /// to the right, and a ship that comes while another flies out is held back
        /// until that one has left.
        /// </summary>
        public void Show(Ship ship, int margin, int[] conditionOverrides)
        {
            if (!FlightAvailable())
            {
                LeaveFlight();
                ShowNow(ship, margin, conditionOverrides);
                return;
            }

            EnsureFlight();
            FlightPhase phase = flight.Phase;

            if (ship == null)
            {
                if (phase == FlightPhase.FlyingOut)
                {
                    pendingShip = null;
                    pendingOverrides = null;
                    flight.CancelPending();
                    return;
                }
                if (phase == FlightPhase.Empty || CurrentShip == null)
                {
                    ShowNow(null, margin, conditionOverrides);
                    return;
                }
                // The shown ship leaves. It stays shown (picture only) while it flies.
                BeginDeparture();
                return;
            }

            if (phase == FlightPhase.FlyingOut)
            {
                pendingShip = ship;
                pendingMargin = margin;
                pendingOverrides = conditionOverrides;
                flight.Arrive();
                return;
            }

            if (ship == CurrentShip)
            {
                ShowNow(ship, margin, conditionOverrides);
                return;
            }

            ShowNow(ship, margin, conditionOverrides);
            BeginArrival();
        }

        // Shows the ship at once, with no flight.
        private void ShowNow(Ship ship, int margin, int[] conditionOverrides)
        {
            bool shipChanged = ship != CurrentShip;
            surplusMargin = margin;
            SetOverrides(ship, conditionOverrides);
            CurrentShip = ship;
            UpdatePicture(ship);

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
