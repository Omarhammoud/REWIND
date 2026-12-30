namespace Rewind.Core
{
    /// <summary>Checks a pattern by playing it back to back at full difficulty with an expert bot.</summary>
    public static class PatternTrial
    {
        /// <summary>Null if the pattern can be beaten, otherwise what went wrong.</summary>
        public static string FindProblem(SimConfig basis, ObstaclePattern pattern, int runs = 6, int obstacles = 40)
        {
            SimConfig config = basis.Copy();
            config.UnlockAt = new float[ObstacleCourse.KindCount]; // everything known from the start
            config.DifficultyDistance = 1f;
            var alone = new[] { new ObstaclePattern { Name = pattern.Name, Intensity = pattern.Intensity, Steps = pattern.Steps } };
            for (uint seed = 1; seed <= runs; seed++)
            {
                var sim = new RunSimulation(config, seed, alone);
                var pilot = AutoPilot.Expert();
                for (int t = 0; !sim.IsDead && sim.State.ObstaclesPassed < obstacles; t++)
                {
                    if (t > 120 * 400) return $"the expert bot got stuck at a {Current(sim)} (run {seed})";
                    sim.Tick(pilot.Decide(sim));
                }
                if (sim.IsDead) return $"the expert bot crashed into a {Current(sim)} with {sim.Energy * 100:0}% energy (run {seed})";
            }
            return null;
        }

        static ObstacleKind Current(RunSimulation sim) => sim.Course.Get(sim.State.ObstaclesPassed).Kind;
    }
}
