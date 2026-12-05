using TMPro;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The one place that decides how a part is shown by name. Show(part) writes
    /// the text for the key part_&lt;key&gt; from ui_text.json (the same key the ship
    /// slot labels use), and an empty text for no part. It can later show an image
    /// instead. The text is TextMeshPro (MeshRenderer component). It has no
    /// TextKeyView: this view alone writes the text. It holds no rules and no
    /// player text.
    /// </summary>
    public sealed class PartLabelView : MonoBehaviour
    {
        [Tooltip("TextMeshPro text that shows the part name. The view writes the text from code.")]
        public TextMeshPro label;

        private string shown = "";

        /// <summary>The text written by the last Show call. Empty for no part.</summary>
        public string ShownText
        {
            get { return shown; }
        }

        /// <summary>Shows the name of the part, or nothing when the part is null.</summary>
        public void Show(Part part)
        {
            shown = part == null ? "" : TextKeyView.Shared.Text("part_" + PartTypes.Key(part.Type));
            if (shown == null) shown = "";
            if (label == null) label = GetComponent<TextMeshPro>();
            if (label != null && label.text != shown) label.text = shown;
        }
    }
}
