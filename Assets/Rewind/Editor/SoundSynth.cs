using System;
using System.Collections.Generic;

namespace Rewind.EditorTools
{
    /// <summary>
    /// Composes every sound in the game from scratch. Plain C#, no Unity types. The music is
    /// 16 seconds at 120 bpm in D minor, split into layers that play in lockstep.
    /// </summary>
    public static class SoundSynth
    {
        public const int Rate = 44100;
        const float LoopSeconds = 16f, Beat = 0.5f;

        // One chord per four seconds, as MIDI notes; the first is the bass.
        static readonly int[][] Chords =
        {
            new[] { 38, 57, 60, 64, 65 }, // D minor 9
            new[] { 34, 57, 58, 62, 65 }, // B flat major 7
            new[] { 41, 57, 60, 64, 67 }, // F major 9
            new[] { 36, 55, 60, 62, 67 }, // C sus2
        };

        public sealed class Sound
        {
            public readonly float[] Left, Right;
            public readonly bool Loops;
            readonly bool _wrap;

            public Sound(float seconds, bool loops)
            {
                Left = new float[(int)(seconds * Rate)];
                Right = new float[Left.Length];
                Loops = _wrap = loops;
            }

            /// <summary>Mixes a voice in. Loops wrap tails around, so there is no seam.</summary>
            public void Add(float at, float seconds, float pan, Func<float, float> wave)
            {
                int start = (int)(at * Rate), count = (int)(seconds * Rate);
                float l = MathF.Sqrt(0.5f * (1f - pan)), r = MathF.Sqrt(0.5f * (1f + pan));
                for (int i = 0; i < count; i++)
                {
                    int n = start + i;
                    if (_wrap) n %= Left.Length; else if (n >= Left.Length) break;
                    float t = i / (float)Rate, end = MathF.Min(1f, (count - i) / (0.01f * Rate));
                    float v = wave(t) * end;
                    Left[n] += v * l;
                    Right[n] += v * r;
                }
            }

            public Sound Reverb(float amount, float decay)
            {
                Smear(Left, amount, decay, 0);
                Smear(Right, amount, decay, 23);
                return this;
            }

            void Smear(float[] data, float amount, float decay, int spread)
            {
                int[] combs = { 1557, 1617, 1491, 1422, 1277, 1356 }, passes = { 225, 556 };
                var wet = new float[data.Length];
                foreach (int length in combs)
                {
                    var line = new float[length + spread];
                    float damp = 0f;
                    int p = 0;
                    for (int round = Loops ? 0 : 1; round < 2; round++) // loops: first round fills the tail
                    for (int i = 0; i < data.Length; i++)
                    {
                        float o = line[p];
                        damp += (o - damp) * 0.55f;
                        line[p] = data[i] + damp * decay;
                        p = (p + 1) % line.Length;
                        if (round == 1) wet[i] += o / combs.Length;
                    }
                }
                foreach (int length in passes)
                {
                    var line = new float[length + spread];
                    int p = 0;
                    for (int round = Loops ? 0 : 1; round < 2; round++)
                    for (int i = 0; i < data.Length; i++)
                    {
                        float o = line[p], v = wet[i] + o * 0.5f;
                        line[p] = v;
                        p = (p + 1) % line.Length;
                        if (round == 1) wet[i] = o - v * 0.5f;
                    }
                }
                for (int i = 0; i < data.Length; i++) data[i] += wet[i] * amount;
            }

            public Sound Normalize(float peak)
            {
                float max = 1e-6f;
                for (int i = 0; i < Left.Length; i++) max = MathF.Max(max, MathF.Max(MathF.Abs(Left[i]), MathF.Abs(Right[i])));
                for (int i = 0; i < Left.Length; i++) { Left[i] *= peak / max; Right[i] *= peak / max; }
                return this;
            }
        }

        public static Dictionary<string, Func<Sound>> All() => new Dictionary<string, Func<Sound>>
        {
            { "Music1_Pad", Pad }, { "Music2_Clock", Clock }, { "Music3_Arp", Arp }, { "Music4_Bells", Bells },
            // Browsers cannot play a sound backwards, so the web version switches to mirrored copies.
            { "Music1_PadBack", () => Backwards(Pad()) }, { "Music2_ClockBack", () => Backwards(Clock()) },
            { "Music3_ArpBack", () => Backwards(Arp()) }, { "Music4_BellsBack", () => Backwards(Bells()) },
            { "Tape", Tape }, { "Grab", Grab }, { "Release", Release }, { "Pass", Pass }, { "Shard", Shard },
            { "Perfect", Perfect }, { "Clutch", Clutch }, { "Empty", Empty }, { "Crash", Crash },
            { "LevelUp", LevelUp }, { "NewBest", NewBest }, { "Start", Start }, { "Click", Click }
        };

        static Sound Backwards(Sound sound)
        {
            Array.Reverse(sound.Left);
            Array.Reverse(sound.Right);
            return sound;
        }

        // ---- Voices ---------------------------------------------------------------------------

        static float Sin(float cycles) => MathF.Sin(2f * MathF.PI * cycles);
        static float Hz(float midi) => 440f * MathF.Pow(2f, (midi - 69f) / 12f);
        static Func<float, float> Noise(int seed)
        {
            var random = new Random(seed);
            return _ => (float)random.NextDouble() * 2f - 1f;
        }

        static Func<float, float> Pluck(float hz, float decay = 5f) => t =>
            Sin(hz * t + 0.35f * MathF.Exp(-9f * t) * Sin(2f * hz * t)) * MathF.Exp(-decay * t) * MathF.Min(1f, t * 400f);

        static Func<float, float> Bell(float hz, float decay = 2.2f) => t =>
            (Sin(hz * t + 0.28f * MathF.Exp(-4f * t) * Sin(3.5f * hz * t)) + 0.25f * Sin(2.01f * hz * t)) * MathF.Exp(-decay * t) * MathF.Min(1f, t * 600f);

        static Func<float, float> Warm(float hz, float length) => t =>
        {
            float sum = 0f, swell = MathF.Min(1f, t / 0.9f) * MathF.Min(1f, (length - t) / 1.4f);
            for (int n = 1; n <= 6; n++) sum += Sin(hz * n * t + n * 0.13f) / MathF.Pow(n, 1.9f);
            return sum * swell * (0.85f + 0.15f * Sin(0.25f * t));
        };

        // ---- Music layers ---------------------------------------------------------------------

        static Sound Pad()
        {
            var s = new Sound(LoopSeconds, true);
            for (int c = 0; c < 4; c++)
            {
                float at = c * 4f;
                const float length = 5.4f; // overlaps the next chord
                for (int n = 1; n < 5; n++)
                {
                    float hz = Hz(Chords[c][n]);
                    s.Add(at, length, -0.6f, Warm(hz * 0.9975f, length));
                    s.Add(at, length, 0.6f, Warm(hz * 1.0025f, length));
                }
                float bass = Hz(Chords[c][0]);
                s.Add(at, 4.3f, 0f, t => 1.9f * (Sin(bass * t) + 0.35f * Sin(2f * bass * t) + 0.15f * Sin(3f * bass * t))
                    * MathF.Min(1f, t / 0.05f) * MathF.Min(1f, (4.3f - t) / 0.35f));
            }
            return s.Reverb(0.8f, 0.82f).Normalize(0.5f);
        }

        /// <summary>A clock: tick on the beat, tock between, a heartbeat of a kick underneath.</summary>
        static Sound Clock()
        {
            var s = new Sound(LoopSeconds, true);
            int steps = (int)(LoopSeconds / Beat) * 2;
            for (int i = 0; i < steps; i++)
            {
                float at = i * Beat * 0.5f, hz = i % 2 == 0 ? 2350f : 1760f, gain = i % 4 == 0 ? 0.5f : i % 2 == 0 ? 0.36f : 0.22f;
                var noise = Noise(i);
                s.Add(at, 0.09f, i % 2 == 0 ? -0.35f : 0.35f, t => gain * (Sin(hz * t) * MathF.Exp(-85f * t) + 0.5f * noise(t) * MathF.Exp(-420f * t)));
                if (i % 8 == 0 || i % 16 == 11)
                    s.Add(at, 0.4f, 0f, t => 1.1f * Sin(46f * t + 2.2f * (1f - MathF.Exp(-32f * t))) * MathF.Exp(-9f * t));
                if (i % 8 == 4) // soft brushed backbeat
                {
                    float low = 0f;
                    s.Add(at, 0.22f, 0.1f, t => { float x = noise(t); low += (x - low) * 0.5f; return 0.28f * (x - low) * MathF.Exp(-22f * t); });
                }
            }
            return s.Reverb(0.22f, 0.6f).Normalize(0.5f);
        }

        static Sound Arp()
        {
            var s = new Sound(LoopSeconds, true);
            int[] order = { 1, 2, 4, 3, 2, 4, 1, 3 };
            int steps = (int)(LoopSeconds / (Beat * 0.5f));
            for (int i = 0; i < steps; i++)
            {
                if (i % 16 == 7 || i % 16 == 13) continue; // breaths
                int[] chord = Chords[i / 16];
                float hz = Hz(chord[order[i % 8]] + (i % 16 >= 8 ? 12 : 0)), gain = i % 4 == 0 ? 1f : 0.7f;
                for (int echo = 0; echo < 4; echo++) // ping-pong
                {
                    float g = gain * MathF.Pow(0.45f, echo), pan = echo == 0 ? 0f : echo % 2 == 1 ? -0.8f : 0.8f;
                    var voice = Pluck(hz, 6f);
                    s.Add(i * Beat * 0.5f + echo * Beat * 0.75f, 0.9f, pan, t => g * voice(t));
                }
            }
            return s.Reverb(0.35f, 0.75f).Normalize(0.42f);
        }

        static Sound Bells()
        {
            var s = new Sound(LoopSeconds, true);
            (float beat, int note)[] line =
            {
                (0, 81), (3, 84), (5, 86), (8, 82), (11, 86), (14, 89), (16, 88), (19, 84), (21, 81), (24, 86), (27, 84), (29, 79)
            };
            foreach (var (beat, note) in line)
            {
                s.Add(beat * Beat, 2.6f, -0.3f, Bell(Hz(note)));
                var echo = Bell(Hz(note));
                s.Add((beat + 1.5f) * Beat, 2.6f, 0.5f, t => 0.4f * echo(t));
            }
            return s.Reverb(0.7f, 0.84f).Normalize(0.36f);
        }

        /// <summary>Tape scrubbing over the head: played while rewinding.</summary>
        static Sound Tape()
        {
            var s = new Sound(2f, true);
            for (int side = -1; side <= 1; side += 2)
            {
                var noise = Noise(9 + side);
                float fast = 0f, slow = 0f;
                for (int warm = 0; warm < 500; warm++) { float x = noise(0); fast += (x - fast) * 0.35f; slow += (x - slow) * 0.04f; }
                s.Add(0f, 2f, side, t =>
                {
                    float x = noise(t);
                    fast += (x - fast) * 0.35f;
                    slow += (x - slow) * 0.04f;
                    return (fast - slow) * (0.6f + 0.4f * Sin(11f * t)) + 0.1f * Sin(660f * t + 0.5f * Sin(6f * t)) + 0.06f * Sin(990f * t + 0.4f * Sin(7f * t));
                });
            }
            return s.Normalize(0.5f);
        }

        // ---- Effects --------------------------------------------------------------------------

        static Sound Effect(float seconds, Action<Sound> build, float reverb, float peak)
        {
            var s = new Sound(seconds, false);
            build(s);
            return s.Reverb(reverb, 0.72f).Normalize(peak);
        }

        static Sound Grab() => Effect(0.35f, s =>
        {
            var noise = Noise(2);
            s.Add(0f, 0.2f, 0f, t => Sin(180f * t + 1700f * t * t) * MathF.Sin(MathF.PI * t / 0.2f));
            s.Add(0f, 0.2f, 0f, t => 0.35f * noise(t) * MathF.Pow(t / 0.2f, 2f)); // swells like a reversed cymbal
        }, 0.2f, 0.45f);

        static Sound Release() => Effect(0.45f, s =>
        {
            s.Add(0f, 0.3f, 0f, t => Sin(150f * t - 170f * t * t) * MathF.Exp(-11f * t));
            s.Add(0f, 0.05f, 0f, t => 0.5f * Sin(1760f * t) * MathF.Exp(-90f * t));
        }, 0.2f, 0.5f);

        static Sound Click() => Effect(0.12f, s =>
        {
            s.Add(0f, 0.05f, 0f, t => Sin(1175f * t) * MathF.Exp(-80f * t));
            s.Add(0f, 0.08f, 0f, t => 0.5f * Sin(392f * t) * MathF.Exp(-60f * t));
        }, 0.05f, 0.3f);

        static Sound Pass() => Effect(0.6f, s => s.Add(0f, 0.45f, 0f, Pluck(Hz(74), 9f)), 0.35f, 0.3f);

        static Sound Shard() => Effect(0.9f, s =>
        {
            s.Add(0f, 0.8f, -0.4f, Bell(Hz(81), 6f));
            s.Add(0.06f, 0.8f, 0.4f, Bell(Hz(86), 6f));
        }, 0.45f, 0.32f);

        static Sound Perfect() => Effect(1.1f, s =>
        {
            int[] notes = { 74, 77, 81, 86 };
            for (int i = 0; i < notes.Length; i++) s.Add(i * 0.055f, 0.9f, -0.6f + 0.4f * i, Bell(Hz(notes[i]), 4.5f));
        }, 0.5f, 0.4f);

        static Sound Clutch() => Effect(1.3f, s =>
        {
            s.Add(0f, 0.5f, 0f, t => 1.2f * Sin(55f * t + 1.6f * (1f - MathF.Exp(-25f * t))) * MathF.Exp(-7f * t));
            int[] notes = { 62, 69, 74, 77, 81 };
            for (int i = 0; i < notes.Length; i++) s.Add(0.03f, 1.1f, -0.7f + 0.35f * i, Bell(Hz(notes[i]), 3.5f));
        }, 0.6f, 0.5f);

        static Sound Empty() => Effect(0.6f, s =>
        {
            for (int n = 0; n < 2; n++)
                s.Add(n * 0.13f, 0.2f, 0f, t => MathF.Tanh(3f * Sin((92f - 14f * n) * t)) * MathF.Exp(-10f * t));
        }, 0.15f, 0.3f);

        static Sound Crash() => Effect(1.6f, s =>
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var noise = Noise(30 + side);
                float low = 0f;
                s.Add(0f, 0.9f, side * 0.8f, t => { low += (noise(t) - low) * (0.03f + 0.6f * MathF.Exp(-9f * t)); return 1.3f * low * MathF.Exp(-5f * t); });
            }
            s.Add(0f, 0.7f, 0f, t => 1.3f * Sin(70f * t - 28f * t * t) * MathF.Exp(-5f * t));
            var random = new Random(4);
            for (int i = 0; i < 14; i++) // glass
            {
                float hz = 1800f + 3800f * (float)random.NextDouble();
                s.Add(0.02f + 0.35f * (float)random.NextDouble(), 0.3f, (float)random.NextDouble() * 1.6f - 0.8f, t => 0.12f * Sin(hz * t) * MathF.Exp(-22f * t));
            }
        }, 0.6f, 0.75f);

        static Sound LevelUp() => Effect(0.9f, s =>
        {
            s.Add(0f, 0.5f, -0.3f, Pluck(Hz(69), 7f));
            s.Add(0.09f, 0.7f, 0.3f, Pluck(Hz(74), 6f));
        }, 0.5f, 0.34f);

        static Sound NewBest() => Effect(2.2f, s =>
        {
            int[] notes = { 62, 65, 69, 74, 77, 81 };
            for (int i = 0; i < notes.Length; i++) s.Add(i * 0.09f, 1.6f, -0.7f + 0.28f * i, Bell(Hz(notes[i]), 2.4f));
        }, 0.7f, 0.42f);

        static Sound Start() => Effect(0.8f, s =>
        {
            s.Add(0f, 0.5f, 0f, Pluck(Hz(62), 6f));
            s.Add(0f, 0.6f, 0f, Pluck(Hz(69), 6f));
        }, 0.5f, 0.35f);

        // ---- WAV ------------------------------------------------------------------------------

        public static byte[] ToWav(Sound s)
        {
            int bytes = s.Left.Length * 4;
            using var stream = new System.IO.MemoryStream(44 + bytes);
            using var w = new System.IO.BinaryWriter(stream);
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)2); w.Write(Rate); w.Write(Rate * 4); w.Write((short)4); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            for (int i = 0; i < s.Left.Length; i++)
            {
                w.Write((short)(Math.Clamp(s.Left[i], -1f, 1f) * 32767f));
                w.Write((short)(Math.Clamp(s.Right[i], -1f, 1f) * 32767f));
            }
            return stream.ToArray();
        }
    }
}
