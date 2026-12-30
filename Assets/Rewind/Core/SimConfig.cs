using System;

namespace Rewind.Core
{
    /// <summary>
    /// Every number that affects gameplay. Edited through the GameConfig ScriptableObject.
    /// Distances are metres, times are seconds. The orb travels up the shaft (+Y).
    /// </summary>
    [Serializable]
    public class SimConfig
    {
        // Orb
        public float CruiseSpeed = 5f;
        public float LaunchSpeed = 1.5f;
        public float Acceleration = 5f;
        public float OrbRadius = 0.26f; // slightly smaller than the drawn orb, so grazes survive

        // The rail the orb rides: straight at first, then weaving
        public float WeaveAmplitude = 0.9f;
        public float WeaveLength = 19f;
        public float WeaveStart = 45f;
        public float WeaveFadeIn = 40f;

        // Rewind
        public float RewindSpeed = 1.7f;    // how fast the orb retraces its path
        public float RewindRamp = 0.10f;    // stop -> full rewind
        public float ResumeRamp = 0.16f;    // stop -> full speed forward
        public float MaxHistory = 4f;       // seconds of past that can be reclaimed
        public float MinHistoryToStart = 0.1f;

        // Clock rate of hazards while the player rewinds.
        //  1 = anchored: hazards ignore the rewind (the game's core idea)
        //  0 = frozen
        // -RewindSpeed = hazards reverse in lockstep. Then every retry replays identically.
        public float HazardRateWhileRewinding = 1f;

        // Rewind energy
        public float EnergySeconds = 2.3f;   // a full meter buys this much holding
        public float EnergyRefill = 5.5f;     // seconds of forward travel from empty to full
        public float MinEnergyToStart = 0.06f;

        // Course
        public float FirstObstacleY = 12f;
        public float ClearSpaceEasy = 9f;    // empty shaft between obstacles
        public float ClearSpaceHard = 7.6f;
        public float DifficultyDistance = 350f; // metres until obstacles are as hard as they get
        public float FullIntensityDistance = 900f; // metres until the toughest patterns are the norm
        public float PatternSpace = 1.15f;   // extra room between patterns
        public float SliderGapEasy = 3.7f;
        public float SliderGapHard = 3.1f;
        // Metres at which each ObstacleKind first appears, in enum order.
        public float[] UnlockAt = { 0f, 18f, 42f, 70f, 100f, 135f, 170f };

        // Shards and scoring
        public float ShardRadius = 0.45f;
        public int PassPoints = 5;
        public int PerfectPoints = 10;
        public int ClutchPoints = 15;
        public int ShardPoints = 5;           // per unit of shard value
        public float PerfectWindow = 0.06f;   // seconds from disaster that still count as perfect
        public float ReleaseGrace = 0.1f;     // a release is held back if it would mean a crash this soon
        public float ClutchWindow = 0.3f;     // rewinding this close to a crash is a clutch save
        public int MaxMultiplier = 10;

        /// <summary>3 in a row: 2x. 5 in a row: 3x. Then one more for every 3.</summary>
        public int MultiplierFor(int streak) =>
            streak < 3 ? 1 : streak < 5 ? 2 : Math.Min(MaxMultiplier, 3 + (streak - 5) / 3);

        public SimConfig Copy() => (SimConfig)MemberwiseClone();

        public float RailX(float y)
        {
            float t = (y - WeaveStart) / WeaveFadeIn;
            if (t <= 0f) return 0f;
            if (t > 1f) t = 1f;
            float fade = t * t * (3f - 2f * t);
            return WeaveAmplitude * fade * MathF.Sin(2f * MathF.PI * (y - WeaveStart) / WeaveLength);
        }
    }
}
