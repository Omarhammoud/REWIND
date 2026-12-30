using UnityEngine;

namespace Rewind.Game
{
    /// <summary>What a layer needs to know to draw a frame.</summary>
    public struct FrameContext
    {
        public GameManager Game;
        public GameConfig Config;
        public PlayerLook Look;
        public float Rewind;       // 0 forward .. 1 rewinding
        public float FocusY, HalfHeight;
        public float WorldTime;    // runs backwards with the player
        public Color OrbColor, Bottom, Top;
        public CameraRig Camera;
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
        [SerializeField] UIManager _ui;

        ShapeBatch _batch;
        IWorldLayer[] _layers;

        public int ShapeCount => _batch.Count;
        /// <summary>Drawn area over screen area: how many times the average pixel is touched.</summary>
        public float Overdraw => _batch.Area / (4f * _camera.HalfHeight * _camera.HalfHeight * _camera.GetComponent<Camera>().aspect);

        void Awake()
        {
            _batch = new ShapeBatch(1200);
            GetComponent<MeshFilter>().sharedMesh = _batch.Mesh;
            _layers = new IWorldLayer[]
            {
                new BackdropLayer(), new RailLayer(), new ObstacleLayer(), new ShardLayer(), new WallLayer(),
                new EffectLayer(_game), new OrbLayer(_game), new HudLayer(_ui)
            };
        }

        void OnDestroy() => _batch.Dispose();

        void LateUpdate()
        {
            GameConfig c = _game.Config;
            Theme theme = _game.Look.Theme;
            Zone zone = theme.ZoneAt(_game.Orb.Y, c.ZoneLength);
            var frame = new FrameContext
            {
                Game = _game,
                Config = c,
                Look = _game.Look,
                Rewind = _camera.RewindBlend,
                FocusY = _camera.FocusY,
                HalfHeight = _camera.HalfHeight,
                WorldTime = _game.Orb.Time,
                Camera = _camera,
                Bottom = Color.Lerp(zone.Bottom, theme.Rewind.Bottom, _camera.RewindBlend),
                Top = Color.Lerp(zone.Top, theme.Rewind.Top, _camera.RewindBlend),
                OrbColor = Color.Lerp(theme.ForwardOrb, theme.RewindOrb, _camera.RewindBlend),
                Crashed = _game.Phase == GamePhase.Dead || _game.Phase == GamePhase.Returning
            };
            Vector4 light = new Vector4(_game.Orb.X, _game.Orb.Y, 7f, frame.Crashed ? 0.03f : 0.08f);
            Shader.SetGlobalVector("_OrbLight", light);
            Shader.SetGlobalColor("_OrbLightColor", frame.OrbColor.linear);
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
