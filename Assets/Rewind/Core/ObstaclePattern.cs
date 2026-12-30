using System;

namespace Rewind.Core
{
    public enum StepSync
    {
        Free,  // unrelated timing
        Flow,  // opens in rhythm: one well-timed entry carries the orb through the whole chain
        Break  // shut for anyone who comes straight from the previous obstacle: rewind in between
    }

    public enum ShardRule { Random, None, OnPath, Drifting }

    [Serializable]
    public class PatternStep
    {
        public ObstacleKind Kind;
        public StepSync Sync;
        public float Space = 1f;   // empty shaft before this step, relative to the normal distance
        public float Harder;       // added to the current difficulty (0..1)
        public ShardRule Shard;
    }

    /// <summary>A short designed sequence of obstacles. Data only: the generator knows no pattern by name.</summary>
    [Serializable]
    public class ObstaclePattern
    {
        /// <summary>Closer together than this, obstacles must be linked with Flow.</summary>
        public const float TightSpace = 0.75f;
        public const int MaxSteps = 6;

        public string Name = "New pattern";
        public int Intensity = 1;     // 1 calm .. 5 brutal
        public float MinDistance;     // metres before it may appear
        public float Weight = 1f;
        public PatternStep[] Steps = { new PatternStep() };

        /// <summary>Null when the pattern follows the rules, otherwise what is wrong with it.</summary>
        public string Problem()
        {
            if (Steps == null || Steps.Length == 0) return "it has no steps";
            if (Steps.Length > MaxSteps) return $"it has more than {MaxSteps} steps";
            if (Intensity < 1 || Intensity > 5) return "Intensity must be 1 to 5";
            if (!(Weight > 0f)) return "Weight must be above 0";
            if (Steps[0].Sync != StepSync.Free) return "the first step has nothing to sync with, use Free";
            ObstacleKind chain = Steps[0].Kind;
            for (int i = 0; i < Steps.Length; i++)
            {
                PatternStep s = Steps[i];
                if (s.Space < 0.3f || s.Space > 3f) return $"step {i + 1}: Space must be 0.3 to 3";
                if (s.Space < TightSpace && (i == 0 || s.Sync != StepSync.Flow))
                    return $"step {i + 1}: Space under {TightSpace} needs Flow, or it may be impossible";
                if (s.Sync != StepSync.Flow) chain = s.Kind;
                else if (chain == ObstacleKind.Pulse && s.Kind != ObstacleKind.Pulse)
                    return $"step {i + 1}: a chain that starts with a Pulse can only continue with Pulses";
            }
            return null;
        }
    }

    public static class PatternLibrary
    {
        /// <summary>The built-in patterns. In Unity they become assets that can be edited or extended.</summary>
        public static ObstaclePattern[] CreateDefault() => new[]
        {
            // Calm: one idea at a time
            Make("Gate", 1, 0, Free(ObstacleKind.Slider)),
            Make("Stone", 1, 0, Free(ObstacleKind.Blinker)),
            Make("Beam", 1, 0, Free(ObstacleKind.Pulse)),
            Make("Press", 2, 0, Free(ObstacleKind.Crusher)),
            Make("Blade", 2, 0, Free(ObstacleKind.Rotor)),
            Make("Shears", 2, 0, Free(ObstacleKind.Alternator)),
            Make("Passage", 2, 0, Free(ObstacleKind.Corridor)),

            // Rhythm: find the one moment that opens them all
            Make("Double Gate", 2, 40, Free(ObstacleKind.Slider), Flow(ObstacleKind.Slider, 0.5f)),
            Make("Stepping Stones", 2, 60, Free(ObstacleKind.Blinker), Flow(ObstacleKind.Blinker, 0.45f), Flow(ObstacleKind.Blinker, 0.45f)),
            Make("Heartbeat", 2, 140, Free(ObstacleKind.Pulse), Flow(ObstacleKind.Pulse, 0.4f), Flow(ObstacleKind.Pulse, 0.4f)),
            Make("Zipper", 3, 150, Free(ObstacleKind.Slider), Flow(ObstacleKind.Slider, 0.4f), Flow(ObstacleKind.Slider, 0.4f)),
            Make("Scissor Lane", 3, 180, Free(ObstacleKind.Alternator), Flow(ObstacleKind.Alternator, 0.45f)),
            Make("Light Tunnel", 3, 200, Free(ObstacleKind.Corridor), Flow(ObstacleKind.Pulse, 0.45f, -0.5f)),

            // Rewind puzzles: the way in is the wrong moment for the way out
            Make("Second Thoughts", 3, 90, Free(ObstacleKind.Slider), Break(ObstacleKind.Slider)),
            Make("Trapdoor", 3, 120, Free(ObstacleKind.Crusher), Break(ObstacleKind.Blinker)),
            Make("Detour", 3, 130, Free(ObstacleKind.Blinker, 1.2f, ShardRule.Drifting), Break(ObstacleKind.Slider, 1.2f, ShardRule.Drifting)),
            Make("Windmills", 4, 260, Free(ObstacleKind.Rotor), Break(ObstacleKind.Rotor)),

            // Combinations
            Make("Gauntlet", 4, 300, Free(ObstacleKind.Crusher), Flow(ObstacleKind.Slider, 0.5f, -0.8f), Flow(ObstacleKind.Pulse, 0.4f, -0.4f)),
            Make("Airlock", 4, 340, Free(ObstacleKind.Blinker), Flow(ObstacleKind.Corridor, 0.5f), Flow(ObstacleKind.Blinker, 0.5f)),
            Make("Clockwork", 5, 450, Free(ObstacleKind.Rotor), Flow(ObstacleKind.Pulse, 0.5f), Break(ObstacleKind.Slider)),
            Make("Last Light", 5, 520, Free(ObstacleKind.Crusher), Break(ObstacleKind.Alternator), Break(ObstacleKind.Blinker)),
            Make("Vault", 5, 600, Free(ObstacleKind.Corridor), Break(ObstacleKind.Corridor), Flow(ObstacleKind.Slider, 0.5f)),
        };

        static ObstaclePattern Make(string name, int intensity, float from, params PatternStep[] steps) =>
            new ObstaclePattern { Name = name, Intensity = intensity, MinDistance = from, Steps = steps };
        static PatternStep Free(ObstacleKind kind, float space = 1f, ShardRule shard = ShardRule.Random) =>
            new PatternStep { Kind = kind, Space = space, Shard = shard };
        static PatternStep Flow(ObstacleKind kind, float space, float harder = 0f) =>
            new PatternStep { Kind = kind, Sync = StepSync.Flow, Space = space, Harder = harder, Shard = ShardRule.OnPath };
        static PatternStep Break(ObstacleKind kind, float space = 1.1f, ShardRule shard = ShardRule.Random) =>
            new PatternStep { Kind = kind, Sync = StepSync.Break, Space = space, Shard = shard };
    }
}
