using System;

namespace Rewind.Core
{
    /// <summary>
    /// Plays with the same single input a person has. Used to prove courses are beatable and to
    /// estimate difficulty: ReactionError makes it act up to that many seconds late.
    /// </summary>
    public sealed class AutoPilot
    {
        readonly Random _random;
        readonly float _reactionError;
        bool _held, _wanted;
        float _delay;

        public AutoPilot(float reactionError = 0f, int seed = 1)
        {
            _reactionError = reactionError;
            _random = new Random(seed);
        }

        public bool Decide(RunSimulation sim)
        {
            bool want = Wants(sim);
            if (want != _wanted)
            {
                _wanted = want;
                _delay = (float)_random.NextDouble() * _reactionError;
            }
            _delay -= RunSimulation.TickDelta;
            if (_delay <= 0f) _held = _wanted;
            return _held;
        }

        bool Wants(RunSimulation sim)
        {
            Gate gate = sim.Course.Get(sim.State.GatesPassed);
            float distance = gate.Y - sim.State.Y;
            if (!_wanted && distance > 2.5f) return false; // look first, then act
            return !ClearsGate(sim, gate, _wanted ? 0f : sim.Rate, _wanted ? 0.03f : 0f);
        }

        /// <summary>Would the orb clear this gate if the player did nothing from now on?</summary>
        static bool ClearsGate(RunSimulation sim, in Gate gate, float rate, float margin)
        {
            const float dt = 1f / 60f;
            SimConfig c = sim.Config;
            float y = sim.State.Y, v = sim.State.VelY;
            double hazard = sim.HazardTime;
            float radius = c.OrbRadius + margin;
            while (y < gate.Y + gate.HalfThickness + radius)
            {
                rate = RewindController.MoveTowards(rate, 1f, dt / c.ResumeRamp);
                float step = Math.Max(rate, 0f) * dt;
                v = RewindController.MoveTowards(v, c.CruiseSpeed, c.Acceleration * step);
                y += v * step;
                hazard += dt;
                if (gate.Overlaps(c.RailX(y), y, radius, hazard)) return false;
            }
            return true;
        }
    }
}
