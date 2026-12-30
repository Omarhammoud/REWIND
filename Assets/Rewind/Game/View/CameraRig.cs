using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>Follows the orb up the shaft and fits the shaft to any portrait screen.</summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(-50)]
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] GameManager _game;

        Camera _camera;
        float _followY, _shake, _punch, _roll, _distance, _view;

        public float FocusY { get; private set; }
        public float HalfHeight { get; private set; }
        public float RewindBlend { get; private set; }
        /// <summary>World size of one unit of the 1080 x 1920 UI layout.</summary>
        public float UiUnit { get; private set; }

        void Awake() => _camera = GetComponent<Camera>();

        void OnEnable()
        {
            _game.RunEventRaised += OnRunEvent;
            _followY = _game.Orb.Y;
        }

        void OnDisable() => _game.RunEventRaised -= OnRunEvent;

        void OnRunEvent(RunEvents e)
        {
            if ((e & RunEvents.Died) != 0) _shake = 1f;
            if ((e & RunEvents.RewindStarted) != 0) _punch = 1f;
            if ((e & RunEvents.RewindEnded) != 0) _punch = -0.6f;
            if ((e & (RunEvents.Perfect | RunEvents.Clutch)) != 0) _punch = -1.1f;
        }

        // Runs after GameManager.Update; the views draw later in the same frame.
        void Update()
        {
            GameConfig c = _game.Config;
            float dt = Time.unscaledDeltaTime;
            bool returning = _game.Phase == GamePhase.Returning, playing = _game.Phase == GamePhase.Playing || _game.Phase == GamePhase.Menu;
            bool backwards = returning || (playing && _game.Run.IsRewinding);
            RewindBlend = Mathf.MoveTowards(RewindBlend, backwards ? 1f : 0f, dt / (backwards ? 0.09f : 0.22f));

            if (returning)
            {
                // The whole run spools back. Long runs start partway so it stays a quick whoosh.
                float t = _game.ReturnProgress;
                _followY = Mathf.Lerp(Mathf.Min(_game.CrashState.Y, 45f), _game.Orb.Y, t * t * (3f - 2f * t));
            }
            else _followY = Mathf.Lerp(_followY, _game.Orb.Y, 1f - Mathf.Exp(-c.FollowSharpness * dt));

            bool calm = SaveSystem.Profile.ReduceMotion;
            if (calm) _shake = _punch = 0f;
            _shake = Mathf.MoveTowards(_shake, 0f, dt / 0.35f);
            _punch = Mathf.Lerp(_punch, 0f, 1f - Mathf.Exp(-9f * dt));
            // Leans into bends, the other way while time reverses.
            float lean = playing && !calm ? -_game.Orb.VelX * c.RollDegrees * Mathf.Clamp(_game.Run.Rate, -1f, 1f) : 0f;
            _roll = Mathf.Lerp(_roll, lean, 1f - Mathf.Exp(-6f * dt));

            HalfHeight = Mathf.Max(c.MinViewHalfHeight, c.ShaftHalfWidth / _camera.aspect);
            float closeIn = _game.Phase == GamePhase.Dead ? 1f - Mathf.Exp(-5f * _game.PhaseTime) : 0f;
            _view = HalfHeight * (1f + 0.035f * RewindBlend + 0.02f * _punch - 0.07f * closeIn);
            FocusY = _followY + HalfHeight * (1f - 2f * c.OrbScreenHeight) * (1f - 0.12f * closeIn);

            _distance = _view / Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Quaternion rotation = Quaternion.Euler(c.TiltDegrees, 0f, _roll); // looking slightly down
            float s = _shake * _shake * c.CrashShake, now = Time.unscaledTime;
            var shake = new Vector3((Mathf.PerlinNoise(now * 38f, 0f) - 0.5f) * 2f * s, (Mathf.PerlinNoise(0f, now * 38f) - 0.5f) * 2f * s, 0f);
            transform.SetPositionAndRotation(new Vector3(0f, FocusY, 0f) + rotation * Vector3.back * _distance + shake, rotation);

            float uiScale = Mathf.Sqrt(_camera.pixelWidth / 1080f * (_camera.pixelHeight / 1920f)); // as the CanvasScaler does
            UiUnit = uiScale / _camera.pixelHeight * 2f * _view;

            Shader.SetGlobalFloat("_RewindAmount", calm ? 0f : RewindBlend);
            Shader.SetGlobalFloat("_RewindClock", now % 100f);
        }

        /// <summary>Height on the gameplay plane seen at a screen position from -1 (bottom) to 1 (top).</summary>
        public float WorldYAt(float screen)
        {
            float tilt = _game.Config.TiltDegrees * Mathf.Deg2Rad, sin = Mathf.Sin(tilt), cos = Mathf.Cos(tilt);
            float t = _distance * cos / (_distance * cos + screen * _view * sin);
            return FocusY + _distance * sin + t * (screen * _view * cos - _distance * sin);
        }

        /// <summary>Same, for a distance in UI units below the top of the safe area.</summary>
        public float WorldYFromTop(float uiUnits)
        {
            float uiScale = Mathf.Sqrt(_camera.pixelWidth / 1080f * (_camera.pixelHeight / 1920f));
            float notch = _camera.targetTexture != null ? 0f : Screen.height - Screen.safeArea.yMax;
            return WorldYAt(1f - 2f * (uiUnits * uiScale + notch) / _camera.pixelHeight);
        }
    }
}
