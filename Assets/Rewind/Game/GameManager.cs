using System;
using System.Collections.Generic;
using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    public enum GamePhase
    {
        Menu,      // the game plays itself behind the menus
        Playing,
        Paused,
        Dead,
        Returning  // spooling back to the start line
    }

    /// <summary>Owns the run and the game flow. Presentation reads from it and never writes back.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameManager : MonoBehaviour
    {
        [SerializeField] GameConfig _config;

        readonly HoldInput _input = new HoldInput();
        readonly RunTally _tally = new RunTally();
        readonly List<Milestone> _reached = new List<Milestone>();
        readonly AutoPilot _demoPilot = AutoPilot.Expert();
        OrbState _previous;
        double _previousHazard;
        float _accumulator;
        bool _armed;       // the tap that starts a run must lift before it can rewind
        float _resumeIn = -1f;

        public event Action<RunEvents> RunEventRaised;
        public event Action<GamePhase> PhaseChanged;

        public GameConfig Config => _config;
        public PlayerLook Look { get; private set; }
        public RunSimulation Run { get; private set; }
        public GamePhase Phase { get; private set; }
        public float PhaseTime { get; private set; }

        public ClassicMode Classic { get; private set; }
        public DailyMode Daily { get; private set; }
        public GameMode Mode { get; private set; }

        /// <summary>True while the menu's self-playing run is on. It earns nothing and makes no sound.</summary>
        public bool IsDemo => Phase == GamePhase.Menu;

        /// <summary>Orb state interpolated between ticks for smooth motion at any refresh rate.</summary>
        public OrbState Orb { get; private set; }
        public double HazardTime { get; private set; }

        public RunResult LastResult { get; private set; }
        public bool IsNewBest { get; private set; }
        public IReadOnlyList<Milestone> ReachedMilestones => _reached;

        /// <summary>Replaces the finger for automated play. Null means real input.</summary>
        public Func<RunSimulation, bool> InputOverride { get; set; }
        /// <summary>Set by the UI: is this screen position on a button of the game-over screen?</summary>
        public Func<Vector2, bool> IsButtonAt { get; set; }

        /// <summary>Seconds since the crash. Runs back down to 0 while returning to the start.</summary>
        public float CrashAge { get; private set; }
        public float ReturnProgress => Phase == GamePhase.Returning
            ? Mathf.Clamp01(PhaseTime / _config.RestartDuration) : 1f;
        public OrbState CrashState { get; private set; }

        void Awake()
        {
            // A browser paces frames itself; a fixed rate there only makes it stutter.
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                Application.targetFrameRate = Mathf.Max(60, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            Look = new PlayerLook(_config);
            Classic = new ClassicMode((uint)DateTime.Now.Ticks);
            Daily = new DailyMode(() => DateTime.UtcNow);
            Mode = Classic;
            UsePatterns(LoadPatterns());
        }

        /// <summary>Starts over with another pattern library.</summary>
        public void UsePatterns(IReadOnlyList<ObstaclePattern> patterns)
        {
            Run = new RunSimulation(_config.Simulation, Classic.NextSeed(), patterns);
            SnapToRun();
        }

        List<ObstaclePattern> LoadPatterns()
        {
            var patterns = new List<ObstaclePattern>();
            foreach (PatternAsset asset in _config.Patterns)
            {
                string problem = asset == null ? "it is missing" : asset.Pattern.Problem();
                if (problem == null) patterns.Add(asset.Pattern);
                else Debug.LogWarning($"Skipped pattern '{(asset != null ? asset.name : "?")}': {problem}.");
            }
            return patterns.Count > 0 ? patterns : null; // null: the built-in library
        }

        void Update()
        {
            _input.Poll();
            if (Phase != GamePhase.Playing) _armed = false;
            else if (!_input.Held) _armed = true;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f); // a hitch must never cost a run
            PhaseTime += dt;

            switch (Phase)
            {
                case GamePhase.Menu:
                case GamePhase.Playing:
                    Advance(dt);
                    break;
                case GamePhase.Paused:
                    if (_resumeIn > 0f && (_resumeIn -= dt) <= 0f) SetPhase(GamePhase.Playing);
                    break;
                case GamePhase.Dead:
                    CrashAge += dt;
                    // Acts on the press itself, not on release: restarting must feel instant.
                    if (PhaseTime >= _config.DeathLockout && _input.PressedThisFrame && !OnButton()) Restart();
                    break;
                case GamePhase.Returning:
                    CrashAge = Mathf.Min(CrashAge, 0.6f) * (1f - ReturnProgress);
                    if (ReturnProgress >= 1f) SetPhase(GamePhase.Playing);
                    break;
            }
        }

        bool OnButton() => _input.Position.HasValue && IsButtonAt != null && IsButtonAt(_input.Position.Value);

        public void Play(GameMode mode)
        {
            Mode = mode;
            CrashState = Orb;  // spool back from wherever the demo is
            CrashAge = 0.6f;
            Restart();
        }

        public void Restart() => Restart(Mode.NextSeed());

        public void Restart(uint seed)
        {
            Run.Reset(seed);
            _tally.Reset();
            SnapToRun();
            IsNewBest = false;
            _reached.Clear();
            SetPhase(GamePhase.Returning);
        }

        public void OpenMenu()
        {
            if (Phase == GamePhase.Paused) Bank(); // leaving a run keeps what it earned
            Mode = Classic;
            StartDemo();
            SetPhase(GamePhase.Menu);
        }

        void StartDemo()
        {
            Run.Reset(Classic.NextSeed());
            SnapToRun();
        }

        public void Pause()
        {
            if (Phase != GamePhase.Playing) return;
            _resumeIn = -1f;
            SetPhase(GamePhase.Paused);
        }

        /// <summary>Continues after a short moment to get ready.</summary>
        public void Resume()
        {
            if (Phase == GamePhase.Paused && _resumeIn <= 0f) _resumeIn = 0.6f;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Pause();
        }

        void Advance(float dt)
        {
            _accumulator += dt;
            GamePhase phase = Phase;
            while (_accumulator >= RunSimulation.TickDelta && Phase == phase)
            {
                _accumulator -= RunSimulation.TickDelta;
                _previous = Run.State;
                _previousHazard = Run.HazardTime;
                bool held = IsDemo ? _demoPilot.Decide(Run)
                    : InputOverride != null ? InputOverride(Run) : _armed && _input.Held;
                RunEvents events = Run.Tick(held);
                if (!IsDemo) _tally.Count(events, Run.IsRewinding);
                if (events != RunEvents.None) RunEventRaised?.Invoke(events);
                if ((events & RunEvents.Died) != 0)
                {
                    if (IsDemo) StartDemo(); else Crash();
                }
            }
            float alpha = Phase == phase ? _accumulator / RunSimulation.TickDelta : 1f;
            Orb = OrbState.Lerp(_previous, Run.State, alpha);
            HazardTime = _previousHazard + (Run.HazardTime - _previousHazard) * alpha;
        }

        void Crash()
        {
            CrashState = Run.State;
            CrashAge = 0f;
            Bank();
            SetPhase(GamePhase.Dead);
        }

        void Bank()
        {
            LastResult = _tally.Finish(Run, Mode.Day);
            IsNewBest = Progression.Apply(SaveSystem.Profile, LastResult, _reached);
            SaveSystem.Save();
        }

        void SnapToRun()
        {
            _accumulator = 0f;
            _previous = Orb = Run.State;
            _previousHazard = HazardTime = Run.HazardTime;
        }

        void SetPhase(GamePhase phase)
        {
            Phase = phase;
            PhaseTime = 0f;
            Screen.sleepTimeout = phase == GamePhase.Playing || phase == GamePhase.Returning ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            PhaseChanged?.Invoke(phase);
        }
    }
}
