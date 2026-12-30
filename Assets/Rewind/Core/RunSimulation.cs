using System;
using System.Collections.Generic;

namespace Rewind.Core
{
    [Flags]
    public enum RunEvents
    {
        None = 0,
        RewindStarted = 1,
        RewindEnded = 2,
        HistoryExhausted = 4,
        ObstaclePassed = 8,
        ObstacleUndone = 16,
        Died = 32,
        EnergyEmpty = 64,
        ShardCollected = 128,
        ShardUndone = 256,
        Perfect = 512,
        Clutch = 1024
    }

    /// <summary>
    /// One run of the game, advanced in fixed ticks. Contains no presentation.
    /// Two clocks drive it: world time (State.Time) which the player can reverse,
    /// and hazard time, which keeps going. Whatever is stored in OrbState (progress, points,
    /// shards) is undone by rewinding and has to be earned again, so nothing can be farmed.
    /// </summary>
    public sealed class RunSimulation
    {
        public const float TickDelta = 1f / 120f;

        readonly RewindController _rewind;
        OrbState _state;
        bool _phased;       // resumed inside an already-cleared barrier: harmless until clear of it
        int _streakStart;   // obstacles passed when the streak last broke
        int _clutchIndex;   // obstacle that was about to end the run when rewind was pressed

        public RunSimulation(SimConfig config, uint seed, IReadOnlyList<ObstaclePattern> patterns = null)
        {
            Config = config;
            _rewind = new RewindController(config);
            Course = new ObstacleCourse(config, seed, patterns);
            // Twice the nominal need: ramp-up ticks advance world time by less than a full tick.
            History = new TimeHistoryRecorder((int)(config.MaxHistory / TickDelta) * 2, config.MaxHistory);
            Reset(seed);
        }

        public SimConfig Config { get; }
        public ObstacleCourse Course { get; }
        public TimeHistoryRecorder History { get; }
        public OrbState State => _state;
        public double HazardTime { get; private set; }
        public float Rate => _rewind.Rate;
        public bool IsRewinding => _rewind.IsRewinding;
        public bool IsDead { get; private set; }
        /// <summary>Furthest point reached this run. This is the distance that counts.</summary>
        public float BestY { get; private set; }

        /// <summary>0..1. Spent by rewinding, refilled by moving forward. Not itself rewound.</summary>
        public float Energy { get; private set; }
        /// <summary>World seconds the player could go back right now.</summary>
        public float ReachableHistory => MathF.Min(History.Duration, Energy * Config.EnergySeconds * Config.RewindSpeed);

        /// <summary>Obstacles cleared in a row. Running the energy dry breaks it.</summary>
        public int Streak => Math.Max(0, _state.ObstaclesPassed - _streakStart);
        public int BestStreak { get; private set; }
        public int Multiplier => Config.MultiplierFor(Streak);
        public int Score => (int)BestY + _state.Points;
        /// <summary>Points granted by the most recent award.</summary>
        public int LastAward { get; private set; }

        public void Reset(uint seed)
        {
            Course.Reset(seed);
            _rewind.Reset();
            _state = new OrbState { X = Config.RailX(0f), VelY = Config.LaunchSpeed };
            History.Reset(_state);
            HazardTime = 0;
            BestY = 0f;
            Energy = 1f;
            BestStreak = 0;
            LastAward = 0;
            _streakStart = 0;
            _clutchIndex = -1;
            _phased = false;
            IsDead = false;
        }

        public bool IsShardTaken(int index) => (_state.ShardsTaken & ShardBit(index)) != 0;

        public RunEvents Tick(bool held)
        {
            if (IsDead) return RunEvents.None;

            var events = RunEvents.None;
            int passedBefore = _state.ObstaclesPassed, shardsBefore = _state.Shards;
            bool wasRewinding = _rewind.IsRewinding;

            bool canStart = History.Duration >= Config.MinHistoryToStart && Energy >= Config.MinEnergyToStart;
            _rewind.Tick(held, canStart, wasRewinding && !SafeToResume(), TickDelta);
            if (!wasRewinding && _rewind.IsRewinding)
            {
                events |= RunEvents.RewindStarted;
                Obstacle ahead = Course.Get(_state.ObstaclesPassed);
                if (!Forecast.Clears(Config, ahead, _state, HazardTime, 1f, Config.OrbRadius, Config.ClutchWindow))
                    _clutchIndex = _state.ObstaclesPassed;
            }
            if (wasRewinding && !_rewind.IsRewinding) events |= RunEvents.RewindEnded;

            HazardTime += TickDelta * (_rewind.IsRewinding ? Config.HazardRateWhileRewinding : 1f);

            if (_rewind.IsRewinding) events |= StepBackward();
            else events |= StepForward(_rewind.Rate * TickDelta);

            if (_state.ObstaclesPassed < passedBefore) events |= RunEvents.ObstacleUndone;
            if (_state.Shards < shardsBefore) events |= RunEvents.ShardUndone;
            return events;
        }

        RunEvents StepBackward()
        {
            var events = RunEvents.None;
            if (Energy > 0f)
            {
                Energy -= TickDelta / Config.EnergySeconds;
                if (Energy <= 0f)
                {
                    Energy = 0f;
                    _streakStart = _state.ObstaclesPassed;
                    _rewind.OutOfEnergy();
                    events |= RunEvents.EnergyEmpty;
                }
            }
            if (!History.RewindBy(-_rewind.Rate * TickDelta, out _state))
            {
                _rewind.HistoryExhausted();
                _phased = TouchesObstacle();
                events |= RunEvents.HistoryExhausted | RunEvents.RewindEnded;
            }
            return events;
        }

        RunEvents StepForward(float dt)
        {
            var events = RunEvents.None;
            if (dt > 0f)
            {
                Energy = MathF.Min(1f, Energy + dt / Config.EnergyRefill);
                _state.VelY = RewindController.MoveTowards(_state.VelY, Config.CruiseSpeed, Config.Acceleration * dt);
                float x = _state.X;
                _state.Y += _state.VelY * dt;
                _state.X = Config.RailX(_state.Y);
                _state.VelX = (_state.X - x) / dt;
                _state.Time += dt;
                if (_state.Y > BestY) BestY = _state.Y;
            }

            bool touching = TouchesObstacle();
            if (!touching) _phased = false;
            else if (!_phased)
            {
                IsDead = true;
                return RunEvents.Died;
            }

            events |= CollectShard();
            events |= PassObstacle();
            if (dt > 0f) History.Record(_state);
            return events;
        }

        RunEvents CollectShard()
        {
            int index = _state.ObstaclesPassed;
            Shard shard = Course.GetShard(index);
            if (shard.Value == 0 || IsShardTaken(index)) return RunEvents.None;
            float dx = _state.X - shard.X(Config, HazardTime), dy = _state.Y - shard.Y;
            if (dx * dx + dy * dy > Config.ShardRadius * Config.ShardRadius) return RunEvents.None;
            _state.ShardsTaken |= ShardBit(index);
            _state.Shards += shard.Value;
            Award(Config.ShardPoints * shard.Value);
            return RunEvents.ShardCollected;
        }

        RunEvents PassObstacle()
        {
            int index = _state.ObstaclesPassed;
            Obstacle obstacle = Course.Get(index);
            if (_state.Y <= obstacle.Top + Config.OrbRadius) return RunEvents.None;

            var events = RunEvents.ObstaclePassed;
            _state.ObstaclesPassed++;
            _state.ShardsTaken &= ~ShardBit(index + 32); // free the bit for its next owner
            BestStreak = Math.Max(BestStreak, Streak);

            int points = Config.PassPoints;
            if (Forecast.WasTight(Config, obstacle, HazardTime, Config.PerfectWindow))
            {
                points += Config.PerfectPoints;
                _state.Perfects++;
                events |= RunEvents.Perfect;
            }
            if (_clutchIndex == index)
            {
                points += Config.ClutchPoints;
                _state.Clutches++;
                events |= RunEvents.Clutch;
            }
            Award(points);
            return events;
        }

        void Award(int points)
        {
            LastAward = points * Multiplier;
            _state.Points += LastAward;
        }

        bool TouchesObstacle()
        {
            // Obstacles are far apart: only the next one and the one just cleared can be in reach.
            int next = _state.ObstaclesPassed;
            if (Course.Get(next).Touches(Config, _state.X, _state.Y, Config.OrbRadius, HazardTime)) return true;
            return next > 0 && Course.Get(next - 1).Touches(Config, _state.X, _state.Y, Config.OrbRadius, HazardTime);
        }

        bool SafeToResume() => !TouchesObstacle() && Forecast.Clears(Config, Course.Get(_state.ObstaclesPassed),
            _state, HazardTime, 0f, Config.OrbRadius, Config.ReleaseGrace);

        static ulong ShardBit(int index) => 1UL << (index & 63);
    }
}
