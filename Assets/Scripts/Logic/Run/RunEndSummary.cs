using System;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// What the run end screen shows, as plain data. Immutable. The closing line is
    /// picked once, when the run ends, so it stays the same while the screen is open.
    /// </summary>
    public sealed class RunEndSummary
    {
        public RunOutcome Outcome { get; private set; }
        /// <summary>Credits earned over the run (Run.TotalEarned).</summary>
        public int CreditsEarned { get; private set; }
        /// <summary>Ships released without any penalty fill (Run.ShipsRepaired).</summary>
        public int ShipsRepaired { get; private set; }
        /// <summary>The mechanic's closing line for the outcome. May be empty.</summary>
        public string ClosingLine { get; private set; }

        public RunEndSummary(RunOutcome outcome, int creditsEarned, int shipsRepaired, string closingLine)
        {
            Outcome = outcome;
            CreditsEarned = creditsEarned;
            ShipsRepaired = shipsRepaired;
            ClosingLine = closingLine ?? "";
        }

        /// <summary>The moment key of the closing line for an outcome.</summary>
        public static string LineKeyFor(RunOutcome outcome)
        {
            return outcome == RunOutcome.Bankrupt ? MomentKeys.RunEndBankrupt : MomentKeys.RunEndWin;
        }

        /// <summary>The title key in ui_text.json for this outcome.</summary>
        public string TitleKey
        {
            get
            {
                return Outcome == RunOutcome.Bankrupt ? RunEndState.TitleBankruptKey : RunEndState.TitleWinKey;
            }
        }
    }

    /// <summary>
    /// What the run end screen shows, as plain data: open or closed, and the
    /// summary. It opens when the run opens its end screen (after the last day
    /// summary is dismissed). Play again asks for a new run. The view only
    /// displays it and forwards the button.
    /// </summary>
    public sealed class RunEndState
    {
        public const string TitleWinKey = "run_end_title_win";
        public const string TitleBankruptKey = "run_end_title_bankrupt";
        /// <summary>Credits earned template. {0} is the number.</summary>
        public const string CreditsKey = "run_end_credits_earned";
        /// <summary>Ships repaired template. {0} is the number.</summary>
        public const string ShipsKey = "run_end_ships_repaired";
        /// <summary>Closing line template. {0} is the mechanic's line.</summary>
        public const string LineKey = "run_end_line";
        public const string PlayAgainKey = "run_end_play_again";

        private Run run;
        private Action onPlayAgain;

        public bool IsOpen { get; private set; }
        public RunEndSummary Shown { get; private set; }

        /// <summary>Fires after the state changed.</summary>
        public event Action Changed;

        /// <summary>Connects to a run and closes. playAgain is called when Play again is pressed.</summary>
        public void Bind(Run newRun, Action playAgain)
        {
            Unbind();
            run = newRun;
            onPlayAgain = playAgain;
            if (run != null) run.RunEndOpened += OnOpened;
            Close();
        }

        /// <summary>Disconnects from the run.</summary>
        public void Unbind()
        {
            if (run != null) run.RunEndOpened -= OnOpened;
            run = null;
            onPlayAgain = null;
            IsOpen = false;
            Shown = null;
        }

        /// <summary>Opens the screen with a summary (also used for samples).</summary>
        public void Show(RunEndSummary summary)
        {
            Shown = summary;
            IsOpen = summary != null;
            Raise();
        }

        public string TitleKey
        {
            get { return Shown == null ? "" : Shown.TitleKey; }
        }

        public string TitleText(ContentData content)
        {
            if (Shown == null) return "";
            return (content ?? ContentData.Empty()).Text(Shown.TitleKey);
        }

        public string CreditsText(ContentData content)
        {
            if (Shown == null) return "";
            return (content ?? ContentData.Empty()).Text(CreditsKey, Shown.CreditsEarned);
        }

        public string ShipsText(ContentData content)
        {
            if (Shown == null) return "";
            return (content ?? ContentData.Empty()).Text(ShipsKey, Shown.ShipsRepaired);
        }

        public string LineText(ContentData content)
        {
            if (Shown == null) return "";
            return (content ?? ContentData.Empty()).Text(LineKey, Shown.ClosingLine);
        }

        /// <summary>Play again: closes and asks for a new run. False when not open.</summary>
        public bool PressPlayAgain()
        {
            if (!IsOpen) return false;
            Action done = onPlayAgain;
            Close();
            if (done != null) done();
            return true;
        }

        private void OnOpened(RunEndSummary summary)
        {
            Show(summary);
        }

        private void Close()
        {
            IsOpen = false;
            Shown = null;
            Raise();
        }

        private void Raise()
        {
            Action handler = Changed;
            if (handler != null) handler();
        }
    }
}
