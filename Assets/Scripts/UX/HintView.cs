using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The fallback hint box. It listens to Run.FallbackHint, shows the mechanic
    /// line and tells the ShipView or the InventoryView to mark the spare part.
    /// It hides again (and clears the marker) when the player moves or bins a part,
    /// or when the day ends. It holds no rules and changes no game state.
    /// The line text is data from mechanic_lines.json, never written in code.
    /// The builder gives every text element a TextKeyView (placeholder key). This
    /// view switches that TextKeyView off (when binding and on every show), so it
    /// gets no Start and no reload refresh and can never write ui_text.json text
    /// over the mechanic's line. The view works the same when there is none.
    /// </summary>
    public sealed class HintView : MonoBehaviour, ISampleView
    {
        [Tooltip("Optional. The object shown and hidden with the hint. Empty means this object.")]
        public GameObject panel;

        [Tooltip("Text element that shows the mechanic line. The view writes the text from code.")]
        public TextMesh lineText;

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
            QuietKeyView();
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
            QuietKeyView();
            if (lineText != null) lineText.text = line ?? "";
            Target.SetActive(true);
        }

        // Switches off a TextKeyView on the text element, so it cannot overwrite the line.
        private void QuietKeyView()
        {
            if (lineText == null) return;
            TextKeyView keyView = lineText.GetComponent<TextKeyView>();
            if (keyView != null && keyView.enabled) keyView.enabled = false;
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

        /// <summary>Sample for screenshots: shows a sample fallback line from the content.</summary>
        public void ShowSample(Run sampleRun, BalanceData balance, bool isSubject, string dialog, int[] conditions)
        {
            string line = sampleRun == null ? "" : sampleRun.Content.GetLine(MomentKeys.FallbackHint);
            ShowLine(line);
        }

        /// <summary>Nothing to center.</summary>
        public void CenterOn(Vector3 worldPoint)
        {
        }
    }
}
