using System;
using System.Collections.Generic;

namespace Rewind.Core
{
    /// <summary>
    /// Endless, seeded sequence of obstacles and shards, assembled from patterns. The same seed
    /// and library give the same course. Three parts: ChoosePattern paces the run, PlaceStep puts
    /// down one obstacle and links its timing to the chain before it, Create holds the recipes.
    /// </summary>
    public sealed class ObstacleCourse
    {
        public const int KindCount = 7;
        const int Window = 32;  // power of two; far more than a full rewind can span
        const int Samples = 32; // moments per cycle tested when linking obstacles
        const int MinSharedMoments = 5; // a chain must stay open for at least this many of them
        const float RunUp = 1f; // metres below an obstacle where a crossing is judged from

        // Pressure rises over three patterns, then the player gets to breathe.
        static readonly float[] Wave = { 0f, 0.6f, 1.2f, -1.4f };

        readonly Obstacle[] _obstacles = new Obstacle[Window];
        readonly Shard[] _shards = new Shard[Window];
        readonly int[] _sources = new int[Window];
        readonly StepSync[] _syncs = new StepSync[Window];
        readonly ObstaclePattern[] _patterns;
        readonly float[] _weights;
        readonly SimConfig _config;

        readonly bool[] _chainOpen = new bool[Samples];
        readonly bool[] _nextOpen = new bool[Samples];
        Obstacle _chainFirst;

        uint _rng;
        int _generated, _introduced;
        int _pattern, _step, _patternCount; // _pattern is -1 while introducing a kind on its own
        int _last, _secondLast;

        public ObstacleCourse(SimConfig config, uint seed, IReadOnlyList<ObstaclePattern> patterns = null)
        {
            _config = config;
            patterns ??= PatternLibrary.CreateDefault();
            _patterns = new ObstaclePattern[patterns.Count];
            for (int i = 0; i < _patterns.Length; i++)
            {
                string problem = patterns[i].Problem();
                if (problem != null) throw new ArgumentException($"Pattern '{patterns[i].Name}': {problem}");
                _patterns[i] = patterns[i];
            }
            _weights = new float[_patterns.Length];
            Reset(seed);
        }

        public int FirstAvailable => Math.Max(0, _generated - Window);

        public void Reset(uint seed)
        {
            _rng = seed * 2654435769u ^ 0x9E3779B9u;
            if (_rng == 0) _rng = 1;
            _generated = 0;
            _introduced = 1; // bit per kind already shown; the slider opens every run
            _pattern = _last = _secondLast = -1;
            _step = _patternCount = 0;
        }

        public Obstacle Get(int index)
        {
            Prepare(index);
            return _obstacles[index & (Window - 1)];
        }

        /// <summary>The shard on the way to obstacle <paramref name="index"/>. Value 0 means none.</summary>
        public Shard GetShard(int index)
        {
            Prepare(index);
            return _shards[index & (Window - 1)];
        }

        /// <summary>The pattern an obstacle came from, or null for a first meeting with a new kind.</summary>
        public ObstaclePattern GetPattern(int index)
        {
            Prepare(index);
            int source = _sources[index & (Window - 1)];
            return source < 0 ? null : _patterns[source];
        }

        /// <summary>How an obstacle's timing relates to the one before it.</summary>
        public StepSync GetSync(int index)
        {
            Prepare(index);
            return _syncs[index & (Window - 1)];
        }

        void Prepare(int index)
        {
            while (_generated <= index) Generate();
            if (index < FirstAvailable) throw new ArgumentOutOfRangeException(nameof(index), "Already recycled");
        }

        void Generate()
        {
            if (_generated == 0) { PlaceOpening(); return; }
            float distance = _obstacles[(_generated - 1) & (Window - 1)].Top;

            if (_pattern >= 0 && _step < _patterns[_pattern].Steps.Length)
            {
                PatternStep step = _patterns[_pattern].Steps[_step];
                PlaceStep(step.Kind, step.Sync, step.Space, step.Harder, step.Shard, distance);
                _step++;
                return;
            }

            // Between patterns. A kind the player has not met yet always comes alone and gentler.
            for (int k = 0; k < KindCount; k++)
            {
                if (distance < _config.UnlockAt[k] || (_introduced & (1 << k)) != 0) continue;
                _introduced |= 1 << k;
                _pattern = -1;
                PlaceStep((ObstacleKind)k, StepSync.Free, 1.1f, -0.5f * Difficulty(distance), ShardRule.Random, distance);
                return;
            }

            int chosen = ChoosePattern(distance);
            if (chosen < 0)
            {
                _pattern = -1; // the library offers nothing yet
                PlaceStep(AnyIntroducedKind(), StepSync.Free, 1f, 0f, ShardRule.Random, distance);
                return;
            }
            _secondLast = _last;
            _last = _pattern = chosen;
            _patternCount++;
            _step = 0;
            PatternStep first = _patterns[chosen].Steps[0];
            PlaceStep(first.Kind, StepSync.Free, first.Space * _config.PatternSpace, first.Harder, first.Shard, distance);
            _step = 1;
        }

        /// <summary>Intensity the pacing asks for at a distance, before the wave is added.</summary>
        public float BaseIntensity(float distance) =>
            1.3f + 2.9f * MathF.Sqrt(Math.Clamp(distance / _config.FullIntensityDistance, 0f, 1f));

        int ChoosePattern(float distance)
        {
            float target = BaseIntensity(distance) + Wave[_patternCount % Wave.Length], total = 0f;
            for (int pass = 0; pass < 2 && total <= 0f; pass++) // the second pass permits repeats
            for (int i = 0; i < _patterns.Length; i++)
            {
                ObstaclePattern p = _patterns[i];
                bool usable = distance >= p.MinDistance && (pass == 1 || (i != _last && i != _secondLast));
                foreach (PatternStep s in p.Steps) usable &= (_introduced & (1 << (int)s.Kind)) != 0;
                _weights[i] = usable ? p.Weight * MathF.Exp(-1.5f * MathF.Abs(p.Intensity - target)) : 0f;
                total += _weights[i];
            }
            if (total <= 0f) return -1;
            float roll = Next() * total;
            int chosen = -1;
            for (int i = 0; i < _patterns.Length; i++)
            {
                if (_weights[i] <= 0f) continue;
                chosen = i;
                roll -= _weights[i];
                if (roll < 0f) break;
            }
            return chosen;
        }

        ObstacleKind AnyIntroducedKind()
        {
            int count = 0;
            for (int k = 0; k < KindCount; k++) count += (_introduced >> k) & 1;
            int pick = (int)(Next() * count);
            for (int k = 0; k < KindCount; k++)
                if (((_introduced >> k) & 1) != 0 && pick-- == 0) return (ObstacleKind)k;
            return ObstacleKind.Slider;
        }

        void PlaceOpening()
        {
            Obstacle first = Create(ObstacleKind.Slider, 0f);
            first.Y = _config.FirstObstacleY;
            // Shut for anyone who never touches the screen: it teaches the rule.
            first.Phase = Fraction(0.25f - UntouchedArrivalTime(first.Y) / first.Period);
            Store(first, default, StepSync.Free);
        }

        void PlaceStep(ObstacleKind kind, StepSync sync, float space, float harder, ShardRule shard, float after)
        {
            float difficulty = Difficulty(after);
            float normal = Lerp(_config.ClearSpaceEasy, _config.ClearSpaceHard, difficulty);
            Obstacle o = Create(kind, Math.Clamp(difficulty + harder, 0f, 1f));
            float clear = normal * space;
            o.Y = after + clear + o.Extent;

            if (sync == StepSync.Flow && !Link(ref o, true))
            {
                // No rhythm fits. Give it full room so it stands on its own instead.
                clear = MathF.Max(clear, normal);
                o.Y = after + clear + o.Extent;
                sync = StepSync.Free;
            }
            if (sync == StepSync.Break) Link(ref o, false);
            if (sync != StepSync.Flow && NextStepIsLinked()) StartChain(o);
            Store(o, CreateShard(shard, after + clear * 0.5f), sync);
        }

        void Store(in Obstacle o, in Shard shard, StepSync sync)
        {
            int slot = _generated & (Window - 1);
            _obstacles[slot] = o;
            _shards[slot] = shard;
            _sources[slot] = _pattern;
            _syncs[slot] = sync;
            _generated++;
        }

        // ---- Timing links -------------------------------------------------------------------
        // _chainOpen[k] says whether an orb reaching the chain's first obstacle k/Samples into its
        // cycle gets through everything placed since. A new obstacle's cycle is made to fit a whole
        // number of times into the first one's, so the answer holds for the entire run.

        /// <summary>Called while a step is being placed: _step still points at it.</summary>
        bool NextStepIsLinked()
        {
            if (_pattern < 0) return false;
            PatternStep[] steps = _patterns[_pattern].Steps;
            return _step + 1 < steps.Length && steps[_step + 1].Sync != StepSync.Free;
        }

        void StartChain(in Obstacle first)
        {
            _chainFirst = first;
            FillOpenMoments(first, _chainOpen);
        }

        bool Link(ref Obstacle o, bool flow)
        {
            int repeats = Math.Max(1, (int)MathF.Round(_chainFirst.Period / o.Period));
            o.Period = _chainFirst.Period / repeats;
            o.Phase = 0f;
            FillOpenMoments(o, _nextOpen);

            int best = 0, bestShared = flow ? -1 : int.MaxValue, offset = (int)(Next() * Samples);
            for (int n = 0; n < Samples; n++)
            {
                int j = (n + offset) % Samples, shared = 0;
                for (int k = 0; k < Samples; k++)
                    if (_chainOpen[k] && _nextOpen[(k * repeats + j) % Samples]) shared++;
                if (flow ? shared > bestShared : shared < bestShared) { best = j; bestShared = shared; }
            }
            if (flow && bestShared < MinSharedMoments) return false;

            float travel = (o.Bottom - _chainFirst.Bottom) / _config.CruiseSpeed;
            o.Phase = Fraction(best / (float)Samples + _chainFirst.Phase * repeats - travel / o.Period);
            if (flow)
                for (int k = 0; k < Samples; k++) _chainOpen[k] &= _nextOpen[(k * repeats + best) % Samples];
            return true;
        }

        void FillOpenMoments(in Obstacle o, bool[] open)
        {
            var start = new OrbState { Y = o.Bottom - RunUp, VelY = _config.CruiseSpeed };
            for (int k = 0; k < Samples; k++)
                open[k] = Forecast.Clears(_config, o, start, (k / (float)Samples - o.Phase) * o.Period, 1f, _config.OrbRadius);
        }

        // ---- Recipes ------------------------------------------------------------------------

        /// <summary>d runs from 0 (first meeting) to 1 (as hard as it gets).</summary>
        Obstacle Create(ObstacleKind kind, float d)
        {
            var c = _config;
            var o = new Obstacle { Kind = kind, Phase = Next(), Side = Next() < 0.5f ? -1 : 1 };
            float vary = 0.92f + 0.16f * Next();
            switch (kind)
            {
                case ObstacleKind.Slider:
                    o.Extent = 0.2f;
                    o.Size = Lerp(c.SliderGapEasy, c.SliderGapHard, d);
                    o.Travel = Lerp(2.2f, 2.6f, d);
                    o.Period = Lerp(3.4f, 2.5f, d) * vary;
                    break;
                case ObstacleKind.Blinker:
                    o.Extent = 0.24f;
                    o.Duty = Lerp(0.48f, 0.6f, d);
                    o.Period = Lerp(3.2f, 2.5f, d) * vary;
                    break;
                case ObstacleKind.Crusher:
                    o.Extent = 1f;
                    o.Size = Lerp(3.8f, 3.2f, d);
                    o.Period = Lerp(3.3f, 2.5f, d) * vary;
                    break;
                case ObstacleKind.Rotor:
                    o.Extent = Lerp(1.9f, 1.98f, d);
                    o.Size = o.Extent - 0.16f;
                    o.Travel = 1.5f;
                    o.Period = Lerp(3.2f, 2.9f, d) * vary;
                    break;
                case ObstacleKind.Alternator:
                    o.Extent = 1.3f;
                    o.Travel = Lerp(1.9f, 1.5f, d);
                    o.Period = Lerp(3.2f, 2.3f, d) * vary;
                    break;
                case ObstacleKind.Pulse:
                    o.Extent = 0.08f;
                    o.Duty = Lerp(0.4f, 0.55f, d);
                    o.Period = Lerp(1.7f, 1.35f, d) * vary;
                    break;
                case ObstacleKind.Corridor:
                    o.Extent = 2.4f;
                    o.Size = Lerp(2.4f, 2f, d);
                    o.Period = Lerp(2.9f, 2.2f, d) * vary;
                    break;
            }
            return o;
        }

        Shard CreateShard(ShardRule rule, float y)
        {
            float roll = Next(), phase = Next();
            if (rule == ShardRule.Random)
                rule = roll < 0.3f ? ShardRule.None : roll < 0.55f ? ShardRule.OnPath : ShardRule.Drifting;
            if (rule == ShardRule.None) return default;
            if (rule == ShardRule.OnPath) return new Shard { Value = 1, Y = y };
            return new Shard { Value = 3, Y = y, Drift = 1.9f, Period = 2.6f, Phase = phase };
        }

        float Difficulty(float distance) => Math.Clamp(distance / _config.DifficultyDistance, 0f, 1f);

        float UntouchedArrivalTime(float y)
        {
            float t = 0f, pos = 0f, v = _config.LaunchSpeed;
            const float dt = 1f / 240f;
            while (pos < y)
            {
                v = RewindController.MoveTowards(v, _config.CruiseSpeed, _config.Acceleration * dt);
                pos += v * dt;
                t += dt;
            }
            return t;
        }

        float Next()
        {
            _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
            return (_rng & 0xFFFFFF) / (float)0x1000000;
        }

        static float Fraction(float x) => x - MathF.Floor(x);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
