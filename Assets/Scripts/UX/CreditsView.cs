using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The credits counter. It shows the Run's credits and updates on every
    /// credits changed event, also when the total is below 0 during the day.
    /// The following of the run is in CreditsDisplay (Logic). This view only
    /// shows it. The text element (key "credits", {0} is the total) gets its
    /// words from ui_text.json through its TextKeyView.
    /// </summary>
    public sealed class CreditsView : MonoBehaviour, ISampleView
    {
        [Tooltip("Text element with key credits. This view sets the number.")]
        public TextKeyView creditsText;

        private readonly CreditsDisplay display = new CreditsDisplay();
        private bool hooked;

        /// <summary>The credits shown now.</summary>
        public int ShownCredits
        {
            get { return display.Shown; }
        }

        /// <summary>Connects to a run (or a new run) and shows its credits.</summary>
        public void Bind(Run newRun)
        {
            if (!hooked)
            {
                display.Changed += Show;
                hooked = true;
            }
            display.Bind(newRun);
        }

        /// <summary>The builder's sample request, shown as this view's game sample below.</summary>
        public void ShowSample(SampleRequest request)
        {
            ShowSample(SampleSupport.NewRun(request.Seed), SampleSupport.Balance, request.IsSubject,
                SampleSupport.Dialog(request), SampleSupport.Conditions(request));
        }

        /// <summary>Sample for screenshots: the credits of the sample run.</summary>
        public void ShowSample(Run run, BalanceData balance, bool isSubject, string dialog, int[] conditions)
        {
            Bind(run);
        }

        /// <summary>Nothing to center.</summary>
        public void CenterOn(Vector3 worldPoint)
        {
        }

        private void OnDestroy()
        {
            display.Unbind();
            if (hooked) display.Changed -= Show;
            hooked = false;
        }

        private void Show(int total)
        {
            if (creditsText != null) creditsText.SetArgs(total);
        }
    }
}
