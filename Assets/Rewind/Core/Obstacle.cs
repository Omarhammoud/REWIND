using System;

namespace Rewind.Core
{
    public enum ObstacleKind
    {
        Slider,     // a full barrier whose opening slides from side to side
        Blinker,    // a platform that vanishes and returns
        Crusher,    // tall walls that close in from both sides
        Rotor,      // a spinning blade
        Alternator, // two bars from opposite sides, opening one after the other
        Pulse,      // a beam that fires on a quick beat
        Corridor    // fixed narrow passage with a snapping door inside
    }

    /// <summary>One solid (or merely announced) piece of an obstacle at a moment in time.</summary>
    public struct HazardBox
    {
        public float X, Y, HalfWidth, HalfHeight, Angle;
        public bool Solid;     // false: cannot be hit, shown as a warning
        public float Warning;  // 0..1, how close a non-solid piece is to becoming solid
        public int LitEnd;     // which end is a leading edge: -1, +1, 0 for none, 2 for both
        public bool Fixed;     // never moves

        public bool Touches(float x, float y, float radius)
        {
            if (!Solid) return false;
            float dx = x - X, dy = y - Y;
            if (Angle != 0f)
            {
                float cos = MathF.Cos(Angle), sin = MathF.Sin(Angle), rx = dx * cos + dy * sin;
                dy = dy * cos - dx * sin;
                dx = rx;
            }
            dx = MathF.Max(MathF.Abs(dx) - HalfWidth, 0f);
            dy = MathF.Max(MathF.Abs(dy) - HalfHeight, 0f);
            return dx * dx + dy * dy < radius * radius;
        }
    }

    /// <summary>
    /// An obstacle is a pure function from hazard time to boxes. Collision and drawing both use
    /// GetBoxes, so the picture and the rules cannot disagree. A new kind needs a case here and
    /// a recipe in ObstacleCourse.
    /// </summary>
    public struct Obstacle
    {
        public const int MaxBoxes = 12;
        const float Wall = 5.6f; // just outside the visible shaft

        public ObstacleKind Kind;
        public float Y;
        public float Extent;  // half of the height it occupies
        public float Period;
        public float Phase;   // 0..1
        public float Size;    // opening width, or arm length for a rotor
        public float Travel;  // how far moving parts swing
        public float Duty;    // share of the cycle that is dangerous
        public int Side;      // -1 or +1

        public float Bottom => Y - Extent;
        public float Top => Y + Extent;

        float Cycle(double time)
        {
            double c = time / Period + Phase;
            return (float)(c - Math.Floor(c));
        }

        static float Wave(float cycle) => MathF.Sin(2f * MathF.PI * cycle);

        public int GetBoxes(SimConfig config, double time, Span<HazardBox> boxes)
        {
            float cycle = Cycle(time), rail = config.RailX(Y);
            int n = 0;
            switch (Kind)
            {
                case ObstacleKind.Slider:
                {
                    float gap = Travel * Wave(cycle);
                    n = Leaves(boxes, n, Y, Extent, -Wall, gap - Size * 0.5f, gap + Size * 0.5f, Wall);
                    break;
                }
                case ObstacleKind.Blinker:
                case ObstacleKind.Pulse:
                {
                    bool solid = cycle < Duty;
                    const float notice = 0.6f;
                    float untilSolid = (1f - cycle) * Period;
                    boxes[n++] = new HazardBox
                    {
                        Y = Y, HalfWidth = Wall, HalfHeight = Extent, Solid = solid,
                        Warning = solid ? 1f : MathF.Max(0f, 1f - untilSolid / notice)
                    };
                    break;
                }
                case ObstacleKind.Crusher:
                {
                    float half = Size * 0.5f * Math.Clamp(0.35f + 0.85f * Wave(cycle), 0f, 1f);
                    n = Leaves(boxes, n, Y, Extent, -Wall, rail - half, rail + half, Wall);
                    break;
                }
                case ObstacleKind.Rotor:
                    boxes[n++] = new HazardBox
                    {
                        X = rail + Side * Travel, Y = Y, HalfWidth = Size, HalfHeight = 0.16f,
                        Angle = Side * MathF.PI * cycle, Solid = true, Warning = 1f, LitEnd = 2
                    };
                    break;
                case ObstacleKind.Alternator:
                {
                    // The upper bar runs late by exactly the time the orb needs to get there.
                    float step = Extent - 0.18f, late = 2f * step / config.CruiseSpeed / Period;
                    Bar(boxes, ref n, Y - step, 0.18f, -Wall, rail + Travel * Wave(cycle), 1);
                    Bar(boxes, ref n, Y + step, 0.18f, rail - Travel * Wave(cycle - late), Wall, -1);
                    break;
                }
                case ObstacleKind.Corridor:
                {
                    const int steps = 4;
                    float half = Size * 0.5f, stepHalf = Extent / steps;
                    for (int i = 0; i < steps; i++)
                    {
                        float y = Bottom + stepHalf * (2 * i + 1), x = config.RailX(y);
                        Bar(boxes, ref n, y, stepHalf, -Wall, x - half, 1, true);
                        Bar(boxes, ref n, y, stepHalf, x + half, Wall, -1, true);
                    }
                    float open = (half + 0.3f) * Math.Clamp(0.4f + 1.4f * Wave(cycle), 0f, 1f);
                    n = Leaves(boxes, n, Y, 0.15f, rail - half - 0.3f, rail - open, rail + open, rail + half + 0.3f);
                    break;
                }
            }
            return n;
        }

        public bool Touches(SimConfig config, float x, float y, float radius, double time)
        {
            if (MathF.Abs(y - Y) >= Extent + radius) return false;
            Span<HazardBox> boxes = stackalloc HazardBox[MaxBoxes];
            int count = GetBoxes(config, time, boxes);
            for (int i = 0; i < count; i++)
                if (boxes[i].Touches(x, y, radius)) return true;
            return false;
        }

        static int Leaves(Span<HazardBox> boxes, int n, float y, float halfHeight, float from, float left, float right, float to)
        {
            Bar(boxes, ref n, y, halfHeight, from, left, 1);
            Bar(boxes, ref n, y, halfHeight, right, to, -1);
            return n;
        }

        static void Bar(Span<HazardBox> boxes, ref int n, float y, float halfHeight, float from, float to, int litEnd, bool isFixed = false)
        {
            if (to <= from) return;
            boxes[n++] = new HazardBox
            {
                X = (from + to) * 0.5f, Y = y, HalfWidth = (to - from) * 0.5f, HalfHeight = halfHeight,
                Solid = true, Warning = 1f, LitEnd = litEnd, Fixed = isFixed
            };
        }
    }

    /// <summary>
    /// A collectible between two obstacles. Drifting ones cross the path on hazard time, so
    /// missing one is a reason to spend energy and try again.
    /// </summary>
    public struct Shard
    {
        public int Value; // 0: this slot is empty
        public float Y, Drift, Period, Phase;

        public float X(SimConfig config, double time) =>
            config.RailX(Y) + (Drift > 0f ? Drift * (float)Math.Sin(2.0 * Math.PI * (time / Period + Phase)) : 0f);
    }
}
