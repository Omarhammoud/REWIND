using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// The barriers. They follow hazard time and keep their colour while everything else reverses,
    /// which is what tells the player they are outside the player's control.
    /// </summary>
    public sealed class GateLayer : IWorldLayer
    {
        public void Draw(ShapeBatch batch, in FrameContext f)
        {
            RunSimulation run = f.Game.Run;
            float outer = f.Config.ShaftHalfWidth + 1f;
            for (int i = Mathf.Max(run.Course.FirstAvailable, run.State.GatesPassed - 6); ; i++)
            {
                Gate gate = run.Course.Get(i);
                if (gate.Y < f.ViewBottom) continue;
                if (gate.Y > f.ViewTop) break;

                bool cleared = i < run.State.GatesPassed;
                Color color = f.Config.Hazard.Fade(cleared ? 0.35f : 1f);
                float gap = gate.GapX(f.Game.HazardTime);
                float left = gap - gate.GapWidth * 0.5f, right = gap + gate.GapWidth * 0.5f;
                Bar(batch, -outer, left, gate, color);
                Bar(batch, right, outer, gate, color);
                if (cleared) continue;
                // Bright jaws: the edges that matter.
                var jaw = new Vector2(0.05f, gate.HalfThickness + 0.12f);
                Color hot = Color.Lerp(color, Color.white, 0.75f);
                batch.Box(new Vector3(left - jaw.x, gate.Y), jaw, 0f, hot, 0.04f, 0.3f, 0.5f, ShapeMode.Solid);
                batch.Box(new Vector3(right + jaw.x, gate.Y), jaw, 0f, hot, 0.04f, 0.3f, 0.5f, ShapeMode.Solid);
            }
        }

        static void Bar(ShapeBatch batch, float from, float to, in Gate gate, Color color)
        {
            if (to <= from) return;
            batch.Box(new Vector3((from + to) * 0.5f, gate.Y), new Vector2((to - from) * 0.5f, gate.HalfThickness), 0f,
                color, 0.06f, 0.7f, 0.4f, ShapeMode.Solid);
        }
    }
}
