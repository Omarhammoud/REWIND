using System;
using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// Draws the exact boxes the simulation collides with, plus decoration that never extends the
    /// solid shape. Hazards follow hazard time and keep their colour while everything else reverses.
    /// </summary>
    public sealed class ObstacleLayer : IWorldLayer
    {
        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            RunSimulation run = f.Game.Run;
            Span<HazardBox> boxes = stackalloc HazardBox[Obstacle.MaxBoxes];
            for (int i = Mathf.Max(run.Course.FirstAvailable, run.State.ObstaclesPassed - 5); ; i++)
            {
                Obstacle obstacle = run.Course.Get(i);
                if (obstacle.Top < f.ViewBottom) continue;
                if (i > run.Course.FirstAvailable) DrawLink(batch, f, run.Course.GetSync(i), run.Course.Get(i - 1), obstacle, i < run.State.ObstaclesPassed);
                if (obstacle.Bottom > f.ViewTop) break;

                Color color = f.Config.Hazard.Fade(i < run.State.ObstaclesPassed ? 0.3f : 1f);
                double time = f.Game.HazardTime;
                if (obstacle.Kind == ObstacleKind.Rotor) DrawSweep(batch, f, obstacle, time, color, boxes);
                int count = obstacle.GetBoxes(f.Config.Simulation, time, boxes);
                for (int b = 0; b < count; b++) DrawBox(batch, boxes[b], color);

                if (obstacle.Kind == ObstacleKind.Rotor)
                {
                    batch.Dot(new Vector3(boxes[0].X, boxes[0].Y), 0.24f, color, 0.5f, 0.6f, ShapeMode.Solid);
                    batch.Dot(new Vector3(boxes[0].X, boxes[0].Y), 0.08f, Color.white.Fade(color.a), 0.1f, 0.3f, ShapeMode.Solid);
                }
                else if (obstacle.Kind == ObstacleKind.Pulse) DrawBeam(batch, f, obstacle, boxes[0], (float)time, color);
            }
        }

        /// <summary>
        /// Shows how neighbours are related. Rhythm: lights run up both walls from one to the next.
        /// Rewind puzzle: amber double arrows, the colour of rewinding, point back beside the path.
        /// </summary>
        static void DrawLink(ShapeBatch batch, in FrameContext f, StepSync sync, in Obstacle from, in Obstacle to, bool cleared)
        {
            if (sync == StepSync.Free || cleared) return;
            float bottom = from.Top + 0.35f, top = to.Bottom - 0.35f;
            if (sync == StepSync.Flow)
            {
                float x = f.Config.ShaftHalfWidth - 0.5f;
                for (float y = bottom; y <= top; y += 0.42f)
                {
                    float run = Mathf.Repeat(y * 0.28f - (float)f.Game.HazardTime * f.Config.Simulation.CruiseSpeed * 0.28f, 1f);
                    Color c = f.Look.Theme.ForwardOrb.Fade(0.18f + 0.8f * run * run * run);
                    batch.Box(new Vector3(-x, y), new Vector2(0.05f, 0.12f), 0f, c, 0.04f, 0.2f, 0.4f, ShapeMode.Additive);
                    batch.Box(new Vector3(x, y), new Vector2(0.05f, 0.12f), 0f, c, 0.04f, 0.2f, 0.4f, ShapeMode.Additive);
                }
                return;
            }
            float middle = Mathf.Lerp(bottom, top, 0.6f), rail = f.Config.Simulation.RailX(middle);
            float beat = 0.55f + 0.45f * Mathf.Sin((float)f.Game.HazardTime * 2f * Mathf.PI);
            for (int side = -1; side <= 1; side += 2)
            for (int n = 0; n < 2; n++)
            {
                var tip = new Vector3(rail + side * 1.25f, middle - n * 0.32f);
                Color c = f.Look.Theme.RewindOrb.Fade(n == 0 ? 0.35f + 0.4f * beat : 0.75f - 0.4f * beat);
                batch.Line(tip, tip + new Vector3(-0.26f, 0.24f), 0.035f, c, 0.2f, 0.4f, ShapeMode.Additive);
                batch.Line(tip, tip + new Vector3(0.26f, 0.24f), 0.035f, c, 0.2f, 0.4f, ShapeMode.Additive);
            }
        }

        /// <summary>Fading copies of where a blade just was, so its direction is obvious.</summary>
        static void DrawSweep(ShapeBatch batch, in FrameContext f, in Obstacle rotor, double time, Color color, Span<HazardBox> boxes)
        {
            for (int n = 4; n >= 1; n--)
            {
                rotor.GetBoxes(f.Config.Simulation, time - n * 0.045, boxes);
                batch.Box(new Vector3(boxes[0].X, boxes[0].Y), new Vector2(boxes[0].HalfWidth, 0.03f), boxes[0].Angle * Mathf.Rad2Deg,
                    color.Fade(0.4f - 0.08f * n), 0.02f, 0.25f, 0.4f, ShapeMode.Additive);
            }
        }

        static void DrawBeam(ShapeBatch batch, in FrameContext f, in Obstacle pulse, in HazardBox box, float time, Color color)
        {
            float x = f.Config.ShaftHalfWidth - 0.15f, charge = box.Warning;
            for (int side = -1; side <= 1; side += 2)
                batch.Box(new Vector3(side * x, pulse.Y), new Vector2(0.16f, 0.2f), 0f, color, 0.05f, 0.3f + 0.7f * charge, 0.3f + 0.5f * charge, ShapeMode.Solid);
            if (!box.Solid) return;
            float flicker = 0.75f + 0.25f * Mathf.Sin(time * 70f);
            batch.Box(new Vector3(0f, pulse.Y), new Vector2(box.HalfWidth, 0.02f), 0f, Color.white.Fade(flicker * color.a), 0.01f, 0.12f, 0.6f, ShapeMode.Additive);
        }

        static void DrawBox(ShapeBatch batch, in HazardBox box, Color color)
        {
            var at = new Vector3(box.X, box.Y);
            var half = new Vector2(box.HalfWidth, box.HalfHeight);
            float degrees = box.Angle * Mathf.Rad2Deg;
            Color hot = Color.Lerp(color, Color.white, 0.75f);
            hot.a = color.a;

            if (!box.Solid)
            {
                // Harmless now. Fills up as the moment it turns solid approaches.
                float w = box.Warning;
                batch.Box(at, half, degrees, color.Fade(0.3f + 0.5f * w), 0.04f, 0.2f, 0.3f * w, ShapeMode.Outline);
                if (w > 0f)
                    batch.Box(at, new Vector2(half.x, half.y * w), degrees, color.Fade(0.45f * w), 0.02f, 0.3f, 0.4f, ShapeMode.Additive);
                return;
            }

            if (box.Fixed)
            {
                Color stone = Color.Lerp(color, Color.black, 0.78f);
                stone.a = 1f;
                batch.Box(at, half, degrees, stone, 0f, 0f, 0f, ShapeMode.Lit);
            }
            else batch.Box(at, half, degrees, color, Mathf.Min(0.06f, half.y), 0.7f, 0.4f, ShapeMode.Solid);

            if (box.LitEnd == 1 || box.LitEnd == 2) Edge(1f, box);
            if (box.LitEnd == -1 || box.LitEnd == 2) Edge(-1f, box);

            void Edge(float side, in HazardBox b)
            {
                float reach = side * (b.HalfWidth - 0.05f);
                var p = new Vector3(b.X + Mathf.Cos(b.Angle) * reach, b.Y + Mathf.Sin(b.Angle) * reach);
                var jaw = new Vector2(b.Fixed ? 0.025f : 0.05f, b.HalfHeight + (b.Fixed ? 0f : 0.06f));
                batch.Box(p, jaw, degrees, b.Fixed ? color : hot, 0.02f, 0.3f, b.Fixed ? 0.25f : 0.5f, ShapeMode.Solid);
            }
        }
    }
}
