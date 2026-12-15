using NUnit.Framework;
using UnityEngine;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    /// <summary>
    /// Loop 5 Juice + Audio: synthesis determinism/bounds, music
    /// loops, material families, settings mute wiring, pool and
    /// swing logic, audio hook counters (integration).
    /// </summary>
    public sealed class Loop5Tests
    {
        [Test]
        public void MaterialFamiliesMatchGodotParity()
        {
            Assert.AreEqual("earth", Blocks.MaterialFamily(Blocks.Grass));
            Assert.AreEqual("earth", Blocks.MaterialFamily(Blocks.Dirt));
            Assert.AreEqual("earth", Blocks.MaterialFamily(Blocks.SnowGrass));
            Assert.AreEqual("sand", Blocks.MaterialFamily(Blocks.Sand));
            Assert.AreEqual("stone", Blocks.MaterialFamily(Blocks.Stone));
            Assert.AreEqual("stone", Blocks.MaterialFamily(Blocks.Cobble));
            Assert.AreEqual("stone", Blocks.MaterialFamily(Blocks.Brick));
            Assert.AreEqual("stone", Blocks.MaterialFamily(Blocks.GoldOre));
            Assert.AreEqual("wood", Blocks.MaterialFamily(Blocks.Log));
            Assert.AreEqual("wood", Blocks.MaterialFamily(Blocks.Planks));
            Assert.AreEqual("plant", Blocks.MaterialFamily(Blocks.Leaves));
            Assert.AreEqual("plant", Blocks.MaterialFamily(Blocks.Cactus));
            Assert.AreEqual("glass", Blocks.MaterialFamily(Blocks.Glass));
        }

        [Test]
        public void SfxSynthesisDeterministicAndBounded()
        {
            foreach (string kind in new[]
                     { "hit", "break", "place", "step" })
            foreach (string family in AudioSynth.Families)
            {
                float[] a = AudioSynth.SfxSamples(kind, family);
                float[] b = AudioSynth.SfxSamples(kind, family);
                Assert.AreEqual(a.Length, b.Length, kind + family);
                float peak = 0f;
                for (int i = 0; i < a.Length; i++)
                {
                    Assert.AreEqual(a[i], b[i], 0f,
                        "deterministic " + kind + "_" + family);
                    peak = Mathf.Max(peak, Mathf.Abs(a[i]));
                }
                Assert.Greater(peak, 0.05f, kind + "_" + family +
                               " audible");
                Assert.LessOrEqual(peak, 0.95f, kind + "_" + family);
                Assert.AreEqual(0f, a[0], 0.001f, "click-free start");
                Assert.AreEqual(0f, a[a.Length - 1], 0.001f,
                                "click-free end");
            }
            foreach (string kind in new[] { "splash", "ui_click", "pop" })
            {
                float[] a = AudioSynth.SfxSamples(kind, "earth");
                Assert.Greater(a.Length, 1000, kind);
            }
        }

        [Test]
        public void SfxFamiliesSoundDifferent()
        {
            float[] stone = AudioSynth.SfxSamples("hit", "stone");
            float[] earth = AudioSynth.SfxSamples("hit", "earth");
            float[] glass = AudioSynth.SfxSamples("hit", "glass");
            float diffSE = 0f, diffSG = 0f;
            int n = Mathf.Min(stone.Length,
                              Mathf.Min(earth.Length, glass.Length));
            for (int i = 0; i < n; i++)
            {
                diffSE += Mathf.Abs(stone[i] - earth[i]);
                diffSG += Mathf.Abs(stone[i] - glass[i]);
            }
            Assert.Greater(diffSE, 1f);
            Assert.Greater(diffSG, 1f);
        }

        [Test]
        public void MusicLoopsDeterministicDistinctAndSeamless()
        {
            var loops = new System.Collections.Generic.Dictionary<
                string, float[]>();
            foreach (string style in AudioSynth.MusicStyles)
            {
                float[] a = AudioSynth.MusicSamples(style);
                float[] b = AudioSynth.MusicSamples(style);
                loops[style] = a;
                Assert.AreEqual(a.Length, b.Length, style);
                float peak = 0f;
                for (int i = 0; i < a.Length; i += 7)
                {
                    Assert.AreEqual(a[i], b[i], 0f,
                                    "deterministic " + style);
                    peak = Mathf.Max(peak, Mathf.Abs(a[i]));
                }
                Assert.Greater(peak, 0.3f, style + " audible");
                Assert.LessOrEqual(peak, 0.75f, style + " headroom");
                // Seamless join: last->first step no bigger than
                // typical in-loop steps (tails wrap).
                float join = Mathf.Abs(a[0] - a[a.Length - 1]);
                Assert.Less(join, 0.25f, style + " loop join");
                // Length is whole bars at the style tempo.
                float seconds = a.Length / (float)AudioSynth.SampleRate;
                Assert.Greater(seconds, 10f, style + " loop length");
                Assert.Less(seconds, 25f, style + " loop length");
            }
            // Styles differ from each other.
            float diff = 0f;
            int n = Mathf.Min(loops["meadow"].Length,
                              loops["pines"].Length);
            for (int i = 0; i < n; i += 11)
                diff += Mathf.Abs(loops["meadow"][i] -
                                  loops["pines"][i]);
            Assert.Greater(diff, 10f);
            Assert.AreEqual("Meadow Light",
                            AudioSynth.StyleLabel("meadow"));
            Assert.AreEqual("Deep Pines",
                            AudioSynth.StyleLabel("pines"));
            Assert.AreEqual("Open Shore",
                            AudioSynth.StyleLabel("shore"));
            Assert.AreEqual("My Music",
                            AudioSynth.StyleLabel("custom"));
        }

        [Test]
        public void AudioSettingsMuteDefaultsAndWiring()
        {
            var settings = new GameSettings();
            Assert.IsFalse(settings.musicMuted);
            Assert.IsFalse(settings.sfxMuted);

            var go = new GameObject("AudioTest");
            try
            {
                var audio = go.AddComponent<GameAudio>();
                audio.Init();
                settings.musicVolume = 0.5f;
                settings.sfxVolume = 0.4f;
                audio.ApplySettings(settings);
                Assert.AreEqual(0.45f, audio.MusicVolumeApplied, 0.001f);
                Assert.AreEqual(0.4f, audio.SfxVolumeApplied, 0.001f);
                settings.musicMuted = true;
                settings.sfxMuted = true;
                audio.ApplySettings(settings);
                Assert.AreEqual(0f, audio.MusicVolumeApplied, 0.001f);
                Assert.AreEqual(0f, audio.SfxVolumeApplied, 0.001f);
                // Hook counters fire even muted/headless.
                int before = audio.SfxCallCount;
                audio.PlayBlockSfx("break", Blocks.Stone);
                audio.PlayBlockSfx("place", Blocks.Planks);
                audio.PlayUiClick();
                audio.PlaySplash();
                Assert.AreEqual(before + 4, audio.SfxCallCount);
                Assert.AreEqual("splash_earth", audio.LastSfx);
                // Style off / unlock state machine.
                settings.musicStyle = "off";
                audio.ApplySettings(settings);
                audio.Unlock();
                Assert.IsTrue(audio.Unlocked);
                Assert.AreEqual("off", audio.MusicState);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MyMusicExtensionValidation()
        {
            Assert.AreEqual(AudioType.MPEG,
                            GameAudio.AudioTypeFor("a/b/song.mp3"));
            Assert.AreEqual(AudioType.OGGVORBIS,
                            GameAudio.AudioTypeFor("song.OGG"));
            Assert.AreEqual(AudioType.WAV,
                            GameAudio.AudioTypeFor("song.wav"));
            Assert.AreEqual(AudioType.UNKNOWN,
                            GameAudio.AudioTypeFor("song.flac"));
            Assert.AreEqual(AudioType.UNKNOWN,
                            GameAudio.AudioTypeFor(""));
            Assert.AreEqual(AudioType.UNKNOWN,
                            GameAudio.AudioTypeFor(null));
        }

        [Test]
        public void RingPoolWraps()
        {
            var pool = new JuiceFx.RingPool(3);
            Assert.AreEqual(0, pool.Next());
            Assert.AreEqual(1, pool.Next());
            Assert.AreEqual(2, pool.Next());
            Assert.AreEqual(0, pool.Next());
            Assert.AreEqual(3, pool.Capacity);
        }

        [Test]
        public void SwingCurveChopsAndReturns()
        {
            Assert.AreEqual(0f, BlockInteractor.SwingAngle(0f), 0.001f);
            Assert.AreEqual(-58f, BlockInteractor.SwingAngle(0.5f),
                            0.001f);
            Assert.AreEqual(0f, BlockInteractor.SwingAngle(1f), 0.001f);
            Assert.Less(BlockInteractor.SwingAngle(0.25f), -30f);
            // Held-block alpha preserved through Loop 5.
            Assert.AreEqual(0.60f, BlockInteractor.HeldBlockAlpha);
        }

        // Regression 2026-12-15 (Wade: no sound at all): counters
        // proved hooks fired, not audible output. Runtime
        // AudioClip.Create/SetData is only partially supported on
        // WebGL; clips must exist as baked Resources assets with
        // non-silent sample data in the shipped format.
        [Test]
        public void BakedClipsExistAndAreAudible()
        {
            var keys = new System.Collections.Generic.List<string>();
            foreach (string kind in new[]
                     { "hit", "break", "place", "step" })
            foreach (string family in AudioSynth.Families)
                keys.Add(kind + "_" + family);
            keys.Add("splash_earth");
            keys.Add("ui_click_earth");
            keys.Add("pop_earth");
            foreach (string style in AudioSynth.MusicStyles)
                keys.Add("music_" + style);
            Assert.AreEqual(30, keys.Count);
            foreach (string key in keys)
            {
                AudioClip clip =
                    Resources.Load<AudioClip>("Audio/" + key);
                Assert.IsNotNull(clip, "baked clip Audio/" + key);
                Assert.Greater(clip.length, 0.03f, key + " length");
                Assert.Greater(clip.samples, 100, key + " samples");
                var data = new float[clip.samples * clip.channels];
                Assert.IsTrue(clip.GetData(data, 0),
                              key + " GetData");
                double sumSq = 0;
                float peak = 0f;
                foreach (float s in data)
                {
                    sumSq += (double)s * s;
                    peak = Mathf.Max(peak, Mathf.Abs(s));
                }
                double rms = System.Math.Sqrt(sumSq / data.Length);
                Assert.Greater(rms, 0.005, key + " RMS audible");
                Assert.Greater(peak, 0.05f, key + " peak audible");
            }
        }

        [Test]
        public void DefaultVolumesAudibleAndUnmuted()
        {
            var settings = new GameSettings();
            Assert.Greater(settings.musicVolume, 0.1f);
            Assert.Greater(settings.sfxVolume, 0.1f);
            Assert.IsFalse(settings.musicMuted);
            Assert.IsFalse(settings.sfxMuted);
            Assert.AreEqual("meadow", settings.musicStyle);
            // Every synth kind incl. splash/ui/pop has real RMS.
            foreach (string kind in new[]
                     { "splash", "ui_click", "pop" })
            {
                float[] a = AudioSynth.SfxSamples(kind, "earth");
                double sumSq = 0;
                foreach (float s in a) sumSq += (double)s * s;
                Assert.Greater(
                    System.Math.Sqrt(sumSq / a.Length), 0.01,
                    kind + " RMS");
            }
        }

        [Test]
        public void JuiceCountersFireHeadless()
        {
            var go = new GameObject("JuiceTest");
            try
            {
                var juice = go.AddComponent<JuiceFx>();
                juice.Init();
                juice.Burst(Vector3.zero, Blocks.Grass, 10);
                juice.PopOut(Vector3.zero, Blocks.Stone);
                juice.PlaceSettle(Vector3.zero, Blocks.Planks);
                juice.Splash(Vector3.zero);
                Assert.AreEqual(2, juice.BurstCount);
                Assert.AreEqual(1, juice.PopCount);
                Assert.AreEqual(1, juice.SettleCount);
                Assert.Greater(juice.ParticlesEmitted, 30);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
        // Wade 2026-12-15: walking footsteps removed; jump/
        // landing sounds kept. No footstep hook may exist, and
        // the landing thud path (step_earth via PlaySfx) fires.
        [Test]
        public void NoFootstepHooksLandingKept()
        {
            Assert.IsNull(typeof(GameAudio).GetMethod("PlayStep"),
                "PlayStep must not exist");
            Assert.IsNull(typeof(PlayerController).GetField("OnStep"),
                "OnStep hook must not exist");
            Assert.IsNotNull(
                typeof(PlayerController).GetField("OnLanded"),
                "landing hook kept");
            Assert.IsNotNull(
                typeof(PlayerController).GetField("OnSplash"),
                "splash hook kept");
            var go = new GameObject("LandingAudioTest");
            try
            {
                var audio = go.AddComponent<GameAudio>();
                audio.Init();
                audio.ApplySettings(new GameSettings());
                int before = audio.SfxCallCount;
                // GameApp.OnLanded wiring: step_earth thud.
                audio.PlaySfx("step", "earth", 1.0f);
                Assert.AreEqual(before + 1, audio.SfxCallCount);
                Assert.AreEqual("step_earth", audio.LastSfx);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

    }
}
