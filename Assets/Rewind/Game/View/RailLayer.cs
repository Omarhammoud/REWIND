using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// Behind the orb: the past, drawn from the history buffer. Its length is exactly how far back
    /// the player can go on the energy left. Ahead: dots marking the path the orb will take.
    /// </summary>
    public sealed class RailLayer : IWorldLayer
    {
        const int Segments = 56;
        const float DotSpacing = 0.75f;

        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            RunSimulation run = f.Game.Run;
            OrbState orb = f.Game.Orb;
            SimConfig sim = f.Config.Simulation;

            for (int i = Mathf.CeilToInt((orb.Y + 0.7f) / DotSpacing); i * DotSpacing < f.ViewTop; i++)
            {
                float y = i * DotSpacing;
                float near = 1f - Mathf.Clamp01((y - orb.Y) / 13f);
                batch.Dot(new Vector3(sim.RailX(y), y), 0.045f, f.OrbColor.Fade(0.12f + 0.4f * near), 0.12f, 0.35f);
            }

            // Where the abandoned timeline ended.
            float undone = run.BestY - orb.Y;
            if (undone > 0.4f && !f.Crashed)
                batch.Box(new Vector3(sim.RailX(run.BestY), run.BestY), Vector2.one * 0.27f, 45f,
                    f.OrbColor.Fade(0.75f * Mathf.Clamp01(undone)), 0.06f, 0.35f, 0.4f, ShapeMode.Outline);

            if (f.Game.Phase == GamePhase.Returning) return;
            TimeHistoryRecorder history = run.History;
            float length = Mathf.Min(orb.Time - history.Oldest.Time, run.ReachableHistory);
            if (length < 0.02f) return;

            switch (f.Look.Trail)
            {
                case 1: Marks(batch, f, history, orb, length, 0.16f, true); break;
                case 2: Marks(batch, f, history, orb, length, 0.09f, false); break;
                case 3:
                    Ribbon(batch, f, history, orb, length, 0.17f, 0.55f);
                    Ribbon(batch, f, history, orb, length, -0.17f, 0.55f);
                    break;
                default: Ribbon(batch, f, history, orb, length, 0f, 1f); break;
            }
            // A bead for every half second of past, swallowed one by one while rewinding.
            for (float t = Mathf.Floor(orb.Time * 2f) * 0.5f; t > orb.Time - length && t > 0f; t -= 0.5f)
            {
                OrbState s = history.SampleAt(t);
                float fade = 1f - 0.6f * (orb.Time - t) / length;
                batch.Box(new Vector3(s.X, s.Y), Vector2.one * 0.1f, 45f, Color.Lerp(f.OrbColor, Color.white, 0.6f).Fade(fade), 0.02f, 0.2f, 0.4f, ShapeMode.Solid);
            }
            // Cap: the furthest moment that can still be reached.
            OrbState end = history.SampleAt(orb.Time - length);
            batch.Box(new Vector3(end.X, end.Y), new Vector2(0.28f, 0.025f), 0f, f.OrbColor.Fade(0.55f), 0.02f, 0.15f, 0.4f, ShapeMode.Additive);
        }

        /// <summary>A continuous band. With a sway it winds around the path, fixed to the moments it passes.</summary>
        static void Ribbon(ShapeBatch batch, in FrameContext f, TimeHistoryRecorder history, in OrbState orb, float length, float sway, float thickness)
        {
            Vector2 previousNormal = Normal(orb);
            Vector3 previous = At(orb, previousNormal, sway);
            for (int i = 1; i <= Segments; i++)
            {
                float t0 = (i - 1f) / Segments, t1 = i / (float)Segments;
                OrbState s = history.SampleAt(orb.Time - length * t1);
                Vector2 normal = Normal(s);
                Vector3 point = At(s, normal, sway);
                batch.Segment(previous, point, previousNormal, normal, Width(t0) * thickness, Width(t1) * thickness,
                    f.OrbColor.Fade(Alpha(t0, f.Rewind)), f.OrbColor.Fade(Alpha(t1, f.Rewind)), 0.22f, 0.4f);
                previous = point;
                previousNormal = normal;
            }
        }

        static Vector3 At(in OrbState s, Vector2 normal, float sway)
        {
            float offset = sway == 0f ? 0f : sway * Mathf.Sin(s.Time * 9f);
            return new Vector3(s.X + normal.x * offset, s.Y + normal.y * offset);
        }

        static void Marks(ShapeBatch batch, in FrameContext f, TimeHistoryRecorder history, in OrbState orb, float length, float every, bool dashes)
        {
            for (int i = Mathf.FloorToInt(orb.Time / every); i * every > orb.Time - length && i > 0; i--)
            {
                OrbState s = history.SampleAt(i * every);
                float t = (orb.Time - i * every) / length;
                Color color = f.OrbColor.Fade(Alpha(t, f.Rewind));
                var at = new Vector3(s.X, s.Y);
                if (dashes) batch.Box(at, new Vector2(0.22f, Width(t) * 0.8f), Mathf.Atan2(s.VelY, s.VelX) * Mathf.Rad2Deg, color, 0.03f, 0.22f, 0.4f, ShapeMode.Solid);
                else batch.Dot(at, Width(t), color, 0.2f, 0.4f, ShapeMode.Solid);
            }
        }

        static float Width(float t) => Mathf.Lerp(0.13f, 0.03f, t);
        static float Alpha(float t, float rewind) => Mathf.Lerp(0.75f, Mathf.Lerp(0.12f, 0.4f, rewind), t);
        static Vector2 Normal(in OrbState s) => new Vector2(s.VelY, -s.VelX).normalized;
    }
}
