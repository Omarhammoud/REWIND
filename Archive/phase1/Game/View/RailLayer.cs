using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// Behind the orb: the past, drawn from the history buffer. Its length is exactly how far back
    /// the player can go. Ahead: dots marking the path the orb will take.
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
            float oldest = history.Oldest.Time, length = orb.Time - oldest;
            if (length < 0.02f) return;

            Vector3 previous = new Vector3(orb.X, orb.Y);
            Vector2 previousNormal = Normal(orb);
            for (int i = 1; i <= Segments; i++)
            {
                float t0 = (i - 1f) / Segments, t1 = i / (float)Segments;
                OrbState s = history.SampleAt(orb.Time - length * t1);
                var point = new Vector3(s.X, s.Y);
                Vector2 normal = Normal(s);
                batch.Segment(previous, point, previousNormal, normal, Width(t0), Width(t1),
                    f.OrbColor.Fade(Alpha(t0, f.Rewind)), f.OrbColor.Fade(Alpha(t1, f.Rewind)), 0.22f, 0.4f);
                previous = point;
                previousNormal = normal;
            }
            // Cap: the furthest moment that can still be reached.
            batch.Box(previous, new Vector2(0.28f, 0.025f), 0f, f.OrbColor.Fade(0.55f), 0.02f, 0.15f, 0.4f, ShapeMode.Additive);
        }

        static float Width(float t) => Mathf.Lerp(0.13f, 0.03f, t);
        static float Alpha(float t, float rewind) => Mathf.Lerp(0.75f, Mathf.Lerp(0.12f, 0.4f, rewind), t);
        static Vector2 Normal(in OrbState s) => new Vector2(s.VelY, -s.VelX).normalized;
    }
}
