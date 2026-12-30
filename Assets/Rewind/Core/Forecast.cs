using System;

namespace Rewind.Core
{
    /// <summary>Looks ahead without changing anything: what happens if the finger stays off?</summary>
    public static class Forecast
    {
        const float Step = 1f / 60f;

        /// <summary>True if the orb gets past the obstacle, or is still unharmed after maxSeconds.</summary>
        public static bool Clears(SimConfig config, in Obstacle obstacle, OrbState from, double hazardTime,
                                  float rate, float radius, float maxSeconds = float.MaxValue) =>
            Advance(config, obstacle, ref from, ref hazardTime, ref rate, radius, maxSeconds);

        /// <summary>
        /// Like Clears, but also requires getting through every obstacle that follows so closely
        /// that there is no room to rewind in between.
        /// </summary>
        public static bool ClearsChain(RunSimulation sim, float rate, float radius)
        {
            const float roomToRewind = 5.5f;
            OrbState orb = sim.State;
            double hazardTime = sim.HazardTime;
            int index = orb.ObstaclesPassed;
            Obstacle obstacle = sim.Course.Get(index);
            for (int n = 0; n < ObstaclePattern.MaxSteps; n++)
            {
                if (!Advance(sim.Config, obstacle, ref orb, ref hazardTime, ref rate, radius, float.MaxValue)) return false;
                Obstacle next = sim.Course.Get(++index);
                if (next.Bottom - obstacle.Top >= roomToRewind) return true;
                obstacle = next;
            }
            return true;
        }

        static bool Advance(SimConfig config, in Obstacle obstacle, ref OrbState orb, ref double hazardTime,
                            ref float rate, float radius, float maxSeconds)
        {
            for (float t = 0f; orb.Y < obstacle.Top + radius && t < maxSeconds; t += Step)
            {
                rate = RewindController.MoveTowards(rate, 1f, config.ResumeRamp > 0f ? Step / config.ResumeRamp : 2f);
                float dt = MathF.Max(rate, 0f) * Step;
                orb.VelY = RewindController.MoveTowards(orb.VelY, config.CruiseSpeed, config.Acceleration * dt);
                orb.Y += orb.VelY * dt;
                hazardTime += Step;
                if (obstacle.Touches(config, config.RailX(orb.Y), orb.Y, radius, hazardTime)) return false;
            }
            return true;
        }

        /// <summary>
        /// Would the crossing that just ended at hazardTime have failed, had it come slightly
        /// earlier or later? If so it was threaded with almost no time to spare.
        /// </summary>
        public static bool WasTight(SimConfig config, in Obstacle obstacle, double hazardTime, float tolerance)
        {
            float radius = config.OrbRadius, length = 2f * (obstacle.Extent + radius);
            var start = new OrbState { Y = obstacle.Bottom - radius, VelY = config.CruiseSpeed };
            double entered = hazardTime - length / config.CruiseSpeed;
            return !Clears(config, obstacle, start, entered - tolerance, 1f, radius)
                || !Clears(config, obstacle, start, entered + tolerance, 1f, radius);
        }
    }
}
