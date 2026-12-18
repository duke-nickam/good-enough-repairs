/*
 * SPEC LAYOUT SAVER
 *
 * The designer arranges the station in the Unity editor; this tool writes those
 * positions back into the prefab specs, so the next builder run keeps them.
 * It is the reverse of PrefabSpecBuilder for layout values only.
 *
 * HOW TO USE (in the editor, with Assets/Scenes/Main.unity open)
 *   Tools > Good Enough Repairs > Save layout to specs
 *   Tools > Good Enough Repairs > Build prefabs from specs (runs PrefabSpecBuilder.BuildAll)
 *
 * FROM CODE (tests)
 *   SaveLayout()              the specs in Assets/Prefabs/UX (what the menu uses)
 *   SaveLayout(specFolder)    the specs in any folder (top level only)
 *
 * WHAT IT WRITES (only values that differ; the file's own formatting is kept)
 *   Each spec object and each spec instance ("instances"), found by name under the
 *   prefab's instance in the open scene (hidden objects included), or under the
 *   prefab asset when the scene has no single instance of it:
 *     posX, posY        local position
 *     scaleX, scaleY    local scale
 *     textSize          from the TextMesh character size (objects only; the builder's rule reversed)
 *   The spec's "scene" block, for a prefab placed once by world values:
 *     worldX, worldY    the instance's position
 *     worldScale        the instance's scale
 * WHAT IT SKIPS
 *   The root object; posZ and scaleZ; specs placed by screen rectangles ("bays":
 *   the ships), because StationView moves the ships at runtime; names that
 *   appear twice among the objects (or among the instances) of one prefab.
 *   Everything inside a prefab instance: those objects belong to the inner
 *   prefab's own spec and are never written into the outer spec as objects.
 * MOVED OBJECTS INSIDE A VARIANT OR A CHANGED INSTANCE
 *   A spec with "basePrefab" (a variant), and each instance that has a "changes"
 *   array, keep a moved object as a "position" change:
 *     the object is found by its name path under the variant root or the instance
 *     (names that repeat among siblings are skipped);
 *     it counts as moved when its x or y differs from the position the spec gives
 *     it (its position change, or else the base or inner prefab's value);
 *     a moved object with a position change gets that value updated (z is kept);
 *     a moved object without one gets one added;
 *     an object moved back to the base's value loses its position change.
 *   Nothing else is written: text, sprite, color and field changes stay as they
 *   are, and a value only the base or inner prefab holds is never copied into the
 *   spec. An object that was not moved changes no text, even when its position
 *   change equals the base's.
 * Every change is listed in the Console, one line per value.
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoodEnoughRepairs.EditorTools
{
    public static class SpecLayoutSaver
    {
        private const string SpecFolder = "Assets/Prefabs/UX";
        private const float DefaultTextSize = 0.3f;  // same as PrefabSpecBuilder
        private const float TextSizeDivisor = 6.4f;  // same as PrefabSpecBuilder
        private const float Tolerance = 0.0005f;

        [MenuItem("Tools/Good Enough Repairs/Save layout to specs")]
        public static void SaveLayoutMenu()
        {
            List<string> changes = SaveLayout();
            string text = changes.Count == 0
                ? "The specs already match the layout. Nothing was changed."
                : changes.Count + " value(s) written to the specs. The list is in the Console.\n\n" +
                  "Run Build prefabs from specs next, then commit the specs, prefabs and scene.";
            EditorUtility.DisplayDialog("Save layout to specs", text, "OK");
        }

        [MenuItem("Tools/Good Enough Repairs/Build prefabs from specs")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PrefabSpecBuilder.BuildAll();
            Debug.Log("Build prefabs from specs: done.");
        }

        /// <summary>Writes the layout of the open scene into the specs. Returns one line per changed value.</summary>
        public static List<string> SaveLayout()
        {
            return SaveLayout(SpecFolder);
        }

        /// <summary>
        /// Writes the layout of the open scenes into the *.spec.json files directly in the given folder.
        /// Returns one line per changed value.
        /// </summary>
        public static List<string> SaveLayout(string specFolder)
        {
            var changes = new List<string>();
            string[] files = Directory.GetFiles(specFolder, "*.spec.json", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string raw in files)
            {
                string path = raw.Replace('\\', '/');
                string text = File.ReadAllText(path);
                string updated = SaveSpec(path, text, changes);
                if (updated != text) File.WriteAllText(path, updated);
            }
            AssetDatabase.Refresh();
            foreach (string line in changes) Debug.Log("Save layout to specs: " + line);
            return changes;
        }

        private static string SaveSpec(string path, string text, List<string> changes)
        {
            string prefabPath = StringValue(text, "prefabPath");
            GameObject prefab = prefabPath == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return text;
            string file = Path.GetFileName(path);

            List<GameObject> instances = InstancesOf(prefabPath);
            GameObject source = instances.Count == 1 ? instances[0] : prefab;

            var objects = new Dictionary<string, Transform>();
            var objectsTwice = new HashSet<string>();
            var inner = new Dictionary<string, Transform>();
            var innerTwice = new HashSet<string>();
            Collect(source.transform, objects, objectsTwice, inner, innerTwice);

            text = SaveEntries(text, "objects", objects, objectsTwice, true, file, changes);
            text = SaveEntries(text, "instances", inner, innerTwice, false, file, changes);
            text = SaveInstanceChanges(text, inner, innerTwice, file, changes);
            string variantBase = StringValue(text, "basePrefab");
            if (!string.IsNullOrEmpty(variantBase))
            {
                text = SaveChangePositions(text, source.transform, variantBase.Replace('\\', '/'), file, changes);
            }

            // Scene placement by world values (not the ships' screen rectangles).
            int sceneAt = text.IndexOf("\"scene\"", StringComparison.Ordinal);
            if (sceneAt >= 0 && instances.Count == 1)
            {
                int open = text.IndexOf('{', sceneAt);
                int close = ObjectEnd(text, open);
                string block = close < 0 ? null : text.Substring(open, close - open + 1);
                if (block != null && block.IndexOf("\"bays\"", StringComparison.Ordinal) < 0)
                {
                    Transform t = instances[0].transform;
                    string label = file + " scene";
                    string b = SetNumber(block, "worldX", t.position.x, 0f, label, changes);
                    b = SetNumber(b, "worldY", t.position.y, 0f, label, changes);
                    b = SetNumber(b, "worldScale", t.localScale.x, 1f, label, changes);
                    if (b != block) text = text.Substring(0, open) + b + text.Substring(close + 1);
                }
            }
            return text;
        }

        // Saves layout values of each entry of one array ("objects" or "instances") of the spec text.
        private static string SaveEntries(string text, string arrayKey, Dictionary<string, Transform> byName,
            HashSet<string> twice, bool readText, string file, List<string> changes)
        {
            string key = "\"" + arrayKey + "\"";
            int arrayAt = text.IndexOf(key, StringComparison.Ordinal);
            int arrayEnd = arrayAt < 0 ? -1 : ArrayEnd(text, text.IndexOf('[', arrayAt));
            if (arrayAt < 0 || arrayEnd <= arrayAt) return text;

            var names = new List<string>();
            foreach (Match m in Regex.Matches(text.Substring(arrayAt, arrayEnd - arrayAt),
                         "\"name\"\\s*:\\s*\"([^\"]+)\""))
            {
                names.Add(m.Groups[1].Value);
            }
            foreach (string name in names)
            {
                if (twice.Contains(name) || !byName.TryGetValue(name, out Transform t)) continue;
                // Found again each time: an earlier edit moves the text after it.
                arrayAt = text.IndexOf(key, StringComparison.Ordinal);
                arrayEnd = ArrayEnd(text, text.IndexOf('[', arrayAt));
                if (arrayEnd <= arrayAt) continue;
                Match at = new Regex("\"name\"\\s*:\\s*\"" + Regex.Escape(name) + "\"")
                    .Match(text, arrayAt, arrayEnd - arrayAt);
                if (!at.Success) continue;
                int open = text.LastIndexOf('{', at.Index);
                int close = ObjectEnd(text, open);
                if (open < 0 || close < 0) continue;
                string obj = text.Substring(open, close - open + 1);
                string before = obj;
                obj = SetNumber(obj, "posX", t.localPosition.x, 0f, file + " " + name, changes);
                obj = SetNumber(obj, "posY", t.localPosition.y, 0f, file + " " + name, changes);
                obj = SetNumber(obj, "scaleX", t.localScale.x, 1f, file + " " + name, changes);
                obj = SetNumber(obj, "scaleY", t.localScale.y, 1f, file + " " + name, changes);
                if (readText)
                {
                    TextMesh tm = t.GetComponent<TextMesh>();
                    if (tm != null)
                    {
                        obj = SetNumber(obj, "textSize", tm.characterSize * TextSizeDivisor, DefaultTextSize,
                            file + " " + name, changes);
                    }
                }
                if (obj != before) text = text.Substring(0, open) + obj + text.Substring(close + 1);
            }
            return text;
        }

        // For each instance that has a "changes" array: keeps its moved inner objects as position changes.
        private static string SaveInstanceChanges(string text, Dictionary<string, Transform> byName,
            HashSet<string> twice, string file, List<string> changes)
        {
            string key = "\"instances\"";
            int arrayAt = text.IndexOf(key, StringComparison.Ordinal);
            int arrayEnd = arrayAt < 0 ? -1 : ArrayEnd(text, text.IndexOf('[', arrayAt));
            if (arrayAt < 0 || arrayEnd <= arrayAt) return text;

            var names = new List<string>();
            foreach (Match m in Regex.Matches(text.Substring(arrayAt, arrayEnd - arrayAt),
                         "\"name\"\\s*:\\s*\"([^\"]+)\""))
            {
                names.Add(m.Groups[1].Value);
            }
            foreach (string name in names)
            {
                if (twice.Contains(name) || !byName.TryGetValue(name, out Transform t)) continue;
                // Found again each time: an earlier edit moves the text after it.
                arrayAt = text.IndexOf(key, StringComparison.Ordinal);
                arrayEnd = ArrayEnd(text, text.IndexOf('[', arrayAt));
                if (arrayEnd <= arrayAt) continue;
                Match at = new Regex("\"name\"\\s*:\\s*\"" + Regex.Escape(name) + "\"")
                    .Match(text, arrayAt, arrayEnd - arrayAt);
                if (!at.Success) continue;
                int open = text.LastIndexOf('{', at.Index);
                int close = ObjectEnd(text, open);
                if (open < 0 || close < 0) continue;
                string obj = text.Substring(open, close - open + 1);
                if (!Regex.IsMatch(obj, "\"changes\"\\s*:\\s*\\[")) continue;
                string innerPrefab = StringValue(obj, "prefab");
                if (string.IsNullOrEmpty(innerPrefab)) continue;
                string updated = SaveChangePositions(obj, t, innerPrefab.Replace('\\', '/'), file + " " + name, changes);
                if (updated != obj) text = text.Substring(0, open) + updated + text.Substring(close + 1);
            }
            return text;
        }

        // Compares every object under target (by name path) with the position the spec gives it and
        // writes moved ones as position changes in the JSON object text "container". The base value comes
        // from the base (or inner) prefab asset, never from the live object's own overrides.
        private static string SaveChangePositions(string container, Transform target, string basePath,
            string label, List<string> changes)
        {
            GameObject baseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(basePath);
            if (baseAsset == null) return container;
            var live = new List<KeyValuePair<string, Transform>>();
            WalkPaths(target, "", live);
            foreach (KeyValuePair<string, Transform> pair in live)
            {
                Transform baseT = baseAsset.transform.Find(pair.Key);
                if (baseT == null) continue;
                container = SavePosition(container, pair.Key, pair.Value.localPosition, baseT.localPosition,
                    label, changes);
            }
            return container;
        }

        // Every descendant with its name path. Children whose name repeats among their siblings are skipped.
        private static void WalkPaths(Transform parent, string prefix, List<KeyValuePair<string, Transform>> found)
        {
            var count = new Dictionary<string, int>();
            for (int i = 0; i < parent.childCount; i++)
            {
                string n = parent.GetChild(i).name;
                count[n] = count.TryGetValue(n, out int c) ? c + 1 : 1;
            }
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (count[child.name] > 1) continue;
                string path = prefix.Length == 0 ? child.name : prefix + "/" + child.name;
                found.Add(new KeyValuePair<string, Transform>(path, child));
                WalkPaths(child, path, found);
            }
        }

        private static string SavePosition(string text, string path, Vector3 live, Vector3 baseValue,
            string label, List<string> changes)
        {
            Match head = Regex.Match(text, "\"changes\"\\s*:\\s*\\[");
            int arrayOpen = head.Success ? head.Index + head.Length - 1 : -1;
            int arrayClose = arrayOpen < 0 ? -1 : ArrayEnd(text, arrayOpen);
            if (head.Success && arrayClose < 0) return text;

            int entryOpen = -1;
            int entryClose = -1;
            string entry = null;
            if (head.Success)
            {
                int i = arrayOpen + 1;
                while (i < arrayClose)
                {
                    int o = text.IndexOf('{', i, arrayClose - i);
                    if (o < 0) break;
                    int c = ObjectEnd(text, o);
                    if (c < 0 || c > arrayClose) break;
                    string e = text.Substring(o, c - o + 1);
                    if (StringValue(e, "kind") == "position" && StringValue(e, "object") == path)
                    {
                        entryOpen = o;
                        entryClose = c;
                        entry = e;
                        break;
                    }
                    i = c + 1;
                }
            }

            string where = label + " " + path + " position";
            bool sameAsBase = Mathf.Abs(live.x - baseValue.x) <= Tolerance && Mathf.Abs(live.y - baseValue.y) <= Tolerance;
            if (entry == null)
            {
                if (sameAsBase) return text;
                string value = Format(live.x) + "," + Format(live.y) + "," + Format(live.z);
                changes.Add(where + ": (base) -> " + value);
                string add = "{\"object\": \"" + path.Replace("\\", "\\\\").Replace("\"", "\\\"") +
                             "\", \"kind\": \"position\", \"value\": \"" + value + "\"}";
                return AddChangeEntry(text, arrayOpen, arrayClose, add);
            }

            Match vm = Regex.Match(entry, "\"value\"\\s*:\\s*\"([^\"]*)\"");
            if (!vm.Success || !TryParseVector(vm.Groups[1].Value, out Vector3 spec)) return text;
            bool moved = Mathf.Abs(live.x - spec.x) > Tolerance || Mathf.Abs(live.y - spec.y) > Tolerance;
            if (!moved) return text;

            if (sameAsBase && Mathf.Abs(spec.z - baseValue.z) <= Tolerance)
            {
                changes.Add(where + ": " + vm.Groups[1].Value + " -> (base)");
                int start = entryOpen;
                int end = entryClose + 1;
                int p = start - 1;
                while (p > arrayOpen && char.IsWhiteSpace(text[p])) p--;
                if (p > arrayOpen && text[p] == ',')
                {
                    start = p;
                }
                else
                {
                    int q = end;
                    while (q < arrayClose && char.IsWhiteSpace(text[q])) q++;
                    if (q < arrayClose && text[q] == ',')
                    {
                        q++;
                        while (q < arrayClose && char.IsWhiteSpace(text[q])) q++;
                        end = q;
                    }
                }
                return text.Remove(start, end - start);
            }

            string newValue = Format(live.x) + "," + Format(live.y) + "," + Format(spec.z);
            changes.Add(where + ": " + vm.Groups[1].Value + " -> " + newValue);
            int valueAt = entryOpen + vm.Groups[1].Index;
            return text.Substring(0, valueAt) + newValue + text.Substring(valueAt + vm.Groups[1].Length);
        }

        private static bool TryParseVector(string value, out Vector3 v)
        {
            v = Vector3.zero;
            string[] parts = value.Split(',');
            if (parts.Length != 3) return false;
            float x, y, z;
            if (!float.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                !float.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                !float.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out z))
            {
                return false;
            }
            v = new Vector3(x, y, z);
            return true;
        }

        // Adds one entry at the end of the "changes" array, or adds the array when the object has none.
        private static string AddChangeEntry(string text, int arrayOpen, int arrayClose, string entry)
        {
            if (arrayOpen >= 0)
            {
                int last = arrayClose - 1;
                while (last > arrayOpen && char.IsWhiteSpace(text[last])) last--;
                string sep = last == arrayOpen ? "" : ", ";
                return text.Substring(0, last + 1) + sep + entry + text.Substring(last + 1);
            }
            // No "changes" array yet: append one to the outermost object of the given
            // text. This assumes the text is a whole spec (a variant) or a whole single object.
            int end = text.LastIndexOf('}');
            int l = end - 1;
            while (l > 0 && char.IsWhiteSpace(text[l])) l--;
            string s = text[l] == '{' ? " " : ", ";
            return text.Substring(0, l + 1) + s + "\"changes\": [" + entry + "] " + text.Substring(end);
        }

        // Outermost instances of the prefab in the open scenes.
        private static List<GameObject> InstancesOf(string prefabPath)
        {
            var found = new List<GameObject>();
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        GameObject go = t.gameObject;
                        if (PrefabUtility.IsOutermostPrefabInstanceRoot(go) &&
                            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == prefabPath)
                        {
                            found.Add(go);
                        }
                    }
                }
            }
            return found;
        }

        // Every object under the root (hidden ones too) by name, and every prefab instance placed in it
        // by name. The inside of an instance is not walked: it belongs to the inner prefab's spec.
        // Names seen twice (among objects, or among instances) are listed apart.
        private static void Collect(Transform root, Dictionary<string, Transform> objects,
            HashSet<string> objectsTwice, Dictionary<string, Transform> instances, HashSet<string> instancesTwice)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (PrefabUtility.IsAnyPrefabInstanceRoot(c.gameObject))
                {
                    if (instances.ContainsKey(c.name)) instancesTwice.Add(c.name);
                    else instances[c.name] = c;
                    continue;
                }
                if (objects.ContainsKey(c.name)) objectsTwice.Add(c.name);
                else objects[c.name] = c;
                Collect(c, objects, objectsTwice, instances, instancesTwice);
            }
        }

        // Sets "key": value in one JSON object's text. A missing key is added only when the value is not its default.
        private static string SetNumber(string obj, string key, float value, float defaultValue, string label,
            List<string> changes)
        {
            var re = new Regex("\"" + key + "\"\\s*:\\s*(-?[0-9][0-9.eE+-]*)");
            Match m = re.Match(obj);
            string number = Format(value);
            if (m.Success)
            {
                float old = float.Parse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (Mathf.Abs(old - value) <= Tolerance) return obj;
                changes.Add(label + " " + key + ": " + m.Groups[1].Value + " -> " + number);
                return obj.Substring(0, m.Groups[1].Index) + number +
                       obj.Substring(m.Groups[1].Index + m.Groups[1].Length);
            }
            if (Mathf.Abs(value - defaultValue) <= Tolerance) return obj;
            changes.Add(label + " " + key + ": (" + Format(defaultValue) + ") -> " + number);
            int end = obj.LastIndexOf('}');
            int last = end - 1;
            while (last > 0 && char.IsWhiteSpace(obj[last])) last--;
            string sep = obj[last] == '{' ? " " : ", ";
            return obj.Substring(0, last + 1) + sep + "\"" + key + "\": " + number + " " + obj.Substring(end);
        }

        private static string Format(float value)
        {
            float rounded = (float)Math.Round(value, 3);
            if (rounded == 0f) rounded = 0f;  // no "-0"
            return rounded.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string StringValue(string text, string key)
        {
            Match m = Regex.Match(text, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        // Index of the '}' that closes the object starting at open (strings are skipped).
        private static int ObjectEnd(string text, int open)
        {
            return Closing(text, open, '{', '}');
        }

        // Index of the ']' that closes the array starting at open.
        private static int ArrayEnd(string text, int open)
        {
            return Closing(text, open, '[', ']');
        }

        private static int Closing(string text, int open, char a, char b)
        {
            if (open < 0) return -1;
            int depth = 0;
            bool inString = false;
            for (int i = open; i < text.Length; i++)
            {
                char c = text[i];
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') inString = true;
                else if (c == a) depth++;
                else if (c == b && --depth == 0) return i;
            }
            return -1;
        }
    }
}
