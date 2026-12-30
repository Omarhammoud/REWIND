using System;
using Rewind.Core;
using UnityEngine;

namespace Rewind.Game
{
    /// <summary>
    /// All sound is synthesised at start-up, no asset files. The music loop's playback speed is
    /// tied to the time rate, so it winds down, plays truly backwards, and spins up again.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        const int SampleRate = 44100;

        [SerializeField] GameManager _game;

        AudioSource _music, _tape, _effects;
        AudioClip _grab, _release, _pass, _crash;

        void Awake()
        {
            _music = Loop(MusicLoop(), 0.5f);
            _tape = Loop(TapeLoop(), 0f);
            _effects = gameObject.AddComponent<AudioSource>();
            _effects.playOnAwake = false;
            // Rising sweep into the rewind, falling thump out of it.
            _grab = Clip("Grab", 0.16f, (t, n) => Sine(220f * t + 1500f * t * t) * Mathf.Sin(Mathf.PI * n) * 0.35f);
            _release = Clip("Release", 0.2f, (t, n) => Sine(170f * t - 260f * t * t) * Decay(n, 5f) * 0.5f);
            _pass = Clip("Pass", 0.35f, (t, n) => (Sine(880f * t) + 0.4f * Sine(1760f * t)) * Decay(n, 7f) * 0.22f);
            var rng = new System.Random(3);
            float low = 0f;
            _crash = Clip("Crash", 0.7f, (t, n) =>
            {
                low += ((float)rng.NextDouble() * 2f - 1f - low) * Mathf.Lerp(0.6f, 0.03f, n);
                return low * Decay(n, 5f) * 0.8f + Sine(75f * t - 30f * t * t) * Decay(n, 4f) * 0.7f;
            });
        }

        void OnEnable() => _game.RunEventRaised += OnRunEvent;
        void OnDisable() => _game.RunEventRaised -= OnRunEvent;

        void OnRunEvent(RunEvents e)
        {
            if ((e & RunEvents.RewindStarted) != 0) _effects.PlayOneShot(_grab);
            if ((e & RunEvents.RewindEnded) != 0) _effects.PlayOneShot(_release);
            if ((e & RunEvents.GatePassed) != 0) _effects.PlayOneShot(_pass);
            if ((e & RunEvents.Died) != 0) _effects.PlayOneShot(_crash);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float rate = 1f, volume = 0.5f, snap = 40f;
            switch (_game.Phase)
            {
                case GamePhase.Ready: volume = 0.3f; break;
                case GamePhase.Playing: rate = _game.Run.Rate; break;
                case GamePhase.Dead: rate = 0f; volume = 0.25f; snap = 3f; break; // tape stop
                case GamePhase.Returning: rate = -2.6f; break;
            }
            float blend = 1f - Mathf.Exp(-snap * dt);
            _music.pitch = Mathf.Lerp(_music.pitch, rate, blend);
            _music.volume = Mathf.Lerp(_music.volume, volume, 1f - Mathf.Exp(-8f * dt));
            float tape = Mathf.Clamp01(-rate);
            _tape.volume = Mathf.Lerp(_tape.volume, tape * 0.22f, 1f - Mathf.Exp(-25f * dt));
            _tape.pitch = 0.7f + 0.35f * Mathf.Abs(rate);
        }

        AudioSource Loop(AudioClip clip, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.Play();
            return source;
        }

        static float Sine(float cycles) => Mathf.Sin(2f * Mathf.PI * cycles);
        static float Decay(float n, float k) => Mathf.Exp(-k * n) * (1f - n);

        static AudioClip Clip(string name, float seconds, Func<float, float, float> wave)
        {
            var data = new float[(int)(seconds * SampleRate)];
            for (int i = 0; i < data.Length; i++) data[i] = wave(i / (float)SampleRate, i / (float)data.Length);
            return Create(name, data);
        }

        static AudioClip Create(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Eight-second loop: drone, soft pulse and a sparse plucked figure. Tails wrap around.</summary>
        static AudioClip MusicLoop()
        {
            const float seconds = 8f;
            var data = new float[(int)(seconds * SampleRate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                // Whole numbers of cycles in 8 s keep the loop seamless.
                float swell = 0.75f + 0.25f * Sine(t / 4f);
                data[i] = (0.16f * Sine(55f * t) + 0.09f * Sine(110.125f * t) + 0.05f * Sine(164.875f * t)) * swell;
            }
            int[] scale = { 0, 3, 7, 10, 12, 15 };
            int[] figure = { 0, -1, 2, -1, 4, -1, 3, 2, -1, 1, -1, 2, 5, -1, 3, -1, 0, -1, 2, -1, 4, 3, -1, 2, -1, 5, -1, 4, 2, -1, 1, -1 };
            for (int step = 0; step < figure.Length; step++)
            {
                int at = step * data.Length / figure.Length;
                if (step % 4 == 0) Add(data, at, 0.3f, 14f, (t, _) => 0.4f * Sine(48f * t + 1.6f * (1f - Mathf.Exp(-30f * t))));
                if (figure[step] < 0) continue;
                float hz = 220f * Mathf.Pow(2f, scale[figure[step]] / 12f);
                Add(data, at, 1.4f, 4.5f, (t, _) => 0.09f * (Sine(hz * t) + 0.3f * Sine(2f * hz * t)));
            }
            return Create("Music", data);
        }

        static void Add(float[] data, int at, float seconds, float decay, Func<float, float, float> wave)
        {
            int length = (int)(seconds * SampleRate);
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)SampleRate;
                float envelope = Mathf.Min(1f, t * 250f) * Mathf.Exp(-decay * t) * (1f - i / (float)length);
                data[(at + i) % data.Length] += wave(t, 0f) * envelope;
            }
        }

        /// <summary>Fluttering filtered noise: tape running over a head.</summary>
        static AudioClip TapeLoop()
        {
            var data = new float[SampleRate * 2];
            var rng = new System.Random(9);
            float fast = 0f, slow = 0f;
            for (int pass = 0; pass < 2; pass++) // second pass starts from settled filters
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate, noise = (float)rng.NextDouble() * 2f - 1f;
                fast += (noise - fast) * 0.35f;
                slow += (noise - slow) * 0.04f;
                data[i] = (fast - slow) * (0.6f + 0.4f * Sine(11f * t)) + 0.12f * Sine(660f * t + 0.5f * Sine(6f * t));
            }
            return Create("Tape", data);
        }
    }
}
