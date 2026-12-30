using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>The logo and the score, drawn as strokes of light in the game's own lettering.</summary>
    public sealed class HudLayer : IWorldLayer
    {
        const string Title = "REWIND";
        readonly UIManager _ui;
        int _points;
        float _punch, _logo, _shade;

        public HudLayer(UIManager ui) => _ui = ui;

        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            float dt = Time.unscaledDeltaTime;
            GamePhase phase = f.Game.Phase;
            _shade = Mathf.MoveTowards(_shade, _ui.ShowsLogo ? 0.5f : 0f, dt / 0.6f);
            if (_shade > 0f) // calms the self-playing game behind the menu
                batch.Box(new Vector3(0f, f.FocusY), new Vector2(20f, 20f), 0f, new Color(0.005f, 0.012f, 0.02f, _shade), 0f, 0f, 0f, ShapeMode.Solid);
            // Written stroke by stroke, then un-written when a run starts.
            bool logo = _ui.ShowsLogo;
            _logo = Mathf.MoveTowards(_logo, logo ? 1f : 0f, dt / (logo ? 1.1f : 0.3f));
            if (_logo > 0f) DrawLogo(batch, f);
            if (phase == GamePhase.Playing || phase == GamePhase.Paused || phase == GamePhase.Returning) DrawScore(batch, f, dt);
        }

        void DrawLogo(ShapeBatch batch, in FrameContext f)
        {
            const float letter = 0.98f;
            float x = -StrokeFont.Measure(Title) * letter * 0.5f, y = f.Camera.WorldYAt(0.62f);
            Color color = Color.Lerp(f.OrbColor, Color.white, 0.55f);
            for (int n = 0; n < Title.Length; n++)
            {
                char c = Title[n];
                Glyph(batch, c, new Vector2(x + StrokeFont.Offset(c) * letter, y), letter, 0.045f, color, Mathf.Clamp01(_logo * 2.2f - n * 0.24f));
                x += (StrokeFont.Width(c) + StrokeFont.Gap) * letter;
            }
            // The mark: the game's own rewind arrows.
            float blink = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f);
            for (int n = 0; n < 2; n++)
            {
                var tip = new Vector3(-0.55f + n * 0.5f, y - 0.7f);
                Color amber = f.Look.Theme.RewindOrb.Fade(_logo * (n == 0 ? blink : 1.2f - 0.5f * blink));
                batch.Line(tip, tip + new Vector3(0.36f, 0.3f), 0.04f, amber, 0.35f, 0.5f, ShapeMode.Additive);
                batch.Line(tip, tip + new Vector3(0.36f, -0.3f), 0.04f, amber, 0.35f, 0.5f, ShapeMode.Additive);
            }
        }

        void DrawScore(ShapeBatch batch, in FrameContext f, float dt)
        {
            int points = f.Game.Run.State.Points;
            if (points > _points) _punch = 1f; // awards punch, plain distance does not
            _points = points;
            _punch = Mathf.MoveTowards(_punch, 0f, dt / 0.28f);

            float unit = f.Camera.UiUnit, letter = 62f * unit * (1f + 0.22f * _punch * _punch), gap = letter * 0.42f;
            float y = f.Camera.WorldYFromTop(150f) - letter * 0.75f;
            int score = f.Game.Run.Score, digits = 1;
            for (int s = score / 10; s > 0; s /= 10) digits++;
            float x = (digits * letter + (digits - 1) * gap) * 0.5f - letter;
            Color color = Color.Lerp(Color.white, f.OrbColor, 0.25f + 0.6f * _punch);
            for (int n = 0; n < digits; n++, score /= 10, x -= letter + gap)
                Glyph(batch, (char)('0' + score % 10), new Vector2(x, y), letter, letter * 0.07f, color, 1f);
        }

        static void Glyph(ShapeBatch batch, char c, Vector2 at, float size, float half, Color color, float written)
        {
            float[] strokes = StrokeFont.Get(c);
            float count = strokes.Length / 4, pen = written * count;
            for (int s = 0; s < count && pen > s; s++)
            {
                float part = Mathf.Clamp01(pen - s);
                int i = s * 4;
                var a = new Vector2(strokes[i], strokes[i + 1]);
                var b = Vector2.Lerp(a, new Vector2(strokes[i + 2], strokes[i + 3]), part);
                batch.Line(at + a * size, at + b * size, half, color, half * 5f, 0.3f, ShapeMode.Solid);
            }
        }
    }
}
