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
        float _followY, _shake, _punch;

        public float FocusY { get; private set; }
        public float HalfHeight { get; private set; }
        public float RewindBlend { get; private set; }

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
        }

        // Runs after GameManager.Update; the views draw later in the same frame.
        void Update()
        {
            GameConfig c = _game.Config;
            float dt = Time.unscaledDeltaTime;
            bool returning = _game.Phase == GamePhase.Returning;
            bool backwards = returning || (_game.Phase == GamePhase.Playing && _game.Run.IsRewinding);
            RewindBlend = Mathf.MoveTowards(RewindBlend, backwards ? 1f : 0f, dt / (backwards ? 0.09f : 0.22f));

            if (returning)
            {
                // The whole run spools back. Long runs start partway so it stays a quick whoosh.
                float t = _game.ReturnProgress;
                _followY = Mathf.Lerp(Mathf.Min(_game.CrashState.Y, 45f), _game.Orb.Y, t * t * (3f - 2f * t));
            }
            else _followY = Mathf.Lerp(_followY, _game.Orb.Y, 1f - Mathf.Exp(-c.FollowSharpness * dt));

            _shake = Mathf.MoveTowards(_shake, 0f, dt / 0.35f);
            _punch = Mathf.Lerp(_punch, 0f, 1f - Mathf.Exp(-9f * dt));

            HalfHeight = Mathf.Max(c.MinViewHalfHeight, c.ShaftHalfWidth / _camera.aspect);
            float view = HalfHeight * (1f + 0.035f * RewindBlend + 0.02f * _punch);
            FocusY = _followY + HalfHeight * (1f - 2f * c.OrbScreenHeight);

            float distance = view / Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Quaternion rotation = Quaternion.Euler(c.TiltDegrees, 0f, 0f); // looking slightly down
            float s = _shake * _shake * c.CrashShake, now = Time.unscaledTime;
            var shake = new Vector3((Mathf.PerlinNoise(now * 38f, 0f) - 0.5f) * 2f * s, (Mathf.PerlinNoise(0f, now * 38f) - 0.5f) * 2f * s, 0f);
            transform.SetPositionAndRotation(new Vector3(0f, FocusY, 0f) + rotation * Vector3.back * distance + shake, rotation);

            Shader.SetGlobalFloat("_RewindAmount", RewindBlend);
            Shader.SetGlobalFloat("_RewindClock", now % 100f);
        }
    }
}
