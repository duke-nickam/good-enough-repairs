using System.Collections.Generic;
using UnityEngine;

namespace GoodEnoughRepairs
{
    /// <summary>
    /// The one station-level piece that makes and removes Part objects. A Part
    /// object appears when a part appears on a shown ship (a ship docks) or in the
    /// inventory (a part is bought or moved there), and it is removed when the part
    /// is gone (binned, or gone with a released ship). A part that moves keeps its
    /// object and is handed to the other slot.
    ///
    /// It works from the game's events: the PartMoved, PartBinned and PartBought
    /// events of the run, and the Redrawn events of the ship views and the inventory
    /// view (a ship docked or left, the inventory redrawn). On each it reads what
    /// the views show and brings the Part objects in line. It holds no rules and
    /// no copy of the state: it works from the Part objects of the game.
    ///
    /// It alone knows which Part object shows which part (Find), so it also marks
    /// the part the hint points at: Mark shows the marker of that part's Part
    /// object and hides every other. At most one part is marked. A mark on a part
    /// that is gone (binned, or gone with its ship) is dropped on the next
    /// reconcile.
    ///
    /// It alone holds the Part prefab (partPrefab, with PartView on its root).
    /// It is an ISampleView, so the builder's screenshots show parts too: a sample
    /// subscribes it to the Redrawn events and draws what the views show.
    /// </summary>
    public sealed class PartSpawner : MonoBehaviour, ISampleView
    {
        [Tooltip("The Part prefab (PartView on its root). Linked with a link that points at the prefab file.")]
        public GameObject partPrefab;

        private sealed class Wanted
        {
            public IPartHost Host;
            public int Slot;
            public Part Part;
            public Color Color;
        }

        private readonly List<PartView> views = new List<PartView>();
        private InventoryView inventory;
        private Run run;
        private bool subscribed;
        private Part marked;

        /// <summary>How many Part objects exist now.</summary>
        public int PartCount
        {
            get
            {
                views.RemoveAll(v => v == null);
                return views.Count;
            }
        }

        /// <summary>The part that is marked now, or null.</summary>
        public Part MarkedPart
        {
            get { return marked; }
        }

        /// <summary>The part spawner of the open scene, or null.</summary>
        public static PartSpawner FindInScene()
        {
            return FindFirstObjectByType<PartSpawner>();
        }

        /// <summary>
        /// Marks a part: its Part object shows the spare-part marker, every other
        /// hides it. Null clears the mark. A part with no Part object yet is marked
        /// as soon as its object is made. The marker follows the part when it moves.
        /// In play the HintView clears the mark on every move (the hint is over), so
        /// the marker after a move is a property of the spawner alone.
        /// </summary>
        public void Mark(Part part)
        {
            marked = part;
            ApplyMark();
        }

        /// <summary>Hides the marker on every part.</summary>
        public void ClearMark()
        {
            Mark(null);
        }

        private void ApplyMark()
        {
            for (int i = 0; i < views.Count; i++)
            {
                PartView v = views[i];
                if (v == null) continue;
                v.SetMarked(marked != null && ReferenceEquals(v.ShownPart, marked));
            }
        }

        /// <summary>
        /// Starts following a run and the inventory view (null finds the one in the
        /// scene). Call again for a new run. Draws at once.
        /// </summary>
        public void Bind(Run newRun, InventoryView inventoryView)
        {
            UnbindRun();
            run = newRun;
            inventory = inventoryView;
            if (run != null)
            {
                run.Moves.PartMoved += OnMoved;
                run.Moves.PartBinned += OnBinned;
                run.Commands.PartBought += OnBought;
            }
            Subscribe();
            Reconcile();
        }

        /// <summary>Stops following and removes every Part object.</summary>
        public void Unbind()
        {
            UnbindRun();
            Forget();
            Clear();
        }

        /// <summary>Removes every Part object (and the mark).</summary>
        public void Clear()
        {
            marked = null;
            for (int i = 0; i < views.Count; i++) Remove(views[i]);
            views.Clear();
        }

        private void UnbindRun()
        {
            if (run == null) return;
            run.Moves.PartMoved -= OnMoved;
            run.Moves.PartBinned -= OnBinned;
            run.Commands.PartBought -= OnBought;
            run = null;
        }

        private void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;
            ShipView.Redrawn += OnRedrawn;
            InventoryView.Redrawn += OnRedrawn;
        }

        private void Forget()
        {
            if (!subscribed) return;
            subscribed = false;
            ShipView.Redrawn -= OnRedrawn;
            InventoryView.Redrawn -= OnRedrawn;
        }

        private void OnDisable()
        {
            Forget();
        }

        private void OnEnable()
        {
            if (run != null) Subscribe();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void OnRedrawn()
        {
            // A destroyed spawner (for example after a scene reload in edit mode) lets go.
            if (this == null)
            {
                Forget();
                return;
            }
            Reconcile();
        }

        private void OnMoved(MoveResult result)
        {
            Reconcile();
        }

        private void OnBinned(BinResult result)
        {
            Reconcile();
        }

        private void OnBought(BuyResult result)
        {
            Reconcile();
        }

        /// <summary>The builder's sample request, shown as this view's game sample below.</summary>
        public void ShowSample(SampleRequest request)
        {
            ShowSample(SampleSupport.NewRun(request.Seed), SampleSupport.Balance, request.IsSubject,
                SampleSupport.Dialog(request), SampleSupport.Conditions(request));
        }

        /// <summary>Sample for screenshots: follows the views and draws what they show.</summary>
        public void ShowSample(Run sampleRun, BalanceData balance, bool isSubject, string dialog, int[] conditions)
        {
            Subscribe();
            Reconcile();
        }

        /// <summary>Nothing to center.</summary>
        public void CenterOn(Vector3 worldPoint)
        {
        }

        /// <summary>
        /// Brings the Part objects in line with what the views show: one Part object
        /// for every part on a shown ship and in the inventory, each in its slot with
        /// the bar color of its place. A dragged part keeps its drag and its slot
        /// stays empty. Objects for parts that are gone are removed, and so is a
        /// mark on a part that is gone.
        /// </summary>
        public void Reconcile()
        {
            if (partPrefab == null) return;
            views.RemoveAll(v => v == null);

            List<Wanted> wanted = new List<Wanted>();
            ShipView[] ships = FindObjectsByType<ShipView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int s = 0; s < ships.Length; s++)
            {
                ShipView ship = ships[s];
                if (ship == null || ship.CurrentShip == null) continue;
                for (int i = 0; i < GameRules.PartSlotsPerShip; i++)
                {
                    Part part = ship.DisplayPart(i);
                    if (part == null) continue;
                    Wanted w = new Wanted();
                    w.Host = ship;
                    w.Slot = i;
                    w.Part = part;
                    w.Color = ship.BarColorOf(part);
                    wanted.Add(w);
                }
            }

            InventoryView inv = inventory != null ? inventory : FindFirstObjectByType<InventoryView>();
            if (inv != null)
            {
                for (int i = 0; i < inv.SlotCount; i++)
                {
                    Part part = inv.PartAt(i);
                    if (part == null) continue;
                    Wanted w = new Wanted();
                    w.Host = inv;
                    w.Slot = i;
                    w.Part = part;
                    w.Color = inv.BarColorOf(part);
                    wanted.Add(w);
                }
            }

            List<PartView> keep = new List<PartView>();
            for (int i = 0; i < wanted.Count; i++)
            {
                Wanted w = wanted[i];
                PartView pv = Find(w.Part);
                if (pv == null)
                {
                    pv = Create();
                    if (pv == null) continue;
                }
                keep.Add(pv);
                if (pv.IsDragging) continue;
                pv.Show(w.Part, w.Color);
                w.Host.Attach(w.Slot, pv);
            }

            for (int i = views.Count - 1; i >= 0; i--)
            {
                if (keep.Contains(views[i])) continue;
                Remove(views[i]);
                views.RemoveAt(i);
            }

            ApplyMark();
            if (marked != null && Find(marked) == null) marked = null;
        }

        private PartView Find(Part part)
        {
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i] != null && ReferenceEquals(views[i].ShownPart, part)) return views[i];
            }
            return null;
        }

        private PartView Create()
        {
            GameObject go = Instantiate(partPrefab);
            go.name = partPrefab.name;
            if (!go.activeSelf) go.SetActive(true);
            PartView pv = go.GetComponent<PartView>();
            if (pv == null)
            {
                Debug.LogError("[PartSpawner] The Part prefab has no PartView on its root.");
                DestroyObject(go);
                return null;
            }
            views.Add(pv);
            return pv;
        }

        private static void Remove(PartView pv)
        {
            if (pv == null) return;
            if (PartView.IsAlive(pv.Host)) pv.Host.Detach(pv);
            pv.gameObject.SetActive(false);
            DestroyObject(pv.gameObject);
        }

        private static void DestroyObject(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
    }
}
