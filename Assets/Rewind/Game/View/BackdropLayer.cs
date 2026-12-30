using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// The far world: a gradient that changes with distance, faint lines drifting with the
    /// player's own time, and pillars lit by the orb. Kept quiet on purpose: the orb is the focus.
    /// </summary>
    public sealed class BackdropLayer : IWorldLayer
    {
        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            batch.Backdrop(new Vector3(0f, f.FocusY, 30f), new Vector2(26f, 26f), f.Bottom, f.Top);
            Strata(batch, f);
            Pillars(batch, f, 13f, 7f, 11, Color.Lerp(f.Bottom, f.Top, 0.35f));
            Pillars(batch, f, 5f, 9f, 29, Color.Lerp(f.Bottom, f.Top, 0.12f));
            Dust(batch, f);
            if (f.Rewind > 0.01f) Streaks(batch, f);
        }

        /// <summary>Hairlines far away at the sides. The middle stays empty, so nothing competes with the orb.</summary>
        static void Strata(ShapeBatch batch, in FrameContext f)
        {
            const float depth = 22f, spacing = 2.6f;
            Color ink = Color.Lerp(f.OrbColor, f.Top, 0.5f);
            int first = Mathf.FloorToInt((f.FocusY - 20f) / spacing), last = Mathf.CeilToInt((f.FocusY + 20f) / spacing);
            for (int i = first; i <= last; i++)
            {
                float side = Noise.Hash(i, 61) < 0.5f ? -1f : 1f, half = 0.8f + 1.8f * Noise.Hash(i, 62);
                // Drifts with world time, so it slides back during a rewind.
                float x = side * (5.2f + 1.2f * Noise.Hash(i, 63)) + 0.5f * Mathf.Sin(f.WorldTime * 0.35f + i * 1.7f);
                batch.Box(new Vector3(x, i * spacing, depth), new Vector2(half, 0.02f), 0f,
                    ink.Fade(0.05f + 0.08f * Noise.Hash(i, 64)), 0.02f, 0.12f, 0.3f, ShapeMode.Additive);
            }
        }

        static void Pillars(ShapeBatch batch, in FrameContext f, float depth, float spacing, int salt, Color color)
        {
            int first = Mathf.FloorToInt((f.FocusY - 20f) / spacing), last = Mathf.CeilToInt((f.FocusY + 20f) / spacing);
            for (int i = first; i <= last; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                int n = i * 2 + side;
                if (Noise.Hash(n, salt) < 0.3f) continue;
                var half = new Vector2(1.1f + 1.4f * Noise.Hash(n, salt + 1), 1.5f + 3.5f * Noise.Hash(n, salt + 2));
                float inner = 2.7f + depth * 0.13f + 1.2f * Noise.Hash(n, salt + 3);
                batch.Box(new Vector3(side * (inner + half.x), i * spacing, depth), half, 0f, color, 0.08f, 0f, 0f, ShapeMode.Lit);
            }
        }

        static void Dust(ShapeBatch batch, in FrameContext f)
        {
            const int count = 48;
            float span = f.HalfHeight * 2f + 8f;
            Color speck = Color.Lerp(f.OrbColor, Color.white, 0.3f);
            for (int i = 0; i < count; i++)
            {
                float depth = Noise.Hash(i, 1) * 7f - 1f;
                // Position is a function of world time, so dust genuinely drifts backwards with it.
                float y = Noise.Hash(i, 2) * span - f.WorldTime * (0.25f + 0.5f * Noise.Hash(i, 3));
                y = f.FocusY + Mathf.Repeat(y - f.FocusY, span) - span * 0.5f;
                float x = (Noise.Hash(i, 4) - 0.5f) * 11f + 0.35f * Mathf.Sin(f.WorldTime * 0.8f + i);
                batch.Dot(new Vector3(x, y, depth), 0.018f + 0.02f * Noise.Hash(i, 5), speck.Fade(0.35f), 0.08f, 0.4f);
            }
        }

        /// <summary>Light streaming past while the world spools backwards.</summary>
        static void Streaks(ShapeBatch batch, in FrameContext f)
        {
            const int count = 16;
            float span = f.HalfHeight * 2f + 8f;
            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                float x = side * (2.4f + 2f * Noise.Hash(i, 51)); // never over the path
                float y = f.FocusY + Mathf.Repeat(Noise.Hash(i, 52) * span + f.WorldTime * -9f, span) - span * 0.5f;
                batch.Box(new Vector3(x, y, 1f), new Vector2(0.012f, 0.5f + 1.1f * Noise.Hash(i, 53)), 0f,
                    f.OrbColor.Fade(0.35f * f.Rewind), 0.01f, 0.1f, 0.4f, ShapeMode.Additive);
            }
        }
    }

    /// <summary>The sides of the shaft. Drawn over the barriers so they appear to slide into the wall.</summary>
    public sealed class WallLayer : IWorldLayer
    {
        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            Color wall = f.Bottom * 0.6f;
            wall.a = 1f;
            var half = new Vector2(4f, f.HalfHeight * 1.5f);
            float shaft = f.Config.ShaftHalfWidth;
            for (int side = -1; side <= 1; side += 2)
            {
                batch.Box(new Vector3(side * (shaft + half.x), f.FocusY), half, 0f, wall, 0f, 0f, 0f, ShapeMode.Lit);
                batch.Box(new Vector3(side * shaft, f.FocusY), new Vector2(0.015f, half.y), 0f, f.OrbColor.Fade(0.3f), 0f, 0.25f, 0.4f, ShapeMode.Additive);
            }
            // Distance marks along the wall every 5 m, longer every 25 m.
            for (int m = Mathf.CeilToInt(Mathf.Max(0f, f.ViewBottom) / 5f); m * 5f < f.ViewTop; m++)
            {
                float length = m % 5 == 0 ? 0.32f : 0.14f;
                for (int side = -1; side <= 1; side += 2)
                    batch.Box(new Vector3(side * (shaft - length), m * 5f), new Vector2(length, 0.015f), 0f, f.OrbColor.Fade(0.4f), 0f, 0.1f, 0.3f, ShapeMode.Additive);
            }
        }
    }
}
