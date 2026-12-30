using System;

namespace Rewind.Core
{
    /// <summary>A barrier across the shaft with one opening that slides from side to side.</summary>
    public struct Gate
    {
        public float Y, HalfThickness, GapWidth, Travel, Period, Phase;

        public float GapX(double hazardTime) =>
            Travel * (float)Math.Sin(2.0 * Math.PI * hazardTime / Period + Phase);

        public bool Overlaps(float x, float y, float radius, double hazardTime)
        {
            float dy = MathF.Max(MathF.Abs(y - Y) - HalfThickness, 0f);
            if (dy >= radius) return false;
            float insideGap = GapWidth * 0.5f - MathF.Abs(x - GapX(hazardTime)); // distance to nearest edge
            if (insideGap <= 0f) return true;
            return insideGap * insideGap + dy * dy < radius * radius;
        }
    }

    /// <summary>Endless, seeded sequence of gates. The same seed always gives the same course.</summary>
    public sealed class GateCourse
    {
        const int Window = 32; // power of two; far more than a full rewind can span
        readonly Gate[] _ring = new Gate[Window];
        readonly SimConfig _config;
        uint _rng;
        int _generated;

        public GateCourse(SimConfig config, uint seed)
        {
            _config = config;
            Reset(seed);
        }

        public int FirstAvailable => Math.Max(0, _generated - Window);

        public void Reset(uint seed)
        {
            _rng = seed * 2654435769u ^ 0x9E3779B9u;
            if (_rng == 0) _rng = 1;
            _generated = 0;
        }

        public Gate Get(int index)
        {
            while (_generated <= index) Generate();
            if (index < FirstAvailable) throw new ArgumentOutOfRangeException(nameof(index), "Gate already recycled");
            return _ring[index & (Window - 1)];
        }

        void Generate()
        {
            var c = _config;
            float y = c.FirstGateY;
            if (_generated > 0)
            {
                float prevY = _ring[(_generated - 1) & (Window - 1)].Y;
                y = prevY + Lerp(c.GateSpacingEasy, c.GateSpacingHard, Difficulty(prevY));
            }
            float d = Difficulty(y);
            var gate = new Gate
            {
                Y = y,
                HalfThickness = c.GateHalfThickness,
                GapWidth = Lerp(c.GapWidthEasy, c.GapWidthHard, d),
                Travel = Lerp(c.GapTravelEasy, c.GapTravelHard, d),
                Period = Lerp(c.GatePeriodEasy, c.GatePeriodHard, d) * (0.9f + 0.2f * Next()),
                Phase = 2f * MathF.PI * Next()
            };
            // The first gate is shut for anyone who never touches the screen: it teaches the rule.
            if (_generated == 0)
                gate.Phase = 0.5f * MathF.PI - 2f * MathF.PI * UntouchedArrivalTime(y) / gate.Period;
            _ring[_generated & (Window - 1)] = gate;
            _generated++;
        }

        float Difficulty(float y) => Math.Clamp(y / _config.DifficultyDistance, 0f, 1f);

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

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
