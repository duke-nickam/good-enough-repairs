using TMPro;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The fallback hint box. It listens to Run.FallbackHint, shows the mechanic
    /// line and tells the ShipView or the InventoryView to mark the spare part.
    /// It hides again (and clears the marker) when the player moves or bins a part,
    /// or when the day ends. It holds no rules and changes no game state.
    /// The line text is data from mechanic_lines.json, never written in code.
    /// The line is shown in a TextMeshPro text (MeshRenderer component). That text
    /// has no TextKeyView: this view alone writes it.
    /// </summary>
    public sealed class HintView : MonoBehaviour, ISampleView
    {
        [Tooltip("Optional. The object shown and hidden with the hint. Empty means this object.")]
        public GameObject panel;

        [Tooltip("TextMeshPro text that shows the mechanic line. The view writes the text from code.")]
        public TextMeshPro lineText;

        private Run run;
        private InventoryView inventory;

        private GameObject Target
        {
            get { return panel != null ? panel : gameObject; }
        }

        /// <summary>Connects to a run (and the inventory panel for its marker). Hides the box.</summary>
        public void Bind(Run newRun, InventoryView inventoryView)
        {
            Unbind();
            run = newRun;
            inventory = inventoryView;
            if (run != null)
            {
                run.FallbackHint += OnHint;
                run.Moves.PartMoved += OnMoved;
                run.Moves.PartBinned += OnBinned;
                run.DayEnded += OnDayEnded;
            }
            Hide();
        }

        /// <summary>Disconnects from the run and hides the box.</summary>
        public void Unbind()
        {
            if (run != null)
            {
                run.FallbackHint -= OnHint;
                run.Moves.PartMoved -= OnMoved;
                run.Moves.PartBinned -= OnBinned;
                run.DayEnded -= OnDayEnded;
            }
            run = null;
            Hide();
        }

        /// <summary>Writes a line into the text element and shows the box. No marks are set.</summary>
        public void ShowLine(string line)
        {
            if (lineText != null) lineText.text = line ?? "";
            Target.SetActive(true);
        }

        private void OnDestroy()
        {
            if (run == null) return;
            run.FallbackHint -= OnHint;
            run.Moves.PartMoved -= OnMoved;
            run.Moves.PartBinned -= OnBinned;
            run.DayEnded -= OnDayEnded;
            run = null;
        }

        private void OnHint(FallbackHintInfo hint)
        {
            if (hint == null) return;
            ClearMarks();
            ShowLine(hint.Line);

            if (hint.IsInventory)
            {
                if (inventory != null) inventory.MarkSpare(hint.InventoryIndex);
                return;
            }
            for (int i = 0; i < ShipView.Active.Count; i++)
            {
                ShipView view = ShipView.Active[i];
                if (view != null && view.CurrentShip == hint.Ship) view.MarkSpare(hint.PartType);
            }
        }

        private void OnMoved(MoveResult result)
        {
            Hide();
        }

        private void OnBinned(BinResult result)
        {
            Hide();
        }

        private void OnDayEnded(DaySummary summary)
        {
            Hide();
        }

        private void Hide()
        {
            ClearMarks();
            if (lineText != null) lineText.text = "";
            Target.SetActive(false);
        }

        private void ClearMarks()
        {
            for (int i = 0; i < ShipView.Active.Count; i++)
            {
                if (ShipView.Active[i] != null) ShipView.Active[i].ClearSpareMark();
            }
            if (inventory != null) inventory.ClearSpareMark();
        }

        /// <summary>
        /// Sample for screenshots: shows the longest fallback line from the content,
        /// so the picture proves the worst case.
        /// </summary>
        public void ShowSample(Run sampleRun, BalanceData balance, bool isSubject, string dialog, int[] conditions)
        {
            string line = sampleRun == null ? "" : sampleRun.Content.LongestLine(MomentKeys.FallbackHint);
            ShowLine(line);
        }

        /// <summary>Nothing to center.</summary>
        public void CenterOn(Vector3 worldPoint)
        {
        }
    }
}
