using NUnit.Framework;
using Rewind.Core;
using Rewind.EditorTools;
using Rewind.Game;
using UnityEditor;

namespace Rewind.Tests
{
    /// <summary>Covers the assets as they are now, including any pattern added or edited by hand.</summary>
    public class PatternAssetTests
    {
        [Test]
        public void Every_pattern_asset_is_in_the_game_and_beatable()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Rewind/Settings/GameConfig.asset");
            PatternAsset[] assets = PatternTools.FindAll();
            CollectionAssert.AreEquivalent(assets, config.Patterns, "run Rewind > Check Patterns and Add to Game");
            foreach (PatternAsset asset in assets)
            {
                Assert.IsNull(asset.Pattern.Problem(), asset.name);
                Assert.IsNull(PatternTrial.FindProblem(config.Simulation, asset.Pattern, 2, 20), asset.name);
            }
        }
    }
}
