using System;
using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    public enum GamePhase { Ready, Playing, Dead, Returning }

    /// <summary>Owns the run and the game flow. Presentation reads from it and never writes back.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameManager : MonoBehaviour
    {
        [SerializeField] GameConfig _config;

        readonly HoldInput _input = new HoldInput();
        OrbState _previous;
        double _previousHazard;
        float _accumulator;
        uint _seed;
        bool _armed; // the tap that starts a run must lift before it can rewind

        public event Action<RunEvents> RunEventRaised;
        public event Action<GamePhase> PhaseChanged;

        public GameConfig Config => _config;
        public RunSimulation Run { get; private set; }
        public GamePhase Phase { get; private set; }
        public float PhaseTime { get; private set; }
        /// <summary>Orb state interpolated between ticks for smooth motion at any refresh rate.</summary>
        public OrbState Orb { get; private set; }
        public double HazardTime { get; private set; }
        public int Metres => Mathf.FloorToInt(Run.BestY);
        public int BestMetres { get; private set; }
        public bool IsNewBest { get; private set; }

        /// <summary>Replaces the finger for automated play. Null means real input.</summary>
        public Func<RunSimulation, bool> InputOverride { get; set; }

        /// <summary>Seconds since the crash. Runs back down to 0 while returning to the start.</summary>
        public float CrashAge { get; private set; }
        public float ReturnProgress => Phase == GamePhase.Returning
            ? Mathf.Clamp01(PhaseTime / _config.RestartDuration) : 1f;
        public OrbState CrashState { get; private set; }

        void Awake()
        {
            Application.targetFrameRate = Mathf.Max(60, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _seed = (uint)DateTime.Now.Ticks;
            BestMetres = SaveSystem.BestMetres;
            Run = new RunSimulation(_config.Simulation, _seed);
            SnapToRun();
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
                case GamePhase.Ready:
                    if (_input.PressedThisFrame || InputOverride != null) SetPhase(GamePhase.Playing);
                    break;
                case GamePhase.Playing:
                    Advance(dt);
                    break;
                case GamePhase.Dead:
                    CrashAge += dt;
                    if (PhaseTime >= _config.DeathLockout && _input.PressedThisFrame) Restart();
                    break;
                case GamePhase.Returning:
                    CrashAge = Mathf.Min(CrashAge, 0.6f) * (1f - ReturnProgress);
                    if (ReturnProgress >= 1f) SetPhase(GamePhase.Playing);
                    break;
            }
        }

        public void Restart() => Restart(++_seed);

        public void Restart(uint seed)
        {
            Run.Reset(seed);
            SnapToRun();
            IsNewBest = false;
            SetPhase(GamePhase.Returning);
        }

        void Advance(float dt)
        {
            _accumulator += dt;
            while (_accumulator >= RunSimulation.TickDelta && Phase == GamePhase.Playing)
            {
                _accumulator -= RunSimulation.TickDelta;
                _previous = Run.State;
                _previousHazard = Run.HazardTime;
                var events = Run.Tick(InputOverride != null ? InputOverride(Run) : _armed && _input.Held);
                if (events != RunEvents.None) RunEventRaised?.Invoke(events);
                if ((events & RunEvents.Died) != 0) Crash();
            }
            float alpha = Phase == GamePhase.Playing ? _accumulator / RunSimulation.TickDelta : 1f;
            Orb = OrbState.Lerp(_previous, Run.State, alpha);
            HazardTime = _previousHazard + (Run.HazardTime - _previousHazard) * alpha;
        }

        void Crash()
        {
            CrashState = Run.State;
            CrashAge = 0f;
            IsNewBest = Metres > BestMetres;
            if (IsNewBest) SaveSystem.BestMetres = BestMetres = Metres;
            SetPhase(GamePhase.Dead);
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
            PhaseChanged?.Invoke(phase);
        }
    }
}
