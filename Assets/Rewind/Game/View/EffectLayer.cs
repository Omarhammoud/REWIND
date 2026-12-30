using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// Bursts of particles for passes, shards and awards. A burst remembers only when and where it
    /// happened in world time; particles are computed from its age. Rewinding past it therefore
    /// pulls every particle back in, exactly the way it flew out.
    /// </summary>
    public sealed class EffectLayer : IWorldLayer
    {
        struct Burst
        {
            public float Born, Life, Reach;
            public Vector2 At;
            public Color Color;
            public int Count, Seed;
            public bool Ring;
        }

        readonly Burst[] _bursts = new Burst[16];
        int _next, _seed;

        public EffectLayer(GameManager game)
        {
            GameConfig c = game.Config;
            game.PhaseChanged += phase => { if (phase == GamePhase.Returning) System.Array.Clear(_bursts, 0, _bursts.Length); };
            game.RunEventRaised += e =>
            {
                OrbState s = game.Run.State;
                if ((e & RunEvents.ShardCollected) != 0) Emit(s, c.Shard, 14, 1.5f, 0.7f, true);
                if ((e & RunEvents.Clutch) != 0) Emit(s, game.Look.Theme.RewindOrb, 26, 3f, 1f, true);
                else if ((e & RunEvents.Perfect) != 0) Emit(s, Color.white, 20, 2.4f, 0.8f, true);
                else if ((e & RunEvents.ObstaclePassed) != 0) Emit(s, game.Look.Theme.ForwardOrb, 8, 1.2f, 0.5f, false);
            };
        }

        void Emit(in OrbState s, Color color, int count, float reach, float life, bool ring)
        {
            _bursts[_next] = new Burst { Born = s.Time, Life = life, Reach = reach, At = new Vector2(s.X, s.Y), Color = color, Count = count, Seed = _seed += 97, Ring = ring };
            _next = (_next + 1) % _bursts.Length;
        }

        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            for (int b = 0; b < _bursts.Length; b++)
            {
                ref Burst burst = ref _bursts[b];
                if (burst.Count == 0) continue;
                float age = f.WorldTime - burst.Born;
                if (age < -0.03f) { burst.Count = 0; continue; } // it has not happened any more
                float t = Mathf.Clamp01(age / burst.Life);
                if (t >= 1f) continue;

                float ease = 1f - (1f - t) * (1f - t) * (1f - t), fade = 1f - t;
                if (burst.Ring && t < 0.35f) // a brief shockwave, gone before it reads as an object
                    batch.Dot(burst.At, 0.25f + burst.Reach * 0.7f * ease, burst.Color.Fade(0.7f * (1f - t / 0.35f)), 0.25f, 0.4f, ShapeMode.Outline);
                for (int i = 0; i < burst.Count; i++)
                {
                    float angle = Noise.Hash(i, burst.Seed) * Mathf.PI * 2f; // uneven, so it never looks like a dial
                    float reach = burst.Reach * (0.15f + 0.85f * Noise.Hash(i, burst.Seed + 1)) * ease;
                    var at = new Vector3(burst.At.x + Mathf.Cos(angle) * reach, burst.At.y + Mathf.Sin(angle) * reach - 0.6f * age * age);
                    batch.Box(at, new Vector2(0.03f + 0.09f * fade, 0.022f), angle * Mathf.Rad2Deg, burst.Color.Fade(fade), 0.02f, 0.15f, 0.5f, ShapeMode.Additive);
                }
            }
        }
    }
}
