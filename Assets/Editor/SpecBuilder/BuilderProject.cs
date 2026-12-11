using System;
using System.Collections.Generic;
using UnityEditor;

namespace GoodEnoughRepairs.EditorTools
{
    /// <summary>
    /// What the prefab builder needs to know about the project it builds for. The
    /// project gives one class that implements this (with a constructor without
    /// arguments); the builder finds it by this interface and knows nothing else
    /// about the game. A project without one gets the neutral defaults of
    /// BuilderProject.None.
    /// </summary>
    public interface IBuilderProject
    {
        /// <summary>Component types in this namespace (or below it) win over others with the same name.</summary>
        string ProjectNamespace { get; }

        /// <summary>Folder in the system temp folder where screenshots are saved.</summary>
        string ShotFolder { get; }

        /// <summary>A class whose public static Color fields are the color names specs may use, or null.</summary>
        Type ColorNames { get; }

        /// <summary>The prefab whose scene instance holds the anchors, or null when anchors are not used.</summary>
        string AnchorRootPrefab { get; }

        /// <summary>The highest bay number a spec may use; 0 means no limit.</summary>
        int MaxBays { get; }

        /// <summary>Data files a screenshot shows (absolute paths of existing files).</summary>
        string[] DataFiles();

        /// <summary>Prefabs and view scripts a screenshot shows (absolute paths of existing files).</summary>
        string[] ViewFiles();

        /// <summary>Why a spec's sample dialog text is not usable, or null when it is.</summary>
        string CheckSampleDialog(string dialog);

        /// <summary>Why a spec's sample value is not usable, or null when it is.</summary>
        string CheckSampleValue(string name, int value);

        /// <summary>
        /// Loads what samples and text elements show, before a screenshot. Returns
        /// why it failed, or null when it worked.
        /// </summary>
        string BeginSamples();

        /// <summary>Empties what text elements show (text elements then show their raw key).</summary>
        void ClearTexts();
    }

    /// <summary>Finds the project's IBuilderProject once per domain load.</summary>
    public static class BuilderProject
    {
        private static IBuilderProject current;

        /// <summary>The project's setup, or None when the project gives none.</summary>
        public static IBuilderProject Current
        {
            get
            {
                if (current == null) current = Find();
                return current;
            }
        }

        private static IBuilderProject Find()
        {
            List<Type> found = new List<Type>();
            foreach (Type t in TypeCache.GetTypesDerivedFrom<IBuilderProject>())
            {
                if (!t.IsAbstract && !t.IsInterface && t != typeof(NoProject)) found.Add(t);
            }
            if (found.Count == 0) return None;
            if (found.Count > 1)
            {
                found.Sort((a, b) => string.CompareOrdinal(a.FullName, b.FullName));
                throw new InvalidOperationException("More than one IBuilderProject in the project: " +
                    found[0].FullName + ", " + found[1].FullName + ". Keep one.");
            }
            return (IBuilderProject)Activator.CreateInstance(found[0]);
        }

        /// <summary>The neutral defaults: no namespace, no color names, no anchors, no limits, no data.</summary>
        public static readonly IBuilderProject None = new NoProject();

        private sealed class NoProject : IBuilderProject
        {
            public string ProjectNamespace { get { return ""; } }
            public string ShotFolder { get { return "spec_shots"; } }
            public Type ColorNames { get { return null; } }
            public string AnchorRootPrefab { get { return null; } }
            public int MaxBays { get { return 0; } }
            public string[] DataFiles() { return new string[0]; }
            public string[] ViewFiles() { return new string[0]; }
            public string CheckSampleDialog(string dialog) { return null; }
            public string CheckSampleValue(string name, int value) { return null; }
            public string BeginSamples() { return null; }
            public void ClearTexts() { }
        }
    }
}
