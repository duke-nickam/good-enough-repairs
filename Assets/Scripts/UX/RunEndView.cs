using System;
using UnityEngine;
using UnityEngine.UI;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The run end screen. It shows the outcome title, credits earned, ships
    /// repaired and the mechanic's closing line, with a Play again button. It is
    /// hidden until the run opens it (after the last day summary). The state is in
    /// RunEndState (Logic); this view only shows it and forwards the button. All
    /// words come from ui_text.json and mechanic_lines.json through the text
    /// elements (TextKeyView); this view only sets keys and numbers.
    /// </summary>
    public sealed class RunEndView : MonoBehaviour, ISampleView
    {
        [Tooltip("Holds all the screen objects. Hidden until the run end opens. Must not be the object with this view.")]
        public GameObject panelRoot;

        [Tooltip("Optional. Shown and hidden with the screen, blocks clicks behind it.")]
        public GameObject clickBlocker;

        [Tooltip("Title. The view sets key run_end_title_win or run_end_title_bankrupt.")]
        public TextKeyView titleText;
        [Tooltip("Key run_end_credits_earned, {0} is the number.")]
        public TextKeyView creditsText;
        [Tooltip("Key run_end_ships_repaired, {0} is the number.")]
        public TextKeyView shipsText;
        [Tooltip("The mechanic's closing line. The view sets key run_end_line, {0} is the line.")]
        public TextKeyView lineText;

        [Tooltip("Play again button (label key run_end_play_again).")]
        public Button playAgainButton;

        private readonly RunEndState state = new RunEndState();
        private bool hooked;

        /// <summary>True while the screen is open.</summary>
        public bool IsOpen { get { return state.IsOpen; } }
        /// <summary>What the screen shows, or null.</summary>
        public RunEndSummary Shown { get { return state.Shown; } }

        /// <summary>Connects to a run. playAgain is called when Play again is pressed.</summary>
        public void Bind(Run newRun, Action playAgain)
        {
            if (!hooked)
            {
                state.Changed += Apply;
                hooked = true;
            }
            if (playAgainButton != null)
            {
                playAgainButton.onClick.RemoveListener(PressPlayAgain);
                playAgainButton.onClick.AddListener(PressPlayAgain);
            }
            state.Bind(newRun, playAgain);
        }

        /// <summary>Disconnects from the run and hides the screen.</summary>
        public void Unbind()
        {
            state.Unbind();
            Apply();
        }

        /// <summary>The builder's sample request, shown as this view's game sample below.</summary>
        public void ShowSample(SampleRequest request)
        {
            ShowSample(SampleSupport.NewRun(request.Seed), SampleSupport.Balance, request.IsSubject,
                SampleSupport.Dialog(request), SampleSupport.Conditions(request));
        }

        /// <summary>
        /// Sample for screenshots. Only the subject opens the screen, with sample
        /// numbers taken from the balance and a win closing line.
        /// </summary>
        public void ShowSample(Run run, BalanceData balance, bool isSubject, string dialog, int[] conditions)
        {
            if (!isSubject) return;
            ContentData content = TextKeyView.Shared ?? ContentData.Empty();
            int ships = 0;
            if (balance != null && balance.days != null)
            {
                for (int i = 0; i < balance.days.Length; i++)
                {
                    if (balance.days[i] != null) ships += balance.days[i].ships;
                }
            }
            int credits = balance != null ? balance.startingCredits : 0;
            Bind(null, null);
            state.Show(new RunEndSummary(RunOutcome.Won, credits, ships,
                content.GetLine(MomentKeys.RunEndWin)));
            if (!IsOpen) throw new InvalidOperationException("The run end screen did not open for the sample.");
        }

        /// <summary>Nothing to center.</summary>
        public void CenterOn(Vector3 worldPoint)
        {
        }

        private void OnDestroy()
        {
            state.Unbind();
            if (hooked) state.Changed -= Apply;
            hooked = false;
            if (playAgainButton != null) playAgainButton.onClick.RemoveListener(PressPlayAgain);
        }

        private void Apply()
        {
            bool open = state.IsOpen;
            if (panelRoot != null && panelRoot.activeSelf != open) panelRoot.SetActive(open);
            if (clickBlocker != null && clickBlocker.activeSelf != open) clickBlocker.SetActive(open);

            RunEndSummary shown = state.Shown;
            if (!open || shown == null) return;
            if (titleText != null) titleText.SetKey(state.TitleKey);
            if (creditsText != null) creditsText.SetArgs(shown.CreditsEarned);
            if (shipsText != null) shipsText.SetArgs(shown.ShipsRepaired);
            if (lineText != null)
            {
                lineText.SetKey(RunEndState.LineKey);
                lineText.SetArgs(shown.ClosingLine);
            }
        }

        /// <summary>The Play again button.</summary>
        public void PressPlayAgain()
        {
            state.PressPlayAgain();
        }
    }
}
