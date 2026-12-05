using System;
using System.Collections.Generic;

namespace GoodEnoughRepairs
{
    /// <summary>Where the run is in its day flow.</summary>
    public enum RunPhase
    {
        /// <summary>Waiting for the start-the-day command.</summary>
        BeforeDay,
        /// <summary>A day is being played.</summary>
        InDay,
        /// <summary>The day ended and its summary is shown; waiting for continue.</summary>
        DayEnded,
        /// <summary>The run is over.</summary>
        Over
    }

    /// <summary>How a finished run ended.</summary>
    public enum RunOutcome
    {
        None,
        Won,
        Bankrupt
    }

    /// <summary>Why a run command was refused.</summary>
    public enum RunRefusal
    {
        None,
        RunOver,
        DayInProgress,
        SummaryPending,
        NoDayEnded,
        RunNotOver
    }

    /// <summary>Day type names, as used in the text keys day_type_quiet and day_type_busy.</summary>
    public static class DayTypes
    {
        public const string Quiet = "quiet";
        public const string Busy = "busy";
    }

    /// <summary>Result of start-the-day or continue. Refusals never throw.</summary>
    public sealed class RunResult
    {
        public bool Success { get; private set; }
        public RunRefusal Reason { get; private set; }

        private RunResult(bool success, RunRefusal reason)
        {
            Success = success;
            Reason = reason;
        }

        internal static RunResult Ok()
        {
            return new RunResult(true, RunRefusal.None);
        }

        internal static RunResult Refused(RunRefusal reason)
        {
            return new RunResult(false, reason);
        }
    }

    /// <summary>
    /// The whole game as code. Holds credits, the bays, the inventory and the day flow.
    /// Every day is a quiet day with a fixed ship count from balance.json: ships arrive
    /// one by one (up to 3 docked), and the day ends when the last one is released.
    /// Upkeep is charged when the day starts. Credits may go below 0 during the day;
    /// bankruptcy is checked only at day end. The run ends on bankruptcy or after the
    /// last day. After the last summary, OpenRunEnd shows the run end screen.
    /// Events fire after the state has changed. Make a run with RunFactory.
    ///
    /// Fallback hint: once per run, the first time the credits drop below the day's
    /// starting balance (the credits after upkeep) while no part has been moved
    /// between two ships, the run fires FallbackHint with a mechanic line and a
    /// spare part on screen. With no spare part on screen it stays armed.
    /// </summary>
    public sealed class Run
    {
        private readonly BalanceData balance;
        private readonly ContentData content;
        private readonly int seed;
        private readonly Random shipRng;
        private readonly DockingBays bays = new DockingBays();
        private readonly Inventory inventory = new Inventory();
        private readonly PartMoves moves;
        private readonly BuyRelease buyRelease;
        private readonly int lastDay;
        private readonly Dictionary<Part, Ship> owners = new Dictionary<Part, Ship>();

        private RunPhase phase = RunPhase.BeforeDay;
        private RunOutcome outcome = RunOutcome.None;
        private int credits;
        private int day = 1;
        private DayBalance dayConfig;
        private int shipsInDay;
        private int shipsCreated;
        private int shipsReleased;
        private int baselineCredits;
        private int earned;
        private int spent;
        private int upkeepPaid;
        private int shipsRepaired;
        private int totalEarned;
        private DaySummary lastSummary;
        private RunEndSummary endSummary;

        private bool movedBetweenShips;
        private bool hintFired;
        private bool trackDrops;
        private bool dropPending;
        private int dayStartCredits;

        /// <summary>Credits changed: the new total and the change.</summary>
        public event Action<int, int> CreditsChanged;

        /// <summary>A day started (upkeep already charged): the day number and its ship count.</summary>
        public event Action<int, int> DayStarted;

        /// <summary>A day ended, with its summary.</summary>
        public event Action<DaySummary> DayEnded;

        /// <summary>The balance was below 0 at day end.</summary>
        public event Action<DaySummary> Bankrupt;

        /// <summary>The run ended, with how.</summary>
        public event Action<RunOutcome> RunEnded;

        /// <summary>The run end screen was opened (after the last summary), with what it shows.</summary>
        public event Action<RunEndSummary> RunEndOpened;

        /// <summary>
        /// The fallback hint: fires once per run, after the state changed. It carries
        /// the mechanic line and a spare part on a docked ship or in the inventory.
        /// Listeners must not change state.
        /// </summary>
        public event Action<FallbackHintInfo> FallbackHint;

        internal Run(BalanceData balance, ContentData content, int seed)
        {
            if (balance == null) throw new ArgumentNullException("balance");
            this.balance = balance;
            this.content = content ?? ContentData.Empty();
            this.seed = seed;

            // Derived streams: one for ships (a junkyard stream joins later).
            Random master = new Random(seed);
            shipRng = new Random(master.Next());

            moves = new PartMoves(inventory, balance);
            buyRelease = new BuyRelease(bays, inventory, balance);
            moves.PartBinned += OnBinned;
            moves.PartMoved += OnMoved;
            buyRelease.PartBought += OnBought;
            buyRelease.ShipReleased += OnReleased;

            lastDay = GameRules.RunDays;
            credits = balance.startingCredits;
            baselineCredits = credits;
            dayConfig = GetDayBalance(day);
        }

        // ---- reading state ----

        public BalanceData Balance { get { return balance; } }
        public ContentData Content { get { return content; } }
        public int Seed { get { return seed; } }
        public int Credits { get { return credits; } }
        /// <summary>The current day, 1 to 7. During the day-ended phase it is the day that ended.</summary>
        public int Day { get { return day; } }
        /// <summary>The number of days in a run (the GDD constant, 7).</summary>
        public int TotalDays { get { return lastDay; } }
        /// <summary>
        /// The type of the current day. Quiet for every day today; the busy days of
        /// epic #61 change it here, in one place.
        /// </summary>
        public string DayType { get { return DayTypes.Quiet; } }
        public RunPhase Phase { get { return phase; } }
        public RunOutcome Outcome { get { return outcome; } }
        public bool IsOver { get { return phase == RunPhase.Over; } }
        public DockingBays Bays { get { return bays; } }
        public Inventory Inventory { get { return inventory; } }
        /// <summary>
        /// The run's own move and bin commands. Views bind to these, so every
        /// credit change goes through the run.
        /// </summary>
        public PartMoves Moves { get { return moves; } }
        /// <summary>
        /// The run's own buy and release commands (with previews). Views bind to
        /// these, so every credit change goes through the run.
        /// </summary>
        public BuyRelease Commands { get { return buyRelease; } }
        /// <summary>The last finished day's summary, or null.</summary>
        public DaySummary LastSummary { get { return lastSummary; } }
        /// <summary>What the run end screen shows (set when the run ends), or null while the run goes on.</summary>
        public RunEndSummary EndSummary { get { return endSummary; } }
        /// <summary>Ships released without any penalty fill, over the run.</summary>
        public int ShipsRepaired { get { return shipsRepaired; } }
        /// <summary>Credits earned over the run (payments and scrap).</summary>
        public int TotalEarned { get { return totalEarned; } }
        /// <summary>Ships in today's fixed count.</summary>
        public int ShipsInDay { get { return shipsInDay; } }
        /// <summary>True once the fallback hint has fired in this run.</summary>
        public bool HintFired { get { return hintFired; } }
        /// <summary>True once the player has moved a part from one ship to another in this run.</summary>
        public bool PartsMovedBetweenShips { get { return movedBetweenShips; } }
        /// <summary>Ships of today not yet released (docked or still to come).</summary>
        public int ShipsLeftInDay
        {
            get { return phase == RunPhase.InDay ? shipsInDay - shipsReleased : 0; }
        }

        // ---- day commands ----

        /// <summary>Starts the day: charges upkeep, then the first ships dock.</summary>
        public RunResult StartDay()
        {
            if (phase == RunPhase.Over) return RunResult.Refused(RunRefusal.RunOver);
            if (phase == RunPhase.InDay) return RunResult.Refused(RunRefusal.DayInProgress);
            if (phase == RunPhase.DayEnded) return RunResult.Refused(RunRefusal.SummaryPending);

            dayConfig = GetDayBalance(day);
            shipsInDay = dayConfig.ships < 0 ? 0 : dayConfig.ships;
            shipsCreated = 0;
            shipsReleased = 0;
            phase = RunPhase.InDay;

            // Upkeep is not a player drop: the day's starting balance is taken after it.
            trackDrops = false;
            dropPending = false;
            upkeepPaid = balance.upkeep;
            Change(-upkeepPaid);
            dayStartCredits = credits;
            trackDrops = true;

            Action<int, int> handler = DayStarted;
            if (handler != null) handler(day, shipsInDay);

            while (shipsCreated < shipsInDay && !bays.IsFull) DockNext();
            if (shipsInDay == 0) EndDay();
            return RunResult.Ok();
        }

        /// <summary>After a day summary: moves on to the next day.</summary>
        public RunResult Continue()
        {
            if (phase == RunPhase.Over) return RunResult.Refused(RunRefusal.RunOver);
            if (phase != RunPhase.DayEnded) return RunResult.Refused(RunRefusal.NoDayEnded);
            day++;
            phase = RunPhase.BeforeDay;
            return RunResult.Ok();
        }

        /// <summary>
        /// After the last day summary (day 7 or a bankruptcy): opens the run end
        /// screen. Refused while the run goes on.
        /// </summary>
        public RunResult OpenRunEnd()
        {
            if (phase != RunPhase.Over || endSummary == null) return RunResult.Refused(RunRefusal.RunNotOver);
            Action<RunEndSummary> handler = RunEndOpened;
            if (handler != null) handler(endSummary);
            return RunResult.Ok();
        }

        // ---- player commands (pass through; credits follow from the events) ----

        public MoveResult Move(PartSlot from, PartSlot to)
        {
            return moves.Move(from, to);
        }

        public BinResult Bin(PartSlot slot)
        {
            return moves.Bin(slot);
        }

        public BuyPreview PreviewBuy(Ship ship, PartType type)
        {
            return buyRelease.PreviewBuy(ship, type);
        }

        public BuyResult Buy(Ship ship, PartType type)
        {
            return buyRelease.Buy(ship, type);
        }

        public ReleasePreview PreviewRelease(Ship ship)
        {
            return buyRelease.PreviewRelease(ship);
        }

        public ReleaseResult Release(Ship ship)
        {
            return buyRelease.Release(ship);
        }

        // ---- internals ----

        private DayBalance GetDayBalance(int number)
        {
            DayBalance[] list = balance.days;
            if (list == null || list.Length == 0) return new DayBalance { day = number, type = "quiet" };
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] != null && list[i].day == number) return list[i];
            }
            int index = number - 1;
            if (index < 0) index = 0;
            if (index >= list.Length) index = list.Length - 1;
            return list[index] ?? new DayBalance { day = number, type = "quiet" };
        }

        private void Change(int delta)
        {
            if (delta == 0) return;
            credits += delta;
            if (trackDrops && delta < 0 && credits < dayStartCredits) dropPending = true;
            Action<int, int> handler = CreditsChanged;
            if (handler != null) handler(credits, delta);
        }

        private void Earn(int amount)
        {
            earned += amount;
            totalEarned += amount;
        }

        private void OnBinned(BinResult r)
        {
            Earn(r.ScrapAmount);
            Change(r.ScrapAmount);
            RebuildOwners();
        }

        private void OnMoved(MoveResult r)
        {
            if (!movedBetweenShips && DetectMoveBetweenShips()) movedBetweenShips = true;
            RebuildOwners();
        }

        private void OnBought(BuyResult r)
        {
            spent += r.Price;
            int scrap = r.OldPartBinned ? r.ScrapAmount : 0;
            Earn(scrap);
            Change(scrap - r.Price);
            RebuildOwners();
            TryHint();
        }

        private void OnReleased(ReleaseResult r)
        {
            Earn(r.Payment);
            spent += r.PenaltyTotal;
            if (r.PenaltyFills == 0) shipsRepaired++;
            Change(r.NetResult);
            RebuildOwners();

            if (phase != RunPhase.InDay) return;
            shipsReleased++;
            if (shipsCreated < shipsInDay) DockNext();
            if (shipsReleased >= shipsInDay)
            {
                dropPending = false;
                EndDay();
            }
            else
            {
                TryHint();
            }
        }

        private void DockNext()
        {
            Ship ship = ShipFactory.Create(balance, dayConfig, shipRng);
            shipsCreated++;
            bays.TryDock(ship);
            RebuildOwners();
        }

        // Remembers which docked ship carries each part, to see a move between ships.
        private void RebuildOwners()
        {
            owners.Clear();
            PartType[] types = PartTypes.All;
            for (int b = 0; b < bays.BayCount; b++)
            {
                Ship ship = bays.GetShip(b);
                if (ship == null) continue;
                for (int t = 0; t < types.Length; t++)
                {
                    Part p = ship.GetPart(types[t]);
                    if (p != null) owners[p] = ship;
                }
            }
        }

        // True when a part now sits on a different ship than before the move.
        private bool DetectMoveBetweenShips()
        {
            PartType[] types = PartTypes.All;
            for (int b = 0; b < bays.BayCount; b++)
            {
                Ship ship = bays.GetShip(b);
                if (ship == null) continue;
                for (int t = 0; t < types.Length; t++)
                {
                    Part p = ship.GetPart(types[t]);
                    if (p == null) continue;
                    Ship before;
                    if (owners.TryGetValue(p, out before) && before != null && before != ship) return true;
                }
            }
            return false;
        }

        // Fires the fallback hint when a drop is pending, no part moved between ships,
        // the hint has not fired and a spare part is on screen. With no spare part it
        // stays armed for the next drop.
        private void TryHint()
        {
            if (!dropPending) return;
            dropPending = false;
            if (hintFired || movedBetweenShips || phase != RunPhase.InDay) return;

            FallbackHintInfo spare = SpareFinder.Find(bays, inventory);
            if (spare == null) return;

            hintFired = true;
            spare.Line = content.GetLine(MomentKeys.FallbackHint);
            Action<FallbackHintInfo> handler = FallbackHint;
            if (handler != null) handler(spare);
        }

        private void EndDay()
        {
            trackDrops = false;
            dropPending = false;

            bool isLast = day >= lastDay;
            bool isBankrupt = credits < 0;
            DaySummary summary = new DaySummary(day, baselineCredits, earned, spent, upkeepPaid, credits,
                shipsReleased, isBankrupt, isLast);
            lastSummary = summary;
            baselineCredits = credits;
            earned = 0;
            spent = 0;
            upkeepPaid = 0;

            bool over = isBankrupt || isLast;
            phase = over ? RunPhase.Over : RunPhase.DayEnded;
            if (isBankrupt) outcome = RunOutcome.Bankrupt;
            else if (isLast) outcome = RunOutcome.Won;

            if (over)
            {
                // The closing line is picked once, here.
                endSummary = new RunEndSummary(outcome, totalEarned, shipsRepaired,
                    content.GetLine(RunEndSummary.LineKeyFor(outcome)));
            }

            Action<DaySummary> ended = DayEnded;
            if (ended != null) ended(summary);

            if (isBankrupt)
            {
                Action<DaySummary> b = Bankrupt;
                if (b != null) b(summary);
            }
            if (over)
            {
                Action<RunOutcome> r = RunEnded;
                if (r != null) r(outcome);
            }
        }
    }

    /// <summary>
    /// What the credits counter shows, as plain data. It follows the run's credits
    /// changed event. The credits view only displays Shown.
    /// </summary>
    public sealed class CreditsDisplay
    {
        private Run run;

        /// <summary>The credits shown now.</summary>
        public int Shown { get; private set; }

        /// <summary>Fires after Shown changed (also when bound).</summary>
        public event Action<int> Changed;

        /// <summary>Connects to a run (or a new run) and takes its credits.</summary>
        public void Bind(Run newRun)
        {
            Unbind();
            run = newRun;
            if (run == null) return;
            run.CreditsChanged += OnCreditsChanged;
            Set(run.Credits);
        }

        /// <summary>Disconnects from the run.</summary>
        public void Unbind()
        {
            if (run != null) run.CreditsChanged -= OnCreditsChanged;
            run = null;
        }

        private void OnCreditsChanged(int total, int delta)
        {
            Set(total);
        }

        private void Set(int total)
        {
            Shown = total;
            Action<int> handler = Changed;
            if (handler != null) handler(total);
        }
    }

    /// <summary>
    /// What the day label shows, as plain data: the day and the total days, both
    /// read from the run. It takes the run's day when bound and follows the run's
    /// day started event, so it never shows the next day while a summary is open.
    /// The day view only displays it.
    /// </summary>
    public sealed class DayDisplay
    {
        /// <summary>Key of the label template in ui_text.json. {0} is the day, {1} the total.</summary>
        public const string LabelKey = "day_label";

        private Run run;

        /// <summary>The day shown now.</summary>
        public int Day { get; private set; }

        /// <summary>The total days of the run, shown now.</summary>
        public int Total { get; private set; }

        /// <summary>Fires after Day or Total was set (also when bound): day, total.</summary>
        public event Action<int, int> Changed;

        /// <summary>Connects to a run (or a new run) and takes its day and total.</summary>
        public void Bind(Run newRun)
        {
            Unbind();
            run = newRun;
            if (run == null) return;
            run.DayStarted += OnDayStarted;
            Set(run.Day, run.TotalDays);
        }

        /// <summary>Disconnects from the run.</summary>
        public void Unbind()
        {
            if (run != null) run.DayStarted -= OnDayStarted;
            run = null;
        }

        /// <summary>The label text for the shown day, from the content's template.</summary>
        public string Label(ContentData content)
        {
            ContentData c = content ?? ContentData.Empty();
            return c.Text(LabelKey, Day, Total);
        }

        private void OnDayStarted(int dayNumber, int ships)
        {
            Set(dayNumber, run != null ? run.TotalDays : Total);
        }

        private void Set(int dayNumber, int total)
        {
            Day = dayNumber;
            Total = total;
            Action<int, int> handler = Changed;
            if (handler != null) handler(dayNumber, total);
        }
    }

    /// <summary>
    /// What the day start screen shows, as plain data: open or closed, the upcoming
    /// day, its type and its brief. The screen is open while the run waits before a
    /// day. It opens when bound (a new run) and when Open is called (after Continue).
    /// Start is the only way a day begins: it calls run.StartDay(). Until then no
    /// upkeep is charged and no ship docks. The day start view only displays it.
    /// </summary>
    public sealed class DayStartState
    {
        /// <summary>Title template. {0} is the day.</summary>
        public const string TitleKey = "day_start_title";
        /// <summary>Brief template. {0} is the brief text from day_briefs.json.</summary>
        public const string BriefKey = "day_start_brief";
        /// <summary>Start button label key.</summary>
        public const string StartKey = "day_start_button";

        private Run run;
        private Action onStarted;

        public bool IsOpen { get; private set; }
        /// <summary>The upcoming day shown.</summary>
        public int Day { get; private set; }
        /// <summary>The day type shown (quiet or busy).</summary>
        public string DayType { get; private set; }

        /// <summary>Fires after the state changed.</summary>
        public event Action Changed;

        /// <summary>Key of the day type's name, for example day_type_quiet.</summary>
        public string TypeKey
        {
            get { return "day_type_" + (DayType ?? DayTypes.Quiet); }
        }

        /// <summary>
        /// Connects to a run and opens the screen when the run waits before a day.
        /// started is called after Start began the day.
        /// </summary>
        public void Bind(Run newRun, Action started)
        {
            run = newRun;
            onStarted = started;
            Open();
        }

        /// <summary>Disconnects from the run and closes.</summary>
        public void Unbind()
        {
            run = null;
            onStarted = null;
            IsOpen = false;
        }

        /// <summary>Opens the screen for the run's upcoming day. Closes it when no day is waiting.</summary>
        public void Open()
        {
            if (run == null || run.Phase != RunPhase.BeforeDay)
            {
                Close();
                return;
            }
            IsOpen = true;
            Day = run.Day;
            DayType = run.DayType;
            Raise();
        }

        /// <summary>Title text, from the content's template. Empty when closed.</summary>
        public string TitleText(ContentData content)
        {
            if (!IsOpen) return "";
            return (content ?? ContentData.Empty()).Text(TitleKey, Day);
        }

        /// <summary>Day type name, from the content. Empty when closed.</summary>
        public string TypeText(ContentData content)
        {
            if (!IsOpen) return "";
            return (content ?? ContentData.Empty()).Text(TypeKey);
        }

        /// <summary>The day's brief text from day_briefs.json. Empty when closed.</summary>
        public string BriefText(ContentData content)
        {
            if (!IsOpen) return "";
            ContentData c = content ?? ContentData.Empty();
            return c.GetBrief(Day).reason;
        }

        /// <summary>Start: begins the day through the run, then closes. False when refused.</summary>
        public bool PressStart()
        {
            if (!IsOpen || run == null) return false;
            RunResult result = run.StartDay();
            if (!result.Success) return false;
            Action done = onStarted;
            Close();
            if (done != null) done();
            return true;
        }

        private void Close()
        {
            bool was = IsOpen;
            IsOpen = false;
            if (was) Raise();
        }

        private void Raise()
        {
            Action handler = Changed;
            if (handler != null) handler();
        }
    }

    /// <summary>
    /// What the end-of-day panel shows, as plain data: open or closed, the title
    /// key and the Continue button. After the last day (or a bankruptcy) the same
    /// button opens the run end screen through the run. The summary view only
    /// displays it and forwards its button. It holds no other rules.
    /// </summary>
    public sealed class SummaryPanelState
    {
        /// <summary>Title template naming the day that ended. {0} is the day.</summary>
        public const string TitleDay = "summary_day_title";

        private Run run;
        private Action onContinued;

        public bool IsOpen { get; private set; }
        public bool ShowsContinue { get; private set; }
        /// <summary>True when the shown summary ended the run (bankrupt or the last day).</summary>
        public bool IsRunOver { get; private set; }
        public string TitleKey { get; private set; }
        public DaySummary Shown { get; private set; }

        /// <summary>Fires after the state changed.</summary>
        public event Action Changed;

        /// <summary>
        /// Connects to a run and closes the panel. continued is called after
        /// Continue moved the run on to the next day (not when the run end opens).
        /// </summary>
        public void Bind(Run newRun, Action continued)
        {
            Unbind();
            run = newRun;
            onContinued = continued;
            if (run != null) run.DayEnded += OnDayEnded;
            Hide();
        }

        /// <summary>Disconnects from the run.</summary>
        public void Unbind()
        {
            if (run != null) run.DayEnded -= OnDayEnded;
            run = null;
        }

        /// <summary>The title text now, from the content's template. Empty when closed.</summary>
        public string TitleText(ContentData content)
        {
            if (Shown == null || string.IsNullOrEmpty(TitleKey)) return "";
            ContentData c = content ?? ContentData.Empty();
            return c.Text(TitleKey, Shown.Day);
        }

        private void OnDayEnded(DaySummary summary)
        {
            Shown = summary;
            IsOpen = true;
            IsRunOver = summary.IsBankrupt || summary.IsLastDay;
            ShowsContinue = true;
            TitleKey = TitleDay;
            Raise();
        }

        private void Hide()
        {
            IsOpen = false;
            ShowsContinue = false;
            IsRunOver = false;
            Shown = null;
            Raise();
        }

        private void Raise()
        {
            Action handler = Changed;
            if (handler != null) handler();
        }

        /// <summary>
        /// Continue: asks the run to move on (or to open the run end screen when the
        /// run is over), then closes. False when refused.
        /// </summary>
        public bool PressContinue()
        {
            if (!IsOpen || !ShowsContinue || run == null) return false;
            if (IsRunOver)
            {
                RunResult ended = run.OpenRunEnd();
                if (!ended.Success) return false;
                Hide();
                return true;
            }
            RunResult result = run.Continue();
            if (!result.Success) return false;
            Hide();
            if (onContinued != null) onContinued();
            return true;
        }
    }
}
