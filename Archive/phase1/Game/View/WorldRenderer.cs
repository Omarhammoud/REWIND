using UnityEngine;

namespace Rewind.Game
{
    /// <summary>What a layer needs to know to draw a frame.</summary>
    public struct FrameContext
    {
        public GameManager Game;
        public GameConfig Config;
        public float Rewind;       // 0 forward .. 1 rewinding
        public float FocusY, HalfHeight;
        public float WorldTime;    // runs backwards with the player
        public Color OrbColor;
        public bool Crashed;       // the orb is in pieces
        public float ViewBottom => FocusY - HalfHeight - 2f;
        public float ViewTop => FocusY + HalfHeight + 2f;
    }

    public interface IWorldLayer
    {
        void Draw(ShapeBatch batch, in FrameContext frame);
    }

    /// <summary>Draws all layers, back to front, in a single draw call.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class WorldRenderer : MonoBehaviour
    {
        [SerializeField] GameManager _game;
        [SerializeField] CameraRig _camera;

        ShapeBatch _batch;
        IWorldLayer[] _layers;

        public int ShapeCount => _batch.Count;

        void Awake()
        {
            _batch = new ShapeBatch(1200);
            GetComponent<MeshFilter>().sharedMesh = _batch.Mesh;
            _layers = new IWorldLayer[] { new BackdropLayer(), new RailLayer(), new GateLayer(), new WallLayer(), new OrbLayer(_game) };
        }

        void OnDestroy() => _batch.Dispose();

        void LateUpdate()
        {
            GameConfig c = _game.Config;
            var frame = new FrameContext
            {
                Game = _game,
                Config = c,
                Rewind = _camera.RewindBlend,
                FocusY = _camera.FocusY,
                HalfHeight = _camera.HalfHeight,
                WorldTime = _game.Orb.Time,
                OrbColor = Color.Lerp(c.ForwardOrb, c.RewindOrb, _camera.RewindBlend),
                Crashed = _game.Phase == GamePhase.Dead || _game.Phase == GamePhase.Returning
            };
            _batch.Begin();
            foreach (IWorldLayer layer in _layers) layer.Draw(_batch, frame);
            _batch.End();
        }
    }

    static class Noise
    {
        /// <summary>Stable pseudo-random value in 0..1 for an index, so effects need no stored state.</summary>
        public static float Hash(int n, int salt)
        {
            uint h = (uint)n * 374761393u + (uint)salt * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
        }

        public static Color Fade(this Color c, float alpha) { c.a *= alpha; return c; }
    }
}
