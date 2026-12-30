using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// The soundtrack follows the run. Four layers play in lockstep: pad always, the clock once the
    /// first obstacle is cleared, arpeggio and bells as the multiplier grows. Playback speed is tied
    /// to the time rate, so the music winds down, plays truly backwards and spins up again.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        const float MusicVolume = 0.62f;
        static readonly int[] Scale = { -12, -9, -7, -5, -2, 0, 3, 5, 7, 10, 12 }; // minor pentatonic

        [SerializeField] GameManager _game;
        [SerializeField] AudioClip _music1_Pad, _music2_Clock, _music3_Arp, _music4_Bells, _tape;
        [SerializeField] AudioClip _music1_PadBack, _music2_ClockBack, _music3_ArpBack, _music4_BellsBack;
        [SerializeField] AudioClip _grab, _release, _pass, _shard, _perfect, _clutch, _empty, _crash, _levelUp, _newBest, _start, _click;

        /// <summary>Browsers have no negative pitch and no low-pass filter; there we use mirrored clips and volume.</summary>
        public static bool FullAudio = Application.platform != RuntimePlatform.WebGLPlayer;

        readonly AudioSource[] _layers = new AudioSource[4], _mirrored = new AudioSource[4];
        bool _backwards, _started;
        AudioSource _tapeLoop, _effects, _steps;
        AudioLowPassFilter _muffle;
        float _pitch = 1f;
        int _multiplier = 1;
        GamePhase _phase;

        void Awake()
        {
            // The filter must only affect the music, so that lives on its own object.
            var music = new GameObject("Music");
            music.transform.SetParent(transform, false);
            AudioClip[] clips = { _music1_Pad, _music2_Clock, _music3_Arp, _music4_Bells };
            for (int i = 0; i < clips.Length; i++) _layers[i] = Loop(music, clips[i]);
            if (FullAudio) _muffle = music.AddComponent<AudioLowPassFilter>();
            else
            {
                var reverse = new GameObject("Music Backwards");
                reverse.transform.SetParent(transform, false);
                AudioClip[] back = { _music1_PadBack, _music2_ClockBack, _music3_ArpBack, _music4_BellsBack };
                for (int i = 0; i < back.Length; i++) _mirrored[i] = Loop(reverse, back[i]);
            }
            _tapeLoop = Loop(gameObject, _tape);
            _effects = gameObject.AddComponent<AudioSource>();
            _steps = gameObject.AddComponent<AudioSource>();
            _effects.playOnAwake = _steps.playOnAwake = false;
        }

        void OnEnable()
        {
            _game.RunEventRaised += OnRunEvent;
            _game.PhaseChanged += OnPhase;
            UiButton.Clicked += OnClick;
        }

        void OnDisable()
        {
            _game.RunEventRaised -= OnRunEvent;
            _game.PhaseChanged -= OnPhase;
            UiButton.Clicked -= OnClick;
        }

        void OnClick() => _effects.PlayOneShot(_click);

        void OnPhase(GamePhase phase)
        {
            if (phase == GamePhase.Playing && _phase != GamePhase.Paused) _effects.PlayOneShot(_start);
            if (phase == GamePhase.Dead && (_game.IsNewBest || _game.ReachedMilestones.Count > 0)) _effects.PlayOneShot(_newBest);
            _phase = phase;
        }

        void OnRunEvent(RunEvents e)
        {
            if (_game.IsDemo) return;
            if ((e & RunEvents.RewindStarted) != 0) _effects.PlayOneShot(_grab);
            if ((e & RunEvents.RewindEnded) != 0) _effects.PlayOneShot(_release);
            if ((e & RunEvents.EnergyEmpty) != 0) _effects.PlayOneShot(_empty);
            if ((e & RunEvents.ShardCollected) != 0) _effects.PlayOneShot(_shard);
            if ((e & RunEvents.Clutch) != 0) _effects.PlayOneShot(_clutch);
            else if ((e & RunEvents.Perfect) != 0) _effects.PlayOneShot(_perfect);
            else if ((e & RunEvents.ObstaclePassed) != 0)
            {
                // Climbs the scale with the streak.
                int streak = Mathf.Clamp(_game.Run.Streak - 1, 0, Scale.Length - 1);
                _steps.pitch = Mathf.Pow(2f, Scale[streak] / 12f);
                _steps.PlayOneShot(_pass);
            }
            if ((e & RunEvents.Died) != 0) _effects.PlayOneShot(_crash);
        }

        /// <summary>Browsers load sounds in the background. The layers must start in the same frame to stay in time.</summary>
        bool StartMusic()
        {
            foreach (AudioSource s in _layers) if (s.clip.loadState != AudioDataLoadState.Loaded) return false;
            foreach (AudioSource s in _mirrored) if (s != null && s.clip.loadState != AudioDataLoadState.Loaded) return false;
            if (_tape.loadState != AudioDataLoadState.Loaded) return false;
            foreach (AudioSource s in _layers) s.Play();
            _tapeLoop.Play();
            return true;
        }

        void Update()
        {
            if (!_started && !(_started = StartMusic())) return;
            float dt = Time.unscaledDeltaTime;
            RunSimulation run = _game.Run;
            bool playing = _game.Phase == GamePhase.Playing;
            if (playing && run.Multiplier > _multiplier) _effects.PlayOneShot(_levelUp);
            _multiplier = run.Multiplier;

            Profile settings = SaveSystem.Profile;
            _effects.mute = _steps.mute = _tapeLoop.mute = settings.SoundOff;
            float rate = 1f, snap = 40f, brightness = 1f;
            switch (_game.Phase)
            {
                case GamePhase.Menu: brightness = 0.6f; break;
                case GamePhase.Paused: rate = 0f; snap = 6f; brightness = 0.3f; break;
                case GamePhase.Playing:
                    rate = run.Rate;
                    brightness = Mathf.Clamp01(0.35f + run.Energy * 2.6f); // the world dulls as energy runs out
                    break;
                case GamePhase.Dead: rate = 0f; snap = 3f; brightness = 0.25f; break; // tape stop
                case GamePhase.Returning: rate = -2.6f; break;
            }
            _pitch = Mathf.Lerp(_pitch, rate, 1f - Mathf.Exp(-snap * dt));
            float loudness = MusicVolume;
            if (FullAudio) _muffle.cutoffFrequency = Mathf.Lerp(_muffle.cutoffFrequency, 300f * Mathf.Pow(60f, brightness), 1f - Mathf.Exp(-8f * dt));
            else loudness *= Mathf.Lerp(0.35f, 1f, brightness);
            if (!FullAudio && _pitch < 0f != _backwards) TurnAround();

            for (int i = 0; i < _layers.Length; i++)
            {
                bool on = i == 0 || (playing && (i == 1 ? run.State.ObstaclesPassed > 0 : run.Multiplier >= (i == 2 ? 2 : 4)));
                _layers[i].pitch = FullAudio ? _pitch : Mathf.Max(0.02f, Mathf.Abs(_pitch));
                _layers[i].mute = settings.MusicOff;
                _layers[i].volume = Mathf.MoveTowards(_layers[i].volume, on ? loudness : 0f, dt * (on ? 0.6f : 1.2f));
            }

            float tape = playing || _game.Phase == GamePhase.Returning ? Mathf.Clamp01(-rate) : 0f;
            _tapeLoop.volume = Mathf.Lerp(_tapeLoop.volume, tape * 0.28f, 1f - Mathf.Exp(-25f * dt));
            _tapeLoop.pitch = 0.7f + 0.35f * Mathf.Abs(rate);
        }

        /// <summary>Swaps to the mirrored clips at the mirrored position, so the music carries on from the same note.</summary>
        void TurnAround()
        {
            _backwards = !_backwards;
            float position = _layers[0].time, length = _layers[0].clip.length;
            for (int i = 0; i < _layers.Length; i++)
            {
                AudioSource from = _layers[i], to = _mirrored[i];
                to.volume = from.volume;
                from.Pause();
                to.Play();
                to.time = Mathf.Clamp(length - position, 0f, to.clip.length - 0.01f);
                _layers[i] = to;
                _mirrored[i] = from;
            }
        }

        static AudioSource Loop(GameObject owner, AudioClip clip)
        {
            var source = owner.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.playOnAwake = false;
            return source;
        }
    }
}
