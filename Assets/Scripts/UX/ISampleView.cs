using System;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// A view that can show sample content for the prefab builder's screenshots,
    /// and can be centered on a world point when the builder places it. The builder
    /// calls this on every view in the scene and knows no view type.
    ///
    /// ShowSample gets a fresh Run made for this view (the builder makes one per
    /// call), the balance, whether this view is the subject of the shot (the views
    /// on the root of the prefab being photographed), the spec's sample dialog
    /// ("buy" or "release") and the spec's sample conditions (one entry per part
    /// slot, -1 means keep the generated condition). Plain types only.
    /// Subjects are called last, so a subject may rebind other views.
    /// </summary>
    public interface ISampleView
    {
        void ShowSample(Run run, BalanceData balance, bool isSubject, string dialog, int[] conditions);

        /// <summary>
        /// Moves the view so its content is centered on the world point. A view
        /// with nothing to center does nothing.
        /// </summary>
        void CenterOn(Vector3 worldPoint);
    }

    /// <summary>Small helpers for the sample fill of the views. No rules here.</summary>
    public static class SampleSupport
    {
        /// <summary>
        /// The first docked ship of a sample run. Starts the run's day when no ship
        /// is docked yet. Throws when the run cannot dock a ship.
        /// </summary>
        public static Ship DockFirst(Run run)
        {
            if (run == null) throw new ArgumentNullException("run");
            Ship ship = FirstDocked(run);
            if (ship != null) return ship;
            run.StartDay();
            ship = FirstDocked(run);
            if (ship == null) throw new InvalidOperationException("The sample run has no docked ship.");
            return ship;
        }

        private static Ship FirstDocked(Run run)
        {
            for (int bay = 0; bay < GameRules.DockingBays; bay++)
            {
                Ship s = run.Bays.GetShip(bay);
                if (s != null) return s;
            }
            return null;
        }

        /// <summary>How far above the required level a part counts as surplus, from the balance.</summary>
        public static int SurplusMargin(BalanceData balance)
        {
            return BarBand.SurplusMargin(balance.requiredFighterPercent, balance.requiredFreighterPercent);
        }
    }
}
