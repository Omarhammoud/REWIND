using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>Time shards. Taken ones vanish, and reappear if the player rewinds past them.</summary>
    public sealed class ShardLayer : IWorldLayer
    {
        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            RunSimulation run = f.Game.Run;
            Color color = f.Config.Shard;
            for (int i = Mathf.Max(run.Course.FirstAvailable, run.State.ObstaclesPassed - 3); ; i++)
            {
                if (run.Course.Get(i).Bottom < f.ViewBottom) continue;
                Shard shard = run.Course.GetShard(i);
                if (run.Course.Get(i).Bottom > f.ViewTop + 12f) break;
                if (shard.Value == 0 || run.IsShardTaken(i)) continue;

                bool missed = i < run.State.ObstaclesPassed;
                float time = (float)f.Game.HazardTime, alpha = (missed ? 0.3f : 1f) * (f.Game.Phase == GamePhase.Dead ? 0.2f : 1f);
                var at = new Vector3(shard.X(f.Config.Simulation, f.Game.HazardTime), shard.Y);
                float turn = 0.45f + 0.55f * Mathf.Abs(Mathf.Cos(time * 2.4f + i)); // reads as spinning in depth
                float size = shard.Value > 1 ? 0.24f : 0.17f;
                if (shard.Drift > 0f)
                    batch.Box(new Vector3(f.Config.Simulation.RailX(shard.Y), shard.Y), new Vector2(shard.Drift, 0.008f), 0f,
                        color.Fade(0.25f * alpha), 0f, 0.05f, 0.2f, ShapeMode.Additive);
                batch.Box(at, new Vector2(size * turn, size), 45f, Color.Lerp(color, Color.white, 0.35f).Fade(alpha),
                    0.03f, 0.5f, 0.6f, ShapeMode.Solid);
            }
        }
    }
}
