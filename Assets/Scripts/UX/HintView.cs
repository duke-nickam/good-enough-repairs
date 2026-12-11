using TMPro;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The fallback hint box. It listens to Run.FallbackHint, shows the mechanic
    /// line and asks the PartSpawner to mark the hint's part (the spawner knows
    /// which Part object shows it, on a ship or in the inventory).
    /// It hides again (and clears the mark) when the player moves or bins a part,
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

        [Tooltip("Optional. The part spawner that marks the part. Empty finds the one in the scene.")]
        public PartSpawner spawner;

        private Run run;

        private GameObject Target
        {
            get { return panel != null ? panel : gameObject; }
        }

        private PartSpawner Spawner
        {
            get { return spawner != null ? spawner : PartSpawner.FindInScene(); }
        }

        /// <summary>
        /// Connects to a run. Hides the box. The inventory view parameter is kept
        /// for callers: the marker now sits on the Part object, so it is not used.
        /// </summary>
        public void Bind(Run newRun, InventoryView inventoryView)
        {
            Unbind();
            run = newRun;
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

        /// <summary>Writes a line into the text element and shows the box. No part is marked.</summary>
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
            ClearMark();
            ShowLine(hint.Line);

            PartSpawner s = Spawner;
            if (s != null) s.Mark(hint.Part);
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
            ClearMark();
            if (lineText != null) lineText.text = "";
            Target.SetActive(false);
        }

        private void ClearMark()
        {
            PartSpawner s = Spawner;
            if (s != null) s.ClearMark();
        }

        /// <summary>The builder's sample request, shown as this view's game sample below.</summary>
        public void ShowSample(SampleRequest request)
        {
            ShowSample(SampleSupport.NewRun(request.Seed), SampleSupport.Balance, request.IsSubject,
                SampleSupport.Dialog(request), SampleSupport.Conditions(request));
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
