using System.Collections.Generic;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// A view that can show sample content for the prefab builder's screenshots,
    /// and can be centered on a world point when the builder places it. The builder
    /// calls this on every view in the scene and knows no view type and no game
    /// type: what a sample means is the view's business.
    /// </summary>
    public interface ISampleView
    {
        void ShowSample(SampleRequest request);

        /// <summary>
        /// Moves the view so its content is centered on the world point. A view
        /// with nothing to center does nothing.
        /// </summary>
        void CenterOn(Vector3 worldPoint);
    }

    /// <summary>One named sample value from a spec, for example a part and its condition.</summary>
    public struct SampleValue
    {
        public readonly string Name;
        public readonly int Value;

        public SampleValue(string name, int value)
        {
            Name = name;
            Value = value;
        }
    }

    /// <summary>
    /// What the builder asks one view to show: a seed for the view's own fresh
    /// sample (the builder gives each call its own), whether the view is the subject
    /// of the shot (the views on the root of the prefab being photographed), the
    /// spec's sample dialog text (may be empty) and the spec's sample values.
    /// Subjects are called last, so a subject may rebind other views.
    /// </summary>
    public sealed class SampleRequest
    {
        public readonly int Seed;
        public readonly bool IsSubject;
        public readonly string Dialog;
        public readonly IList<SampleValue> Values;

        public SampleRequest(int seed, bool isSubject, string dialog, IList<SampleValue> values)
        {
            Seed = seed;
            IsSubject = isSubject;
            Dialog = dialog ?? "";
            Values = values ?? new SampleValue[0];
        }
    }
}
