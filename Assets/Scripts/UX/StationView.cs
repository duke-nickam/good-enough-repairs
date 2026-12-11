using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// Entry point of the show layer. Add this component to Main.unity by hand.
    /// Loads the balance and the text, creates the Run with the factory and shows
    /// the day start screen. The Run docks the ships and counts the day; this view
    /// only shows them, hands the Run's commands to the other views and starts a
    /// new run on Play again. It decides no rules: every ship and number comes from
    /// Logic, every word from ui_text.json.
    ///
    /// A day begins only when Start is pressed on the day start screen: before it,
    /// no upkeep is charged and no ship docks. The screen opens before day 1, after
    /// Continue and after Play again (on the run end screen).
    ///
    /// Each bay's ship view (a ShipInBay instance) already sits at its bay's
    /// anchor with the anchor's scale, placed by the builder. This view never
    /// moves or scales it: a docked ship shows where its bay's instance is. An
    /// empty bay shows its empty box, which sits at the same anchor. While a ship
    /// flies out of a bay, the box stays hidden until the ship has left. The flight
    /// itself (fly-in, fly-out, holding the next ship back) is run by each ShipView:
    /// this view just keeps handing it the bay's ship every frame.
    ///
    /// The partSpawner makes the Part objects of the ships and the inventory. It
    /// follows the run and the views through events.
    ///
    /// For the builder's screenshots this view is also an ISampleView: every ship
    /// view shows a sample ship, so the sample hides the empty box of each bay that
    /// has a ship view and sets the bay numbers of the box texts. Play is not changed.
    /// </summary>
    public sealed class StationView : MonoBehaviour, ISampleView
    {
        [SerializeField] private int seed = 1;

        /// <summary>
        /// The game data asset that holds the five JSON files (balance and content).
        /// It is passed to the loaders at start.
        /// </summary>
        [SerializeField] private GameDataAsset gameData;

        /// <summary>
        /// Ship view of bay 1 (a ShipInBay instance). It shows the bay 1 ship and
        /// hides itself when the bay is empty.
        /// </summary>
        public ShipView bay1View;

        /// <summary>Ship view of bay 2. Works like bay1View.</summary>
        public ShipView bay2View;

        /// <summary>Ship view of bay 3. Works like bay1View.</summary>
        public ShipView bay3View;

        /// <summary>
        /// Empty box of bay 1: an object shown while the bay has no ship and hidden
        /// when a ship docks. A TextKeyView inside it (key bay_empty) gets the bay
        /// number.
        /// </summary>
        public GameObject bay1Empty;

        /// <summary>Empty box of bay 2. Works like bay1Empty.</summary>
        public GameObject bay2Empty;

        /// <summary>Empty box of bay 3. Works like bay1Empty.</summary>
        public GameObject bay3Empty;

        /// <summary>
        /// Optional inventory panel prefab instance. When assigned, it gets the
        /// run's move and bin commands, and runs the drag and drop.
        /// </summary>
        public InventoryView inventoryView;

        /// <summary>
        /// Optional part spawner prefab instance. It makes and removes the Part
        /// objects of the ships and the inventory from the run's events.
        /// </summary>
        public PartSpawner partSpawner;

        /// <summary>
        /// Optional warning dialog prefab instance. When assigned, it gets the run's
        /// buy and release commands and the mechanic's lines, and the ship view buy
        /// and release buttons use it. Every release goes through it.
        /// </summary>
        public WarningView warningView;

        /// <summary>Optional credits counter prefab instance. Shows the run's credits.</summary>
        public CreditsView creditsView;

        /// <summary>Optional day label prefab instance. Shows "Day N of 7" from the run.</summary>
        public DayView dayView;

        /// <summary>
        /// Optional day start screen prefab instance. It shows before every day and
        /// starts the day with its Start button. With none assigned, the day starts
        /// at once.
        /// </summary>
        public DayStartView dayStartView;

        /// <summary>Optional end-of-day summary prefab instance.</summary>
        public DaySummaryView summaryView;

        /// <summary>
        /// Optional run end screen prefab instance. It opens after the last day's
        /// summary and starts a new run with its Play again button.
        /// </summary>
        public RunEndView runEndView;

        /// <summary>
        /// Optional fallback hint box prefab instance. It shows the mechanic's hint
        /// line and marks the spare part on a ship or in the inventory panel.
        /// </summary>
        public HintView hintView;

        private BalanceData balance;
        private ContentData content;
        private Run run;
        private int runsStarted;
        private int surplusMargin;

        /// <summary>The run being shown, or null before the start.</summary>
        public Run CurrentRun
        {
            get { return run; }
        }

        /// <summary>The ship view of a bay (0-2), or null when the bay has none.</summary>
        private ShipView ViewOf(int bay)
        {
            switch (bay)
            {
                case 0: return bay1View;
                case 1: return bay2View;
                case 2: return bay3View;
                default: return null;
            }
        }

        /// <summary>The empty box of a bay (0-2), or null when the bay has none.</summary>
        private GameObject EmptyOf(int bay)
        {
            switch (bay)
            {
                case 0: return bay1Empty;
                case 1: return bay2Empty;
                case 2: return bay3Empty;
                default: return null;
            }
        }

        private void Awake()
        {
            // The text is loaded once and shared with every view.
            content = ContentLoader.Load(gameData);
            TextKeyView.SetShared(content);

            balance = BalanceLoader.Load(gameData);
            if (balance == null)
            {
                Debug.LogError("[Station] Balance could not be loaded. The station will not start.");
                enabled = false;
                return;
            }

            surplusMargin = BarBand.SurplusMargin(balance.requiredFighterPercent, balance.requiredFreighterPercent);

            StartNewRun();
        }

        // Makes a fresh run (a new seed each time), connects every view to it and
        // shows the day start screen. The day begins when Start is pressed.
        private void StartNewRun()
        {
            Disconnect();

            Run newRun = RunFactory.Create(balance, content, seed + runsStarted);
            runsStarted++;

            newRun.Commands.PartBought += OnPartBought;

            if (inventoryView != null) inventoryView.Bind(newRun.Moves, balance);
            if (partSpawner != null) partSpawner.Bind(newRun, inventoryView);
            if (warningView != null) warningView.Bind(newRun.Commands, content);
            for (int bay = 0; bay < GameRules.DockingBays; bay++)
            {
                ShipView v = ViewOf(bay);
                if (v != null) v.Bind(newRun.Commands, warningView, content);
            }
            if (creditsView != null) creditsView.Bind(newRun);
            if (dayView != null) dayView.Bind(newRun);
            if (summaryView != null) summaryView.Bind(newRun, OnContinued);
            if (runEndView != null) runEndView.Bind(newRun, OnPlayAgain);
            if (hintView != null) hintView.Bind(newRun, inventoryView);

            ShowRun(newRun, surplusMargin);

            if (dayStartView != null) dayStartView.Bind(newRun, null);
            else newRun.StartDay();
        }

        /// <summary>
        /// Starts showing a run: follows its dock and leave events and shows every
        /// bay now (ship views and empty boxes). Does not move or scale any view.
        /// surplusMargin is how far above the required level a part counts as surplus.
        /// </summary>
        public void ShowRun(Run newRun, int margin)
        {
            Unsubscribe();
            run = newRun;
            surplusMargin = margin;
            if (run == null) return;

            run.Bays.ShipDocked += OnShipDocked;
            run.Bays.ShipLeft += OnShipLeft;

            SetBayNumbers();
            RefreshBays();
        }

        // Gives the text inside each empty box its bay number ({0} in bay_empty).
        private void SetBayNumbers()
        {
            for (int bay = 0; bay < GameRules.DockingBays; bay++)
            {
                GameObject box = EmptyOf(bay);
                if (box == null) continue;
                TextKeyView label = box.GetComponentInChildren<TextKeyView>(true);
                if (label != null) label.SetArgs(bay + 1);
            }
        }

        /// <summary>The builder's sample request, shown as this view's game sample below.</summary>
        public void ShowSample(SampleRequest request)
        {
            ShowSample(SampleSupport.NewRun(request.Seed), SampleSupport.Balance, request.IsSubject,
                SampleSupport.Dialog(request), SampleSupport.Conditions(request));
        }

        /// <summary>
        /// Sample for the builder's screenshots. Every ship view shows a sample ship,
        /// so each bay that has a ship view holds a ship: its empty box is hidden, as
        /// in play. The box texts get their bay numbers. Needs no run and changes no
        /// rules. The builder reloads the scene afterwards, so nothing is saved.
        /// </summary>
        public void ShowSample(Run sampleRun, BalanceData sampleBalance, bool isSubject, string dialog,
            int[] conditions)
        {
            SetBayNumbers();
            for (int bay = 0; bay < GameRules.DockingBays; bay++)
            {
                GameObject box = EmptyOf(bay);
                if (box == null || ViewOf(bay) == null) continue;
                if (box.activeSelf) box.SetActive(false);
            }
        }

        /// <summary>The station has nothing to center.</summary>
        public void CenterOn(Vector3 worldPoint)
        {
        }

        private void Unsubscribe()
        {
            if (run == null) return;
            run.Bays.ShipDocked -= OnShipDocked;
            run.Bays.ShipLeft -= OnShipLeft;
        }

        private void Disconnect()
        {
            if (run == null) return;
            Unsubscribe();
            run.Commands.PartBought -= OnPartBought;
            if (partSpawner != null) partSpawner.Unbind();
            if (hintView != null) hintView.Unbind();
            if (dayStartView != null) dayStartView.Unbind();
            if (runEndView != null) runEndView.Unbind();
            run = null;
        }

        // After Continue the run waits before the next day: show the day start screen.
        private void OnContinued()
        {
            if (run == null) return;
            if (dayStartView != null) dayStartView.Open();
            else run.StartDay();
        }

        private void OnPlayAgain()
        {
            StartNewRun();
        }

        private void Update()
        {
            // Keeps the bars current while parts change.
            RefreshBays();
        }

        /// <summary>Shows every bay: its ship view, or its empty box.</summary>
        public void RefreshBays()
        {
            if (run == null) return;
            for (int bay = 0; bay < GameRules.DockingBays; bay++) ShowBay(bay);
        }

        private void ShowBay(int bay)
        {
            Ship ship = run.Bays.GetShip(bay);

            ShipView v = ViewOf(bay);
            if (v != null) v.Show(ship, surplusMargin);

            GameObject box = EmptyOf(bay);
            if (box != null)
            {
                // The box waits while a released ship is still flying out of the bay.
                bool want = ship == null && (v == null || !v.IsFlying);
                if (box.activeSelf != want) box.SetActive(want);
            }
        }

        private void OnDestroy()
        {
            Disconnect();
        }

        private void OnShipDocked(Ship ship, int bay)
        {
            if (bay >= 0 && bay < GameRules.DockingBays) ShowBay(bay);
        }

        private void OnShipLeft(Ship ship, int bay)
        {
            if (bay >= 0 && bay < GameRules.DockingBays) ShowBay(bay);
        }

        // A bought part can send the old part to the inventory: redraw the panel.
        private void OnPartBought(BuyResult result)
        {
            if (inventoryView != null) inventoryView.Refresh();
        }
    }
}
