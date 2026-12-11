using System;
using System.Collections.Generic;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The game's side of the builder's samples: the data a sample is made from,
    /// and what the spec's sample text and values mean in this game. The editor
    /// sets the data (Begin) before the views show their samples. No rules here.
    /// </summary>
    public static class SampleSupport
    {
        /// <summary>The sample dialog when a spec gives none: "release" or "buy".</summary>
        public const string DefaultDialog = "release";

        /// <summary>The balance the samples use, set by Begin.</summary>
        public static BalanceData Balance { get; private set; }

        /// <summary>The content the samples use, set by Begin.</summary>
        public static ContentData Content { get; private set; }

        /// <summary>Sets the data every following sample is made from.</summary>
        public static void Begin(BalanceData balance, ContentData content)
        {
            Balance = balance;
            Content = content;
        }

        /// <summary>A fresh run for one view's sample, from the data set by Begin.</summary>
        public static Run NewRun(int seed)
        {
            if (Balance == null) throw new InvalidOperationException("No sample balance: call Begin first.");
            return RunFactory.Create(Balance, Content, seed);
        }

        /// <summary>The request's dialog, "release" when the spec gives none.</summary>
        public static string Dialog(SampleRequest request)
        {
            return request == null || string.IsNullOrEmpty(request.Dialog) ? DefaultDialog : request.Dialog;
        }

        /// <summary>
        /// One condition per part slot, in PartTypes.All order: the spec's value for
        /// that part, or -1 for "keep the generated condition".
        /// </summary>
        public static int[] Conditions(SampleRequest request)
        {
            int[] result = new int[PartTypes.All.Length];
            for (int i = 0; i < result.Length; i++) result[i] = -1;
            if (request == null) return result;
            IList<SampleValue> values = request.Values;
            for (int i = 0; i < values.Count; i++)
            {
                int index = PartIndex(values[i].Name);
                if (index >= 0) result[index] = values[i].Value;
            }
            return result;
        }

        /// <summary>
        /// Index of a part name in the game's part order (PartTypes.All), read from
        /// the PartType enum by name. -1 when the name is not a PartType value.
        /// </summary>
        public static int PartIndex(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            PartType[] all = PartTypes.All;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].ToString() == name) return i;
            }
            return -1;
        }

        /// <summary>Why a spec's sample dialog is not usable, or null when it is.</summary>
        public static string CheckDialog(string dialog)
        {
            if (string.IsNullOrEmpty(dialog) || dialog == "buy" || dialog == "release") return null;
            return "must be \"buy\" or \"release\"";
        }

        /// <summary>Why a spec's sample value (a part and its condition) is not usable, or null when it is.</summary>
        public static string CheckValue(string name, int value)
        {
            if (PartIndex(name) < 0) return "unknown part " + name;
            if (value < Part.MinCondition || value > Part.MaxCondition)
            {
                return "condition must be from " + Part.MinCondition + " to " + Part.MaxCondition;
            }
            return null;
        }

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
