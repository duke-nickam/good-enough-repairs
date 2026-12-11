using System;
using UnityEngine;
using UnityEngine.UI;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The day start screen. It shows the upcoming day number, the day type and
    /// that day's brief, with a Start button. The state is in DayStartState
    /// (Logic); this view only shows it and forwards the button. Start calls
    /// run.StartDay(), the only way a day begins. All words come from ui_text.json
    /// and day_briefs.json through the text elements (TextKeyView); this view
    /// only sets keys and arguments.
    /// </summary>
    public sealed class DayStartView : MonoBehaviour, ISampleView
    {
        [Tooltip("Holds all the screen objects. Hidden while no day waits. Must not be the object with this view.")]
        public GameObject panelRoot;

        [Tooltip("Optional. Shown and hidden with the screen, blocks clicks behind it.")]
        public GameObject clickBlocker;

        [Tooltip("Title. The view sets key day_start_title, {0} is the day.")]
        public TextKeyView titleText;
        [Tooltip("Day type name. The view sets key day_type_quiet or day_type_busy.")]
        public TextKeyView typeText;
        [Tooltip("The brief. The view sets key day_start_brief, {0} is the brief text.")]
        public TextKeyView briefText;

        [Tooltip("Start button (label key day_start_button).")]
        public Button startButton;

        private readonly DayStartState state = new DayStartState();
        private bool hooked;

        /// <summary>True while the screen is open.</summary>
        public bool IsOpen { get { return state.IsOpen; } }
        /// <summary>The day shown now.</summary>
        public int ShownDay { get { return state.Day; } }
        /// <summary>The day type shown now.</summary>
        public string ShownDayType { get { return state.DayType; } }

        /// <summary>
        /// Connects to a run and opens the screen for its upcoming day. started
        /// (optional) is called after Start began the day.
        /// </summary>
        public void Bind(Run newRun, Action started)
        {
            if (!hooked)
            {
                state.Changed += Apply;
                hooked = true;
            }
            if (startButton != null)
            {
                startButton.onClick.RemoveListener(PressStart);
                startButton.onClick.AddListener(PressStart);
            }
            state.Bind(newRun, started);
        }

        /// <summary>Disconnects from the run and hides the screen.</summary>
        public void Unbind()
        {
            state.Unbind();
            Apply();
        }

        /// <summary>Opens the screen for the run's next day (after Continue).</summary>
        public void Open()
        {
            state.Open();
        }

        /// <summary>The builder's sample request, shown as this view's game sample below.</summary>
        public void ShowSample(SampleRequest request)
        {
            ShowSample(SampleSupport.NewRun(request.Seed), SampleSupport.Balance, request.IsSubject,
                SampleSupport.Dialog(request), SampleSupport.Conditions(request));
        }

        /// <summary>
        /// Sample for screenshots. Only the subject opens the screen: it uses its
        /// own fresh run, which waits before day 1. Not a subject: nothing is shown.
        /// </summary>
        public void ShowSample(Run run, BalanceData balance, bool isSubject, string dialog, int[] conditions)
        {
            if (!isSubject) return;
            Run own = RunFactory.Create(balance, TextKeyView.Shared ?? ContentData.Empty(), 1);
            Bind(own, null);
            if (!IsOpen) throw new InvalidOperationException("The day start screen did not open for the sample run.");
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
            if (startButton != null) startButton.onClick.RemoveListener(PressStart);
        }

        private void Apply()
        {
            bool open = state.IsOpen;
            if (panelRoot != null && panelRoot.activeSelf != open) panelRoot.SetActive(open);
            if (clickBlocker != null && clickBlocker.activeSelf != open) clickBlocker.SetActive(open);
            if (!open) return;

            ContentData content = TextKeyView.Shared ?? ContentData.Empty();
            if (titleText != null)
            {
                titleText.SetKey(DayStartState.TitleKey);
                titleText.SetArgs(state.Day);
            }
            if (typeText != null) typeText.SetKey(state.TypeKey);
            if (briefText != null)
            {
                briefText.SetKey(DayStartState.BriefKey);
                briefText.SetArgs(state.BriefText(content));
            }
        }

        /// <summary>The Start button.</summary>
        public void PressStart()
        {
            state.PressStart();
        }
    }
}
