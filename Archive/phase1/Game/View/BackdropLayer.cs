using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// Gradient, distant monoliths and dust. Dust position is a function of world time,
    /// so it genuinely drifts backwards when time does.
    /// </summary>
    public sealed class BackdropLayer : IWorldLayer
    {
        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            GameConfig c = f.Config;
            Color bottom = Color.Lerp(c.ForwardBottom, c.RewindBottom, f.Rewind);
            Color top = Color.Lerp(c.ForwardTop, c.RewindTop, f.Rewind);
            batch.Gradient(new Vector3(0f, f.FocusY, 30f), new Vector2(60f, 34f), bottom, top);

            Monoliths(batch, f, 22f, 7f, 11, Color.Lerp(bottom, top, 0.75f));
            Monoliths(batch, f, 11f, 6f, 29, Color.Lerp(bottom, top, 0.35f));

            const int dust = 54;
            float span = f.HalfHeight * 2f + 8f;
            Color speck = Color.Lerp(f.OrbColor, Color.white, 0.3f);
            for (int i = 0; i < dust; i++)
            {
                float depth = Noise.Hash(i, 1) * 7f - 1f;
                float y = Noise.Hash(i, 2) * span - f.WorldTime * (0.25f + 0.5f * Noise.Hash(i, 3));
                y = f.FocusY + Mathf.Repeat(y - f.FocusY, span) - span * 0.5f;
                float px = (Noise.Hash(i, 4) - 0.5f) * 11f + 0.35f * Mathf.Sin(f.WorldTime * 0.8f + i);
                batch.Dot(new Vector3(px, y, depth), 0.018f + 0.02f * Noise.Hash(i, 5), speck.Fade(0.35f), 0.08f, 0.4f);
            }
        }

        static void Monoliths(ShapeBatch batch, in FrameContext f, float depth, float spacing, int salt, Color color)
        {
            int first = Mathf.FloorToInt((f.FocusY - 28f) / spacing), last = Mathf.CeilToInt((f.FocusY + 28f) / spacing);
            for (int i = first; i <= last; i++)
            {
                float side = Noise.Hash(i, salt) < 0.5f ? -1f : 1f;
                var half = new Vector2(1.2f + 2.6f * Noise.Hash(i, salt + 1), 2f + 4f * Noise.Hash(i, salt + 2));
                var at = new Vector3(side * (3.5f + 5f * Noise.Hash(i, salt + 3)), i * spacing, depth);
                batch.Box(at, half, 45f * Mathf.Floor(3f * Noise.Hash(i, salt + 4)), color, 0.1f, 1.5f, 0.15f, ShapeMode.Solid);
            }
        }
    }

    /// <summary>The sides of the shaft. Drawn over the barriers so they appear to slide into the wall.</summary>
    public sealed class WallLayer : IWorldLayer
    {
        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            Color wall = Color.Lerp(f.Config.ForwardBottom, f.Config.RewindBottom, f.Rewind) * 0.6f;
            wall.a = 1f;
            var half = new Vector2(4f, f.HalfHeight * 1.5f);
            float x = f.Config.ShaftHalfWidth + half.x;
            batch.Box(new Vector3(-x, f.FocusY), half, 0f, wall, 0f, 0f, 0f, ShapeMode.Solid);
            batch.Box(new Vector3(x, f.FocusY), half, 0f, wall, 0f, 0f, 0f, ShapeMode.Solid);
            var edge = new Vector2(0.015f, half.y);
            Color glow = f.OrbColor.Fade(0.3f);
            batch.Box(new Vector3(-f.Config.ShaftHalfWidth, f.FocusY), edge, 0f, glow, 0f, 0.25f, 0.4f, ShapeMode.Additive);
            batch.Box(new Vector3(f.Config.ShaftHalfWidth, f.FocusY), edge, 0f, glow, 0f, 0.25f, 0.4f, ShapeMode.Additive);
        }
    }
}
