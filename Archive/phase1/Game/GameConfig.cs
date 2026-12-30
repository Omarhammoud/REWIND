using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    [CreateAssetMenu(menuName = "Rewind/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        [Tooltip("All gameplay numbers.")]
        public SimConfig Simulation = new SimConfig();

        [Header("Flow")]
        [Tooltip("Taps are ignored this long after a crash so a panic press does not skip it.")]
        public float DeathLockout = 0.35f;
        [Tooltip("How long the 'rewind to the start' restart takes.")]
        public float RestartDuration = 0.45f;

        [Header("Camera")]
        public float ShaftHalfWidth = 4.6f;
        public float MinViewHalfHeight = 8f;
        [Range(0, 1)] public float OrbScreenHeight = 0.28f;
        public float TiltDegrees = 7f;
        public float FollowSharpness = 16f;
        public float CrashShake = 0.35f;

        [Header("Colours: time running forward")]
        public Color ForwardBottom = new Color(0.012f, 0.03f, 0.06f);
        public Color ForwardTop = new Color(0.02f, 0.10f, 0.15f);
        public Color ForwardOrb = new Color(0.55f, 1f, 0.92f);

        [Header("Colours: time running backward")]
        public Color RewindBottom = new Color(0.07f, 0.02f, 0.08f);
        public Color RewindTop = new Color(0.17f, 0.05f, 0.15f);
        public Color RewindOrb = new Color(1f, 0.78f, 0.35f);

        [Header("Colours: anchored hazards (identical in both)")]
        public Color Hazard = new Color(1f, 0.27f, 0.34f);
    }
}
