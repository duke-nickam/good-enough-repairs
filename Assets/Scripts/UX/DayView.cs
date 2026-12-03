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
    public sealed class DayView : MonoBehaviour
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
