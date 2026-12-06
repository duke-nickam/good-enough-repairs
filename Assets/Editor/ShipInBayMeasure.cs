/*
 * SHIP IN BAY MEASURE
 *
 * Batch-mode check of the ships in bays 1 to 3. It builds Assets/Prefabs/UX/ship_in_bay.spec.json
 * into Main.unity with PrefabSpecBuilder, shows a sample ship in each placed bay (day 1,
 * seed = bay number, with the spec's sampleConditions applied) and measures in screen
 * pixels at the spec's reference size.
 *
 * HOW TO RUN
 *   Unity -batchmode -projectPath <project> -quit
 *     -executeMethod GoodEnoughRepairs.EditorTools.ShipInBayMeasure.Run
 *
 * OUTPUT
 *   TOLERANCE: 1 px
 *   MEASURE <name>: <measured> expected <expected> PASS|FAIL
 *   RESULT: PASS or RESULT: FAIL (last line)
 * Exit code 0 on PASS, 1 on FAIL, a failed build, or a missing object.
 *
 * MEASUREMENTS
 *   1. For each of bays 1, 2 and 3, one line: the center of the ship's content bounds
 *      (body and slot areas, ShipView.TryGetContentBounds) against the center of that bay's
 *      screen rectangle in the spec (scene.bays, or the single scene rectangle as bay 1).
 *      A bay the spec does not place is a FAIL (missing).
 *   1b. For a bay that names an anchor (scene.bays[].anchor), two lines instead:
 *      - the ship's position (the instance origin and the content center) against the
 *        anchor's position: the content center must be on the anchor, within the
 *        tolerance in pixels;
 *      - the ship's scale against the anchor's world scale (tolerance 0.001).
 *      A missing anchor is a FAIL (missing). The anchors are looked up inside the
 *      Station.prefab instance of the scene, found by its source prefab wherever it
 *      sits (PrefabSpecBuilder.FindPrefabInstance), the same way the builder does.
 *   2. For bay 1: the first sample part of each band (red, green, blue), judged with
 *      BarBand against the sample ship's required level. The bar fill is read from the
 *      Part object the PartSpawner makes for that slot (ShipView.PartViewAt, then
 *      PartView.barFill). Two lines: the fill ratio (fill width / full bar width)
 *      against condition / 100, within the tolerance in pixels, and the fill color
 *      against the band's color. The full bar width is the fill sprite's width at the
 *      Part prefab's full bar scale (PartView.barFill X scale at start is 100%).
 *
 * Where values come from: rectangles, anchors and sample conditions from the spec, the
 * required level from the generated ship. The balance is read from Assets/GameData/balance.json.
 * The scene is not saved after the sample ships are shown.
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GoodEnoughRepairs.EditorTools
{
    public static class ShipInBayMeasure
    {
        private const string SpecPath = "Assets/Prefabs/UX/ship_in_bay.spec.json";
        private const float TolerancePx = 1f;
        private const float ScaleTolerance = 0.001f;

        private static bool failed;

        /// <summary>Batch entry method.</summary>
        public static void Run()
        {
            failed = false;
            int code;
            try
            {
                Measure();
            }
            catch (Exception e)
            {
                Debug.Log("MEASURE error: " + e.Message + " expected no error FAIL");
                failed = true;
            }
            Debug.Log(failed ? "RESULT: FAIL" : "RESULT: PASS");
            code = failed ? 1 : 0;
            EditorApplication.Exit(code);
        }

        private static string N(float v)
        {
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string V(Vector3 v)
        {
            return N(v.x) + "," + N(v.y) + "," + N(v.z);
        }

        private static void Line(string name, string measured, string expected, bool pass)
        {
            if (!pass) failed = true;
            Debug.Log("MEASURE " + name + ": " + measured + " expected " + expected + (pass ? " PASS" : " FAIL"));
        }

        private static void Missing(string name, string what)
        {
            Line(name, "missing (" + what + ")", "present", false);
        }

        private static int PartIndex(string name)
        {
            PartType type;
            switch (name)
            {
                case "Engine": type = PartType.Engine; break;
                case "HullPlate": type = PartType.HullPlate; break;
                case "ShieldGenerator": type = PartType.ShieldGenerator; break;
                case "Thruster": type = PartType.Thruster; break;
                case "PowerCore": type = PartType.PowerCore; break;
                default: return -1;
            }
            PartType[] all = PartTypes.All;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == type) return i;
            }
            return -1;
        }

        private static Vector2 ToPx(Camera cam, Vector3 world, float refW, float refH)
        {
            Vector3 v = cam.WorldToViewportPoint(world);
            return new Vector2(v.x * refW, (1f - v.y) * refH);
        }

        private static float WidthPx(Camera cam, Bounds b, float refW, float refH)
        {
            Vector2 a = ToPx(cam, b.min, refW, refH);
            Vector2 c = ToPx(cam, b.max, refW, refH);
            return Mathf.Abs(c.x - a.x);
        }

        // What the spec places for one bay: the scene instance name, and either an
        // anchor name or a rectangle.
        private sealed class Placement
        {
            public string InstanceName;
            public string AnchorName;
            public Rect Rect;
        }

        // One entry per bay (index 0 is bay 1). Null when the spec does not place it.
        private static Placement[] PlacementsOf(PrefabSpec spec, SpecScene sc)
        {
            Placement[] result = new Placement[GameRules.DockingBays];
            bool hasBays = sc.bays != null && sc.bays.Length > 0;
            if (hasBays)
            {
                for (int i = 0; i < sc.bays.Length; i++)
                {
                    SpecBay b = sc.bays[i];
                    if (b == null || b.bay < 1 || b.bay > result.Length) continue;
                    bool hasAnchor = !string.IsNullOrEmpty(b.anchor);
                    if (!hasAnchor && (b.rectW <= 0f || b.rectH <= 0f)) continue;
                    Placement p = new Placement();
                    p.InstanceName = PrefabSpecBuilder.InstanceName(spec.root.name, b.bay);
                    p.AnchorName = hasAnchor ? b.anchor : null;
                    p.Rect = new Rect(b.rectX, b.rectY, b.rectW, b.rectH);
                    result[b.bay - 1] = p;
                }
            }
            else if (sc.rectW > 0f)
            {
                Placement p = new Placement();
                p.InstanceName = spec.root.name;
                p.Rect = new Rect(sc.rectX, sc.rectY, sc.rectW, sc.rectH);
                result[0] = p;
            }
            return result;
        }

        private static void MissingAllBays(string what)
        {
            for (int bay = 1; bay <= GameRules.DockingBays; bay++) Missing("bay " + bay + " ship center", what);
        }

        private static void Measure()
        {
            Debug.Log("TOLERANCE: " + N(TolerancePx) + " px");

            if (!File.Exists(SpecPath)) { MissingAllBays(SpecPath); return; }
            PrefabSpec spec = JsonUtility.FromJson<PrefabSpec>(File.ReadAllText(SpecPath));
            if (spec == null || spec.scene == null || spec.root == null) { MissingAllBays("spec scene"); return; }
            SpecScene sc = spec.scene;
            if (sc.refWidth <= 0f || sc.refHeight <= 0f)
            {
                MissingAllBays("scene.refWidth, refHeight");
                return;
            }

            Placement[] placements = PlacementsOf(spec, sc);

            PrefabSpecBuilder.Build(SpecPath);

            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null) { MissingAllBays("scene camera"); return; }
            cam.aspect = sc.refWidth / sc.refHeight;

            try
            {
                BalanceData balance = PrefabSpecBuilder.LoadBalance();
                if (balance == null || balance.days == null || balance.days.Length == 0)
                {
                    MissingAllBays("balance.json");
                    return;
                }

                // The Station instance, found by its source prefab wherever it sits
                // in the scene, the same way the builder finds it.
                int stationCount;
                GameObject stationInstance = PrefabSpecBuilder.FindPrefabInstance(
                    PrefabSpecBuilder.StationPrefabPath, out stationCount);

                PartSpawner spawner = UnityEngine.Object.FindFirstObjectByType<PartSpawner>(FindObjectsInactive.Include);

                ShipView[] views = UnityEngine.Object.FindObjectsByType<ShipView>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int bay = 1; bay <= placements.Length; bay++)
                {
                    Placement p = placements[bay - 1];
                    string label = "bay " + bay + " ship center";
                    if (p == null) { Missing(label, "the spec does not place bay " + bay); continue; }

                    ShipView view = null;
                    for (int i = 0; i < views.Length; i++)
                    {
                        if (views[i] != null && views[i].gameObject.name == p.InstanceName) view = views[i];
                    }
                    if (view == null) { Missing(label, p.InstanceName + " in " + sc.path); continue; }

                    Transform anchor = null;
                    if (p.AnchorName != null)
                    {
                        anchor = stationInstance == null
                            ? null
                            : PrefabSpecBuilder.FindAnchor(stationInstance.transform, p.AnchorName);
                        if (anchor == null)
                        {
                            Missing("bay " + bay + " anchor " + p.AnchorName, "inside the Station instance in " + sc.path);
                            continue;
                        }
                    }

                    MeasureView(sc, view, cam, balance, bay, p.Rect, anchor, spawner);
                }
            }
            finally
            {
                cam.ResetAspect();
            }
        }

        private static void MeasureView(SpecScene sc, ShipView view, Camera cam, BalanceData balance, int bay,
            Rect rect, Transform anchor, PartSpawner spawner)
        {
            int margin = BarBand.SurplusMargin(balance.requiredFighterPercent, balance.requiredFreighterPercent);
            Ship ship = ShipFactory.Create(balance, balance.days[0], new System.Random(bay));
            DockingBays bays = new DockingBays();
            bays.TryDock(ship);

            int[] overrides = new int[PartTypes.All.Length];
            for (int i = 0; i < overrides.Length; i++) overrides[i] = -1;
            if (sc.sampleConditions != null)
            {
                for (int i = 0; i < sc.sampleConditions.Length; i++)
                {
                    SpecPartCondition c = sc.sampleConditions[i];
                    if (c == null) continue;
                    int idx = PartIndex(c.part);
                    if (idx >= 0) overrides[idx] = c.condition;
                }
            }
            view.Show(ship, margin, overrides);

            // The Part objects are made by the spawner: bring them in line now.
            if (spawner != null) spawner.Reconcile();

            // 1. Ship center against this bay's center (or its anchor).
            Bounds bounds;
            if (!view.TryGetContentBounds(out bounds))
            {
                Missing("bay " + bay + " ship center", "content bounds");
            }
            else if (anchor != null)
            {
                Vector2 got = ToPx(cam, bounds.center, sc.refWidth, sc.refHeight);
                Vector2 want = ToPx(cam, anchor.position, sc.refWidth, sc.refHeight);
                bool ok = Mathf.Abs(got.x - want.x) <= TolerancePx && Mathf.Abs(got.y - want.y) <= TolerancePx;
                Line("ship position vs anchor " + anchor.name + " (origin " + V(view.transform.position) +
                    ", content center px x,y)", N(got.x) + "," + N(got.y),
                    N(want.x) + "," + N(want.y) + " (anchor at " + V(anchor.position) + ")", ok);

                Vector3 gotScale = view.transform.lossyScale;
                Vector3 wantScale = anchor.lossyScale;
                bool scaleOk = Mathf.Abs(gotScale.x - wantScale.x) <= ScaleTolerance &&
                    Mathf.Abs(gotScale.y - wantScale.y) <= ScaleTolerance;
                Line("ship scale vs anchor " + anchor.name + " (x,y)", N(gotScale.x) + "," + N(gotScale.y),
                    N(wantScale.x) + "," + N(wantScale.y), scaleOk);
            }
            else
            {
                Vector2 got = ToPx(cam, bounds.center, sc.refWidth, sc.refHeight);
                Vector2 want = new Vector2(rect.x + rect.width / 2f, rect.y + rect.height / 2f);
                bool ok = Mathf.Abs(got.x - want.x) <= TolerancePx && Mathf.Abs(got.y - want.y) <= TolerancePx;
                Line("ship center vs bay " + bay + " center (px x,y)", N(got.x) + "," + N(got.y),
                    N(want.x) + "," + N(want.y), ok);
            }

            if (bay != 1) return;

            // The full bar scale comes from the Part prefab (its X scale at start is 100%).
            float fullLocalX = 0f;
            if (spawner != null && spawner.partPrefab != null)
            {
                PartView prefabView = spawner.partPrefab.GetComponent<PartView>();
                if (prefabView != null && prefabView.barFill != null)
                {
                    fullLocalX = Mathf.Abs(prefabView.barFill.transform.localScale.x);
                }
            }

            // 2. One bar per band, from the spec's sample conditions (bay 1).
            BarBandKind[] bands = { BarBandKind.Red, BarBandKind.Green, BarBandKind.Blue };
            string[] names = { "red", "green", "blue" };
            for (int b = 0; b < bands.Length; b++)
            {
                SpecPartCondition pick = null;
                int pickIndex = -1;
                if (sc.sampleConditions != null)
                {
                    for (int i = 0; i < sc.sampleConditions.Length && pick == null; i++)
                    {
                        SpecPartCondition c = sc.sampleConditions[i];
                        if (c == null) continue;
                        int idx = PartIndex(c.part);
                        if (idx < 0) continue;
                        if (BarBand.Of(c.condition, ship.RequiredLevel, margin) == bands[b])
                        {
                            pick = c;
                            pickIndex = idx;
                        }
                    }
                }
                if (pick == null) { Missing(names[b] + " bar", "no sample condition in this band"); continue; }

                string label = names[b] + " bar " + pick.part;
                if (spawner == null) { Missing(label, "PartSpawner in " + sc.path); continue; }
                if (spawner.partPrefab == null) { Missing(label, "PartSpawner.partPrefab"); continue; }

                PartView part = view.PartViewAt(pickIndex);
                if (part == null) { Missing(label, "Part object in the slot"); continue; }
                SpriteRenderer fill = part.barFill;
                if (fill == null || fill.sprite == null) { Missing(label, "bar fill"); continue; }
                if (fullLocalX <= 0f) { Missing(label, "full bar scale of the Part prefab"); continue; }

                Transform parent = fill.transform.parent;
                float parentScaleX = parent == null ? 1f : Mathf.Abs(parent.lossyScale.x);
                Bounds fb = fill.bounds;
                float fullWorld = fill.sprite.bounds.size.x * fullLocalX * parentScaleX;
                Bounds fullBounds = new Bounds(fb.center, new Vector3(fullWorld, fb.size.y, fb.size.z));

                float fullPx = WidthPx(cam, fullBounds, sc.refWidth, sc.refHeight);
                float fillPx = WidthPx(cam, fb, sc.refWidth, sc.refHeight);
                float expectedRatio = pick.condition / (float)Part.MaxCondition;
                float measuredRatio = fullPx > 0f ? fillPx / fullPx : 0f;
                bool fillOk = fullPx > 0f && Mathf.Abs(fillPx - expectedRatio * fullPx) <= TolerancePx;
                Line(label + " fill ratio (" + N(fillPx) + " of " + N(fullPx) + " px)",
                    N(measuredRatio), N(expectedRatio), fillOk);

                Color32 gotColor = fill.color;
                Color32 wantColor = BarColors.ColorOf(bands[b], view.belowColor, view.passesColor, view.surplusColor);
                bool colorOk = gotColor.r == wantColor.r && gotColor.g == wantColor.g &&
                    gotColor.b == wantColor.b && gotColor.a == wantColor.a;
                Line(label + " color", "#" + ColorUtility.ToHtmlStringRGBA(gotColor),
                    "#" + ColorUtility.ToHtmlStringRGBA(wantColor) + " (" + names[b] + ")", colorOk);
            }
        }
    }
}
