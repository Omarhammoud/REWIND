using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    [CreateAssetMenu(menuName = "Rewind/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        [Tooltip("All gameplay numbers.")]
        public SimConfig Simulation = new SimConfig();

        [Tooltip("Obstacle patterns the course is built from. Filled by the menu Rewind > Check Patterns.")]
        public PatternAsset[] Patterns = new PatternAsset[0];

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
        [Tooltip("Camera lean per metre/second of sideways speed.")]
        public float RollDegrees = 0.9f;

        [Header("Worlds")]
        [Tooltip("How far each backdrop colour of a world lasts, in metres.")]
        public float ZoneLength = 200f;
        [Tooltip("The first is the default. World cosmetics pick one by their Style number.")]
        public Theme[] Themes =
        {
            new Theme
            {
                Name = "Abyss", ForwardOrb = new Color(0.55f, 1f, 0.92f), RewindOrb = new Color(1f, 0.78f, 0.35f),
                Rewind = new Zone(0.07f, 0.02f, 0.08f, 0.17f, 0.05f, 0.15f),
                Zones = new[]
                {
                    new Zone(0.012f, 0.035f, 0.065f, 0.02f, 0.13f, 0.18f), new Zone(0.02f, 0.03f, 0.09f, 0.05f, 0.10f, 0.27f),
                    new Zone(0.01f, 0.045f, 0.045f, 0.03f, 0.17f, 0.12f), new Zone(0.035f, 0.04f, 0.055f, 0.12f, 0.15f, 0.20f)
                }
            },
            new Theme
            {
                Name = "Aurora", ForwardOrb = new Color(0.68f, 1f, 0.55f), RewindOrb = new Color(1f, 0.88f, 0.4f),
                Rewind = new Zone(0.06f, 0.045f, 0.015f, 0.16f, 0.11f, 0.03f),
                Zones = new[]
                {
                    new Zone(0.01f, 0.04f, 0.03f, 0.03f, 0.20f, 0.13f), new Zone(0.01f, 0.03f, 0.06f, 0.03f, 0.14f, 0.22f),
                    new Zone(0.02f, 0.045f, 0.015f, 0.10f, 0.19f, 0.05f)
                }
            },
            new Theme
            {
                Name = "Mono", ForwardOrb = new Color(0.92f, 0.95f, 1f), RewindOrb = new Color(1f, 0.82f, 0.55f),
                Rewind = new Zone(0.05f, 0.04f, 0.03f, 0.14f, 0.11f, 0.08f),
                Zones = new[]
                {
                    new Zone(0.02f, 0.02f, 0.025f, 0.09f, 0.095f, 0.11f), new Zone(0.03f, 0.03f, 0.035f, 0.14f, 0.145f, 0.16f)
                }
            },
            new Theme
            {
                Name = "Sundown", ForwardOrb = new Color(1f, 0.87f, 0.62f), RewindOrb = new Color(0.5f, 0.86f, 1f),
                Rewind = new Zone(0.01f, 0.03f, 0.08f, 0.03f, 0.12f, 0.24f),
                Zones = new[]
                {
                    new Zone(0.03f, 0.025f, 0.07f, 0.20f, 0.11f, 0.08f), new Zone(0.02f, 0.03f, 0.08f, 0.10f, 0.12f, 0.22f),
                    new Zone(0.05f, 0.03f, 0.03f, 0.24f, 0.16f, 0.07f)
                }
            }
        };

        [Header("Cosmetics (looks only, bought with shards)")]
        public Cosmetic[] Cosmetics =
        {
            new Cosmetic(CosmeticSlot.Orb, "orb.diamond", "DIAMOND", 0, 0),
            new Cosmetic(CosmeticSlot.Orb, "orb.pearl", "PEARL", 60, 1),
            new Cosmetic(CosmeticSlot.Orb, "orb.halo", "HALO", 120, 2),
            new Cosmetic(CosmeticSlot.Orb, "orb.star", "STAR", 180, 3),
            new Cosmetic(CosmeticSlot.Orb, "orb.chrono", "CHRONO", 300, 4),
            new Cosmetic(CosmeticSlot.Trail, "trail.ribbon", "RIBBON", 0, 0),
            new Cosmetic(CosmeticSlot.Trail, "trail.dashes", "DASHES", 60, 1),
            new Cosmetic(CosmeticSlot.Trail, "trail.dots", "DOTS", 120, 2),
            new Cosmetic(CosmeticSlot.Trail, "trail.helix", "HELIX", 240, 3),
            new Cosmetic(CosmeticSlot.Sparks, "sparks.embers", "EMBERS", 0, 0),
            new Cosmetic(CosmeticSlot.Sparks, "sparks.none", "NONE", 0, 3),
            new Cosmetic(CosmeticSlot.Sparks, "sparks.bubbles", "BUBBLES", 100, 1),
            new Cosmetic(CosmeticSlot.Sparks, "sparks.rays", "RAYS", 160, 2),
            new Cosmetic(CosmeticSlot.World, "world.abyss", "ABYSS", 0, 0),
            new Cosmetic(CosmeticSlot.World, "world.aurora", "AURORA", 150, 1),
            new Cosmetic(CosmeticSlot.World, "world.mono", "MONO", 200, 2),
            new Cosmetic(CosmeticSlot.World, "world.sundown", "SUNDOWN", 300, 3),
        };

        [Header("Colours: anchored hazards (identical in both)")]
        public Color Hazard = new Color(1f, 0.27f, 0.34f);
        public Color Shard = new Color(0.72f, 0.6f, 1f);
    }
}
