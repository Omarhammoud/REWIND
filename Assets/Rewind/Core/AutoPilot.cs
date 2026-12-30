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
        readonly float _reactionError, _lookAhead;
        bool _held, _wanted;
        float _delay;

        public AutoPilot(float reactionError = 0f, int seed = 1, float lookAhead = 2.5f)
        {
            _reactionError = reactionError;
            _lookAhead = lookAhead;
            _random = new Random(seed);
        }

        /// <summary>Acts at the last sensible moment and never misjudges it.</summary>
        public static AutoPilot Expert() => new AutoPilot(lookAhead: 0.8f);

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
            Obstacle ahead = sim.Course.Get(sim.State.ObstaclesPassed);
            if (!_wanted && ahead.Bottom - sim.State.Y > _lookAhead) return false; // look first, then act
            return !Forecast.ClearsChain(sim, _wanted ? 0f : sim.Rate, sim.Config.OrbRadius + (_wanted ? 0.03f : 0.01f));
        }
    }
}
