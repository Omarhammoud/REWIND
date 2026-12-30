using System.Collections.Generic;
using System.Linq;
using Rewind.Core;
using Rewind.Game;
using UnityEditor;
using UnityEngine;

namespace Rewind.EditorTools
{
    public static class PatternTools
    {
        public const string Folder = "Assets/Rewind/Patterns";

        /// <summary>Writes the built-in patterns as assets the first time, then never overwrites them.</summary>
        public static void CreateDefaults()
        {
            if (AssetDatabase.IsValidFolder(Folder)) return;
            AssetDatabase.CreateFolder("Assets/Rewind", "Patterns");
            foreach (ObstaclePattern pattern in PatternLibrary.CreateDefault())
            {
                var asset = ScriptableObject.CreateInstance<PatternAsset>();
                asset.Pattern = pattern;
                AssetDatabase.CreateAsset(asset, $"{Folder}/{pattern.Intensity} {pattern.Name}.asset");
            }
        }

        public static PatternAsset[] FindAll() =>
            AssetDatabase.FindAssets("t:PatternAsset", new[] { Folder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<PatternAsset>).ToArray();

        /// <summary>Has an expert bot play every pattern, then puts those that hold up into the game.</summary>
        [MenuItem("Rewind/Check Patterns and Add to Game")]
        public static void CheckAndRegister()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Rewind/Settings/GameConfig.asset");
            var good = new List<PatternAsset>();
            foreach (PatternAsset asset in FindAll())
            {
                string problem = asset.Pattern.Problem() ?? PatternTrial.FindProblem(config.Simulation, asset.Pattern);
                if (problem == null) good.Add(asset);
                else Debug.LogError($"Pattern '{asset.name}' was left out: {problem}.", asset);
            }
            config.Patterns = good.ToArray();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"{good.Count} patterns are in the game.");
        }
    }
}
