using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// The player: a glowing diamond, its sparks and its shards. Sparks are computed from the
    /// history buffer, so when time reverses they fly back into the orb.
    /// </summary>
    public sealed class OrbLayer : IWorldLayer
    {
        const float SparkInterval = 0.035f, SparkLife = 0.7f;
        const int Shards = 26;
        float _pulse, _flash, _energyFade;

        public OrbLayer(GameManager game) => game.RunEventRaised += e =>
        {
            if ((e & RunEvents.ObstaclePassed) != 0) _pulse = 1f;
            if ((e & (RunEvents.RewindStarted | RunEvents.RewindEnded)) != 0) _flash = 1f;
        };

        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            float dt = Time.unscaledDeltaTime;
            _pulse = Mathf.MoveTowards(_pulse, 0f, dt / 0.35f);
            _flash = Mathf.MoveTowards(_flash, 0f, dt / 0.25f);

            if (f.Crashed) { DrawShards(batch, f); return; }

            OrbState orb = f.Game.Orb;
            DrawSparks(batch, f, orb);
            DrawEnergy(batch, f, orb);

            var at = new Vector3(orb.X, orb.Y);
            // Spin follows world time, so it unwinds during a rewind.
            float spin = 45f + orb.Time * 90f;
            float speed = Mathf.Abs(f.Game.Run.Rate);
            float size = 0.24f * (1f + 0.25f * _pulse);
            batch.Dot(at, 0.02f, f.OrbColor.Fade(0.55f), 2.1f + 0.5f * _flash, 0.55f + 0.5f * _flash);
            DrawBody(batch, f.Look.Orb, at, size, 1f + 0.06f * speed, spin, orb.Time, Color.Lerp(f.OrbColor, Color.white, 0.7f), f.OrbColor);
            if (_pulse > 0f)
                batch.Box(at, Vector2.one * (0.3f + 1.1f * (1f - _pulse)), 45f, f.OrbColor.Fade(_pulse), 0.05f, 0.2f, 0.3f, ShapeMode.Outline);
            if (_flash > 0f)
            {
                // Collapses inward when rewinding starts, bursts outward when time resumes.
                float r = f.Game.Run.IsRewinding ? 0.3f + 1.5f * _flash : 0.3f + 1.5f * (1f - _flash);
                batch.Dot(at, r, f.OrbColor.Fade(_flash * 0.8f), 0.2f, 0.4f, ShapeMode.Outline);
            }
        }

        /// <summary>Every style covers about the same area as the circle that collides.</summary>
        static void DrawBody(ShapeBatch batch, int style, Vector3 at, float size, float stretch, float spin, float time, Color core, Color tint)
        {
            switch (style)
            {
                case 1: // pearl
                    batch.Dot(at, size * 1.1f, core, 0.45f, 0.75f, ShapeMode.Solid);
                    batch.Dot(at + new Vector3(-0.07f, 0.08f), 0.045f, Color.white, 0.08f, 0.4f, ShapeMode.Solid);
                    break;
                case 2: // halo
                    batch.Dot(at, size * 1.05f, core, 0.3f, 0.6f, ShapeMode.Outline);
                    batch.Dot(at, size * 0.45f, core, 0.35f, 0.7f, ShapeMode.Solid);
                    break;
                case 3: // star
                    for (int i = 0; i < 3; i++)
                        batch.Box(at, new Vector2(size * 1.35f, size * 0.26f), spin + i * 60f, core, 0.05f, 0.3f, 0.45f, ShapeMode.Solid);
                    break;
                case 4: // chrono: a clock whose hands follow the player's time
                    batch.Dot(at, size * 1.12f, tint, 0.3f, 0.6f, ShapeMode.Outline);
                    Hand(-time * 180f + 90f, size * 0.95f);
                    Hand(-time * 30f + 90f, size * 0.6f);
                    batch.Dot(at, 0.05f, Color.white, 0.1f, 0.4f, ShapeMode.Solid);
                    break;
                default: // diamond
                    batch.Box(at, new Vector2(size, size * stretch), spin, core, 0.05f, 0.45f, 0.75f, ShapeMode.Solid);
                    break;
            }

            void Hand(float degrees, float length)
            {
                float a = degrees * Mathf.Deg2Rad;
                batch.Line(at, at + new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * length, 0.028f, core, 0.15f, 0.4f, ShapeMode.Solid);
            }
        }

        /// <summary>A ring of pips, only while the meter is not full, so the eyes can stay on the orb.</summary>
        void DrawEnergy(ShapeBatch batch, in FrameContext f, in OrbState orb)
        {
            float energy = f.Game.Run.Energy;
            _energyFade = Mathf.MoveTowards(_energyFade, energy < 0.995f ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
            if (_energyFade <= 0f) return;
            const int pips = 16;
            Color color = energy < 0.25f ? Color.Lerp(Color.white, f.OrbColor, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 22f)) : f.OrbColor;
            for (int i = 0; i < pips; i++)
            {
                float lit = Mathf.Clamp01(energy * pips - i);
                float angle = Mathf.PI * (0.5f - 2f * (i + 0.5f) / pips);
                var at = new Vector3(orb.X + Mathf.Cos(angle) * 0.68f, orb.Y + Mathf.Sin(angle) * 0.68f);
                batch.Dot(at, 0.025f + 0.025f * lit, color.Fade(_energyFade * (0.15f + 0.8f * lit)), 0.1f, 0.4f * lit);
            }
        }

        static void DrawSparks(ShapeBatch batch, in FrameContext f, in OrbState orb)
        {
            int style = f.Look.Sparks;
            if (style == 3) return;
            TimeHistoryRecorder history = f.Game.Run.History;
            float oldest = history.Oldest.Time;
            for (int i = Mathf.FloorToInt(orb.Time / SparkInterval); ; i--)
            {
                float born = i * SparkInterval, age = orb.Time - born;
                if (age > SparkLife || born < oldest || i < 0) break;
                OrbState from = history.SampleAt(born);
                float life = age / SparkLife;
                float angle = Noise.Hash(i, 7) * Mathf.PI * 2f, reach = (0.5f + 1.1f * Noise.Hash(i, 8)) * (1f - (1f - life) * (1f - life));
                var at = new Vector3(from.X + Mathf.Cos(angle) * reach, from.Y + Mathf.Sin(angle) * reach * 0.6f - age * 0.8f);
                Color color = f.OrbColor.Fade(1f - life);
                if (style == 1) batch.Dot(at, 0.04f + 0.1f * life, color, 0.06f, 0.3f, ShapeMode.Outline);
                else if (style == 2) batch.Box(at, new Vector2(0.17f * (1f - life), 0.014f), angle * Mathf.Rad2Deg, color, 0.01f, 0.12f, 0.4f, ShapeMode.Additive);
                else batch.Box(at, Vector2.one * (0.055f * (1f - life)), 45f, color, 0.01f, 0.12f, 0.4f, ShapeMode.Additive);
            }
        }

        static void DrawShards(ShapeBatch batch, in FrameContext f)
        {
            // CrashAge counts back to zero on restart, so the orb reassembles itself.
            bool returning = f.Game.Phase == GamePhase.Returning;
            float age = f.Game.CrashAge;
            Vector3 at = returning
                ? new Vector3(f.Game.Orb.X, f.FocusY - f.HalfHeight * (1f - 2f * f.Config.OrbScreenHeight))
                : new Vector3(f.Game.CrashState.X, f.Game.CrashState.Y);
            float spread = 1f - Mathf.Exp(-5f * age);
            float alpha = Mathf.Clamp01(1.3f - age * 0.8f);
            if (!returning && age < 0.25f)
            {
                float t = age / 0.25f;
                batch.Dot(at, 0.1f, Color.white.Fade(1f - t), 3.5f, 1.2f);
                batch.Dot(at, 0.3f + 3.2f * t, f.Config.Hazard.Fade(1f - t), 0.3f, 0.5f, ShapeMode.Outline);
            }
            for (int i = 0; i < Shards; i++)
            {
                float angle = (i + Noise.Hash(i, 21)) / Shards * Mathf.PI * 2f, reach = spread * (0.8f + 2.6f * Noise.Hash(i, 22));
                var p = at + new Vector3(Mathf.Cos(angle) * reach, Mathf.Sin(angle) * reach - 1.2f * age * age);
                float size = 0.05f + 0.09f * Noise.Hash(i, 23);
                batch.Box(p, new Vector2(size, size * 0.6f), angle * 57f + age * 400f * (Noise.Hash(i, 24) - 0.5f),
                    Color.Lerp(f.OrbColor, Color.white, 0.4f).Fade(alpha), 0.01f, 0.2f, 0.5f, ShapeMode.Additive);
            }
        }
    }
}
