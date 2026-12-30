using System;

namespace Rewind.Core
{
    [Flags]
    public enum RunEvents
    {
        None = 0,
        RewindStarted = 1,
        RewindEnded = 2,
        HistoryExhausted = 4,
        GatePassed = 8,
        GateUndone = 16,
        Died = 32
    }

    /// <summary>
    /// One run of the game, advanced in fixed ticks. Contains no presentation.
    /// Two clocks drive it: world time (State.Time) which the player can reverse,
    /// and hazard time, which keeps going.
    /// </summary>
    public sealed class RunSimulation
    {
        public const float TickDelta = 1f / 120f;

        readonly RewindController _rewind;
        OrbState _state;
        bool _phased; // resumed inside an already-cleared barrier: harmless until clear of it

        public RunSimulation(SimConfig config, uint seed)
        {
            Config = config;
            _rewind = new RewindController(config);
            Course = new GateCourse(config, seed);
            // Twice the nominal need: ramp-up ticks advance world time by less than a full tick.
            History = new TimeHistoryRecorder((int)(config.MaxHistory / TickDelta) * 2, config.MaxHistory);
            Reset(seed);
        }

        public SimConfig Config { get; }
        public GateCourse Course { get; }
        public TimeHistoryRecorder History { get; }
        public OrbState State => _state;
        public double HazardTime { get; private set; }
        public float Rate => _rewind.Rate;
        public bool IsRewinding => _rewind.IsRewinding;
        public bool IsPhased => _phased;
        public bool IsDead { get; private set; }
        /// <summary>Furthest point reached this run. This is the distance that counts.</summary>
        public float BestY { get; private set; }

        public void Reset(uint seed)
        {
            Course.Reset(seed);
            _rewind.Reset();
            _state = new OrbState { X = Config.RailX(0f), VelY = Config.LaunchSpeed };
            History.Reset(_state);
            HazardTime = 0;
            BestY = 0f;
            _phased = false;
            IsDead = false;
        }

        public RunEvents Tick(bool held)
        {
            if (IsDead) return RunEvents.None;

            var events = RunEvents.None;
            int passedBefore = _state.GatesPassed;
            bool wasRewinding = _rewind.IsRewinding;

            _rewind.Tick(held, History.Duration, wasRewinding && TouchesGate(), TickDelta);
            if (!wasRewinding && _rewind.IsRewinding) events |= RunEvents.RewindStarted;
            if (wasRewinding && !_rewind.IsRewinding) events |= RunEvents.RewindEnded;

            HazardTime += TickDelta * (_rewind.IsRewinding ? Config.HazardRateWhileRewinding : 1f);

            if (_rewind.IsRewinding)
            {
                if (!History.RewindBy(-_rewind.Rate * TickDelta, out _state))
                {
                    _rewind.HistoryExhausted();
                    _phased = TouchesGate();
                    events |= RunEvents.HistoryExhausted | RunEvents.RewindEnded;
                }
            }
            else
            {
                StepForward(_rewind.Rate * TickDelta);
                bool touching = TouchesGate();
                if (!touching) _phased = false;
                else if (!_phased)
                {
                    IsDead = true;
                    events |= RunEvents.Died;
                }
            }

            if (_state.GatesPassed > passedBefore) events |= RunEvents.GatePassed;
            if (_state.GatesPassed < passedBefore) events |= RunEvents.GateUndone;
            return events;
        }

        void StepForward(float dt)
        {
            if (dt <= 0f) return;
            _state.VelY = RewindController.MoveTowards(_state.VelY, Config.CruiseSpeed, Config.Acceleration * dt);
            float x = _state.X;
            _state.Y += _state.VelY * dt;
            _state.X = Config.RailX(_state.Y);
            _state.VelX = (_state.X - x) / dt;
            _state.Time += dt;

            Gate next = Course.Get(_state.GatesPassed);
            if (_state.Y > next.Y + next.HalfThickness + Config.OrbRadius) _state.GatesPassed++;

            if (_state.Y > BestY) BestY = _state.Y;
            History.Record(_state);
        }

        bool TouchesGate()
        {
            // Gates are far apart: only the next one and the one just cleared can be in reach.
            int next = _state.GatesPassed;
            if (Course.Get(next).Overlaps(_state.X, _state.Y, Config.OrbRadius, HazardTime)) return true;
            return next > 0 && Course.Get(next - 1).Overlaps(_state.X, _state.Y, Config.OrbRadius, HazardTime);
        }
    }
}
