using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GoodEnoughRepairs.EditorTools
{
    /// <summary>
    /// What the prefab builder needs to know about Good Enough Repairs: the one
    /// place where the builder meets the game. The builder finds this class by its
    /// interface (IBuilderProject).
    /// </summary>
    public sealed class GameBuilderSetup : IBuilderProject
    {
        /// <summary>The prefab whose scene instance holds the bay anchors.</summary>
        public const string StationPrefabPath = "Assets/Prefabs/World/Station.prefab";

        public string ProjectNamespace { get { return "GoodEnoughRepairs"; } }

        public string ShotFolder { get { return "ger_shots"; } }

        public Type ColorNames { get { return typeof(BarColors); } }

        public string AnchorRootPrefab { get { return StationPrefabPath; } }

        public int MaxBays { get { return GameRules.DockingBays; } }

        /// <summary>balance.json and every JSON file in content/.</summary>
        public string[] DataFiles()
        {
            List<string> files = new List<string>();
            string balance = GameDataFile("balance.json");
            if (File.Exists(balance)) files.Add(balance);
            files.AddRange(FilesIn(GameDataFile("content"), "*.json", SearchOption.TopDirectoryOnly));
            return files.ToArray();
        }

        /// <summary>Every prefab under Assets/Prefabs and every script under Assets/Scripts/UX.</summary>
        public string[] ViewFiles()
        {
            List<string> files = new List<string>();
            files.AddRange(FilesIn(Path.Combine(Application.dataPath, "Prefabs"), "*.prefab", SearchOption.AllDirectories));
            files.AddRange(FilesIn(Path.Combine(Application.dataPath, "Scripts/UX"), "*.cs", SearchOption.AllDirectories));
            return files.ToArray();
        }

        public string CheckSampleDialog(string dialog)
        {
            return SampleSupport.CheckDialog(dialog);
        }

        public string CheckSampleValue(string name, int value)
        {
            return SampleSupport.CheckValue(name, value);
        }

        /// <summary>Loads balance.json and the content files for the samples and the text elements.</summary>
        public string BeginSamples()
        {
            BalanceData balance = LoadBalance();
            if (balance == null) return "balance.json could not be loaded";
            ContentData content = LoadContent();
            TextKeyView.SetShared(content);
            SampleSupport.Begin(balance, content);
            return null;
        }

        public void ClearTexts()
        {
            TextKeyView.SetShared(ContentData.Empty());
        }

        private static string GameDataFile(string relative)
        {
            return Path.Combine(Application.dataPath, "GameData/" + relative);
        }

        private static string[] FilesIn(string folder, string pattern, SearchOption option)
        {
            if (!Directory.Exists(folder)) return new string[0];
            string[] found = Directory.GetFiles(folder, pattern, option);
            Array.Sort(found, StringComparer.Ordinal);
            return found;
        }

        /// <summary>
        /// Reads Assets/GameData/balance.json as a plain file and parses it.
        /// Logs an error and returns null when it is missing or bad.
        /// </summary>
        public static BalanceData LoadBalance()
        {
            string path = GameDataFile("balance.json");
            if (!File.Exists(path))
            {
                Debug.LogError("[Builder] File not found: " + path);
                return null;
            }
            string error;
            BalanceData data = BalanceLoader.Parse(File.ReadAllText(path), out error);
            if (data == null) Debug.LogError("[Builder] balance.json is not usable: " + error);
            return data;
        }

        /// <summary>
        /// Reads the content JSON files from Assets/GameData/content as plain files
        /// and parses them. A missing or bad file is logged and left out (empty text).
        /// </summary>
        public static ContentData LoadContent()
        {
            string error;
            MechanicLinesFile lines = null;
            DayBriefsFile briefs = null;
            PartCatalogFile parts = null;
            UiTextFile ui = null;

            string p = GameDataFile("content/mechanic_lines.json");
            if (File.Exists(p))
            {
                lines = ContentLoader.ParseLines(File.ReadAllText(p), out error);
                if (lines == null) Debug.LogError("[Builder] mechanic_lines.json is not usable: " + error);
            }
            p = GameDataFile("content/day_briefs.json");
            if (File.Exists(p))
            {
                briefs = ContentLoader.ParseBriefs(File.ReadAllText(p), out error);
                if (briefs == null) Debug.LogError("[Builder] day_briefs.json is not usable: " + error);
            }
            p = GameDataFile("content/part_catalog.json");
            if (File.Exists(p))
            {
                parts = ContentLoader.ParseParts(File.ReadAllText(p), out error);
                if (parts == null) Debug.LogError("[Builder] part_catalog.json is not usable: " + error);
            }
            p = GameDataFile("content/ui_text.json");
            if (File.Exists(p))
            {
                ui = ContentLoader.ParseUiText(File.ReadAllText(p), out error);
                if (ui == null) Debug.LogError("[Builder] ui_text.json is not usable: " + error);
            }
            return new ContentData(lines, briefs, parts, null, ui);
        }
    }
}
