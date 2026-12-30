using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>One obstacle pattern as an editable asset. Create more with Assets > Create > Rewind > Pattern.</summary>
    [CreateAssetMenu(menuName = "Rewind/Pattern")]
    public sealed class PatternAsset : ScriptableObject
    {
        public ObstaclePattern Pattern = new ObstaclePattern();

        void OnValidate()
        {
            string problem = Pattern.Problem();
            if (problem != null) Debug.LogWarning($"Pattern '{name}' will be skipped: {problem}.", this);
        }
    }
}
