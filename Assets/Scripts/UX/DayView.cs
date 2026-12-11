using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The day label ("Day N of 7"). It shows the run's current day and total
    /// days and updates when a day starts. The following of the run is in
    /// DayDisplay (Logic). This view only shows it. The text element (key
    /// day_label, {0} is the day, {1} the total) gets its words from
    /// ui_text.json through its TextKeyView.
    /// </summary>
    public sealed class DayView : MonoBehaviour, ISampleView
    {
        [Tooltip("Text element with key day_label. This view sets the day and the total.")]
        public TextKeyView dayText;

        private readonly DayDisplay display = new DayDisplay();
        private bool hooked;

        /// <summary>The day shown now.</summary>
        public int ShownDay
        {
            get { return display.Day; }
        }

        /// <summary>The total days shown now.</summary>
        public int ShownTotal
        {
            get { return display.Total; }
        }

        /// <summary>Connects to a run (or a new run) and shows its day.</summary>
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

        /// <summary>Sample for screenshots: the day of the sample run.</summary>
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

        private void Show(int day, int total)
        {
            if (dayText == null) return;
            dayText.SetKey(DayDisplay.LabelKey);
            dayText.SetArgs(day, total);
        }
    }
}
