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

        // Gates
        public float FirstGateY = 12f;
        public float GateSpacingEasy = 9.5f;
        public float GateSpacingHard = 7f;
        public float GapWidthEasy = 3.7f;
        public float GapWidthHard = 2.9f;
        public float GapTravelEasy = 2.2f;
        public float GapTravelHard = 2.6f;
        public float GatePeriodEasy = 3.4f;
        public float GatePeriodHard = 2.5f;
        public float GateHalfThickness = 0.2f;
        public float DifficultyDistance = 350f; // metres until gates reach the "Hard" values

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
