using System;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Loop 5 procedural audio synthesis: every sound and music
    /// loop is generated in code from fixed seeds — no external
    /// assets, deterministic across runs/platforms (unit-tested).
    /// Material families match the Godot original (blocks.gd
    /// MATERIAL_FAMILIES): earth, sand, stone, wood, plant, glass.
    /// Music styles match Godot settings: meadow (Meadow Light),
    /// pines (Deep Pines), shore (Open Shore).
    /// </summary>
    public static class AudioSynth
    {
        public const int SampleRate = 22050;
        public static readonly string[] Families =
            { "earth", "sand", "stone", "wood", "plant", "glass" };
        public static readonly string[] MusicStyles =
            { "meadow", "pines", "shore" };

        public static string StyleLabel(string style)
        {
            switch (style)
            {
                case "meadow": return "Meadow Light";
                case "pines": return "Deep Pines";
                case "shore": return "Open Shore";
                case "custom": return "My Music";
                case "off": return "Off";
                default: return style ?? "";
            }
        }

        // ---------------------------------------------------------- rng

        /// <summary>Deterministic xorshift32; same seed, same audio.</summary>
        public struct Rng
        {
            private uint _s;
            public Rng(uint seed) { _s = seed == 0 ? 0x9E3779B9u : seed; }
            public float Next() // -1..1
            {
                _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
                return (_s / 2147483648f) - 1f;
            }
            public float Range(float lo, float hi) =>
                lo + (Next() * 0.5f + 0.5f) * (hi - lo);
            public int Pick(int count) =>
                Mathf.Clamp((int)((Next() * 0.5f + 0.5f) * count),
                            0, count - 1);
        }

        private static uint SeedFor(string name)
        {
            uint h = 2166136261u;
            foreach (char c in name ?? "")
            {
                h ^= c;
                h *= 16777619u;
            }
            return h;
        }

        // ---------------------------------------------------------- sfx

        /// <summary>
        /// One SFX clip as raw samples. kind: hit|break|place|step
        /// (per family) or splash|ui_click|pop (family ignored).
        /// </summary>
        public static float[] SfxSamples(string kind, string family)
        {
            var rng = new Rng(SeedFor(kind + "_" + family));
            float seconds;
            switch (kind)
            {
                case "break": seconds = 0.42f; break;
                case "splash": seconds = 0.55f; break;
                case "place": seconds = 0.20f; break;
                case "pop": seconds = 0.16f; break;
                case "ui_click": seconds = 0.07f; break;
                case "step": seconds = 0.14f; break;
                default: seconds = 0.16f; break; // hit
            }
            int n = Mathf.RoundToInt(seconds * SampleRate);
            var buf = new float[n];

            // Per-family voice: noise colour (one-pole lowpass
            // coefficient), body tone pitch/decay, brightness.
            float lp, toneHz, toneGain, noiseGain, decay;
            switch (family)
            {
                case "stone": lp = 0.55f; toneHz = 420f; toneGain = 0.35f;
                              noiseGain = 0.8f; decay = 16f; break;
                case "wood":  lp = 0.30f; toneHz = 180f; toneGain = 0.7f;
                              noiseGain = 0.45f; decay = 13f; break;
                case "sand":  lp = 0.16f; toneHz = 90f; toneGain = 0.08f;
                              noiseGain = 0.9f; decay = 9f; break;
                case "plant": lp = 0.42f; toneHz = 300f; toneGain = 0.10f;
                              noiseGain = 0.75f; decay = 11f; break;
                case "glass": lp = 0.85f; toneHz = 2400f; toneGain = 0.55f;
                              noiseGain = 0.35f; decay = 10f; break;
                default:      lp = 0.12f; toneHz = 110f; toneGain = 0.45f;
                              noiseGain = 0.7f; decay = 12f; break; // earth
            }
            if (kind == "step") { noiseGain *= 0.45f; toneGain *= 0.4f; }
            if (kind == "place") { decay *= 0.8f; toneGain *= 1.15f; }
            if (kind == "hit") { decay *= 1.5f; }

            float filtered = 0f;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-decay * t);
                float attack = Mathf.Min(1f, t / 0.004f);
                float noise = rng.Next();
                filtered += lp * (noise - filtered);
                float sample;
                if (kind == "splash")
                {
                    // Filtered noise swell with droplet chirps.
                    float swell = Mathf.Sin(Mathf.PI *
                        Mathf.Clamp01(t / seconds));
                    filtered += 0.08f * (noise - filtered);
                    float drop = Mathf.Sin(2f * Mathf.PI *
                        (900f - 1400f * t) * t) *
                        Mathf.Exp(-30f * Mathf.Abs(t - 0.16f));
                    sample = (filtered * 1.6f * swell + drop * 0.25f) *
                             attack;
                }
                else if (kind == "ui_click")
                {
                    sample = Mathf.Sin(2f * Mathf.PI * 1250f * t) *
                             Mathf.Exp(-70f * t) * 0.5f * attack;
                }
                else if (kind == "pop")
                {
                    float f = 320f + 900f * Mathf.Clamp01(t / seconds);
                    phase += 2f * Mathf.PI * f / SampleRate;
                    sample = Mathf.Sin(phase) * env * 0.8f * attack;
                }
                else
                {
                    float tone = Mathf.Sin(2f * Mathf.PI * toneHz * t +
                        (family == "glass"
                            ? Mathf.Sin(2f * Mathf.PI * toneHz * 1.51f * t)
                            : 0f));
                    sample = (filtered * noiseGain * 1.8f +
                              tone * toneGain) * env * attack;
                    if (kind == "break")
                    {
                        // Debris: a few delayed smaller thuds.
                        for (int d = 1; d <= 3; d++)
                        {
                            float dt = t - d * 0.07f;
                            if (dt > 0f)
                                sample += filtered * 0.5f *
                                          Mathf.Exp(-18f * dt);
                        }
                    }
                }
                buf[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }
            // Click-free ends.
            int fade = Mathf.Min(n / 4, 128);
            for (int i = 0; i < fade; i++)
            {
                float g = i / (float)fade;
                buf[i] *= g;
                buf[n - 1 - i] *= g;
            }
            return buf;
        }

        public static AudioClip SfxClip(string kind, string family)
        {
            float[] samples = SfxSamples(kind, family);
            var clip = AudioClip.Create(kind + "_" + family,
                samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // ---------------------------------------------------------- music

        /// <summary>
        /// Seamless procedural music loop (mono). Note tails wrap
        /// around the loop point, so start/end join without a click
        /// or gap. Deterministic per style.
        /// </summary>
        public static float[] MusicSamples(string style)
        {
            // style: root midi, mode scale, tempo, bars, brightness
            int root; int[] scale; float bpm; int bars; float bright;
            int[][] chords;
            switch (style)
            {
                case "pines": // A minor, slow, low
                    root = 45; bpm = 56f; bars = 4; bright = 0.35f;
                    scale = new[] { 0, 2, 3, 5, 7, 8, 10 };
                    chords = new[]
                    {
                        new[] { 0, 3, 7 }, new[] { -4, 0, 3 },
                        new[] { -2, 2, 5 }, new[] { -5, -1, 2 },
                    };
                    break;
                case "shore": // F major, sparse, airy
                    root = 53; bpm = 64f; bars = 4; bright = 0.55f;
                    scale = new[] { 0, 2, 4, 5, 7, 9, 11 };
                    chords = new[]
                    {
                        new[] { 0, 4, 7 }, new[] { 5, 9, 12 },
                        new[] { -3, 0, 4 }, new[] { -5, -1, 2 },
                    };
                    break;
                default: // meadow: C major, bright pluck
                    root = 48; bpm = 72f; bars = 4; bright = 0.8f;
                    scale = new[] { 0, 2, 4, 7, 9 };
                    chords = new[]
                    {
                        new[] { 0, 4, 7 }, new[] { 5, 9, 12 },
                        new[] { 7, 11, 14 }, new[] { 9, 12, 16 },
                    };
                    break;
            }
            float beat = 60f / bpm;
            float totalSeconds = beat * 4f * bars;
            int n = Mathf.RoundToInt(totalSeconds * SampleRate);
            var buf = new float[n];
            var rng = new Rng(SeedFor("music_" + style));

            void AddNote(float startSec, float freq, float seconds,
                         float gain, float decay, float harmonic)
            {
                int start = Mathf.RoundToInt(startSec * SampleRate);
                int len = Mathf.RoundToInt(seconds * SampleRate);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)SampleRate;
                    float env = Mathf.Min(1f, t / 0.01f) *
                                Mathf.Exp(-decay * t);
                    float s = Mathf.Sin(2f * Mathf.PI * freq * t) +
                              harmonic *
                              Mathf.Sin(4f * Mathf.PI * freq * t);
                    // Wrap: tails crossing the loop point fold back
                    // to the start, keeping the join seamless.
                    buf[(start + i) % n] += s * env * gain;
                }
            }
            float Freq(int midi) =>
                440f * Mathf.Pow(2f, (midi - 69) / 12f);

            for (int bar = 0; bar < bars; bar++)
            {
                int[] chord = chords[bar % chords.Length];
                float barStart = bar * 4f * beat;
                // Pad: whole-bar soft triad.
                foreach (int semi in chord)
                    AddNote(barStart, Freq(root + 12 + semi), 4f * beat,
                            0.055f, 0.35f, 0.15f * bright);
                // Bass on beats 1 and 3.
                AddNote(barStart, Freq(root + chord[0]), 2f * beat,
                        0.16f, 1.1f, 0.1f);
                AddNote(barStart + 2f * beat, Freq(root + chord[0] + 7),
                        2f * beat, 0.11f, 1.1f, 0.1f);
                // Melody: eighth-note plucks on the scale, rests
                // included; deterministic walk.
                int degree = 4 + rng.Pick(3);
                for (int step = 0; step < 8; step++)
                {
                    if (rng.Next() < -0.25f) continue; // rest
                    degree = Mathf.Clamp(
                        degree + rng.Pick(5) - 2, 0, scale.Length + 4);
                    int semi = scale[degree % scale.Length] +
                               12 * (degree / scale.Length);
                    AddNote(barStart + step * 0.5f * beat,
                            Freq(root + 24 + semi), 1.4f * beat,
                            0.13f * (0.5f + bright), 2.6f,
                            0.35f * bright);
                }
            }
            if (style == "shore")
            {
                // Wave wash: slow filtered-noise swells, wrapped.
                float filtered = 0f;
                var wash = new float[n];
                for (int i = 0; i < n; i++)
                {
                    filtered += 0.02f * (rng.Next() - filtered);
                    wash[i] = filtered;
                }
                // Crossfade the wash ends for a seamless join.
                int fade = SampleRate / 2;
                for (int i = 0; i < fade; i++)
                {
                    float g = i / (float)fade;
                    float head = wash[i], tail = wash[n - fade + i];
                    wash[i] = head * g + tail * (1f - g);
                    wash[n - fade + i] = tail * g + head * (1f - g);
                }
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SampleRate;
                    float swell = 0.5f + 0.5f * Mathf.Sin(
                        2f * Mathf.PI * t / (4f * beat) - Mathf.PI / 2f);
                    buf[i] += wash[i] * 0.35f * swell;
                }
            }
            // Normalize to a safe peak.
            float peak = 0f;
            foreach (float s in buf) peak = Mathf.Max(peak, Mathf.Abs(s));
            if (peak > 0.001f)
            {
                float g = 0.72f / peak;
                for (int i = 0; i < n; i++) buf[i] *= g;
            }
            return buf;
        }

        public static AudioClip MusicClip(string style)
        {
            float[] samples = MusicSamples(style);
            var clip = AudioClip.Create("music_" + style,
                samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
