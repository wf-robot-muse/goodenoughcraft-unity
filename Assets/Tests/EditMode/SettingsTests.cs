using NUnit.Framework;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    public sealed class SettingsTests
    {
        [Test]
        public void ValidateClampsOutOfRangeValues()
        {
            var settings = new GameSettings
            {
                musicVolume = 7f,
                sfxVolume = -2f,
                menuTextScale = 99f,
                mouseSensitivity = float.NaN,
                musicStyle = "bogus",
                targetMarking = "bogus",
                syncFolder = new string('x', 5000),
            };
            settings.Validate();
            Assert.AreEqual(1f, settings.musicVolume);
            Assert.AreEqual(0f, settings.sfxVolume);
            Assert.AreEqual(1.6f, settings.menuTextScale);
            Assert.AreEqual(0.12f, settings.mouseSensitivity);
            Assert.AreEqual("meadow", settings.musicStyle);
            Assert.AreEqual("auto", settings.targetMarking);
            Assert.AreEqual(1024, settings.syncFolder.Length);
        }

        [Test]
        public void DefaultsMatchGodotParity()
        {
            var settings = new GameSettings();
            Assert.AreEqual(0.7f, settings.musicVolume);
            Assert.AreEqual(0.9f, settings.sfxVolume);
            Assert.IsFalse(settings.dayNightCycle); // permanent noon default
            Assert.IsFalse(settings.leftHanded);
            Assert.IsTrue(settings.AutoJumpEffective(touchAvailable: true));
            Assert.IsFalse(settings.AutoJumpEffective(touchAvailable: false));
        }

        [Test]
        public void GraphicsQualityDefaultsAndValidation()
        {
            var settings = new GameSettings();
            Assert.AreEqual("auto", settings.graphicsQuality);
            Assert.IsTrue(settings.shadowsEnabled);
            settings.graphicsQuality = "ultra-bogus";
            settings.Validate();
            Assert.AreEqual("auto", settings.graphicsQuality);
            settings.graphicsQuality = "low";
            settings.Validate();
            Assert.AreEqual("low", settings.graphicsQuality);
            // Explicit tier wins over form-factor auto detection.
            Assert.AreEqual("low", RenderQuality.EffectiveTier(settings));
            settings.graphicsQuality = "high";
            Assert.AreEqual("high", RenderQuality.EffectiveTier(settings));
        }
        // Regression 2026-12-15 (Wade: phone hot in Safari and
        // Chrome): landscape iPhone WebGL (device pixels) was
        // classified desktop and ran the HIGH tier on auto.
        [Test]
        public void AutoTierDetectsLandscapePhone()
        {
            var auto = new GameSettings();
            // iPhone landscape, device pixels, touch, WebGL.
            Assert.AreEqual("balanced", RenderQuality.TierFor(
                auto, false, true, 2556, 1179, 460f));
            // iPhone portrait.
            Assert.AreEqual("balanced", RenderQuality.TierFor(
                auto, false, true, 1179, 2556, 460f));
            // CSS-pixel canvas phone.
            Assert.AreEqual("balanced", RenderQuality.TierFor(
                auto, false, true, 852, 393, 0f));
            // Native mobile platform always phone tier on auto.
            Assert.AreEqual("balanced", RenderQuality.TierFor(
                auto, true, true, 2400, 1080, 420f));
            // Desktop, no touch.
            Assert.AreEqual("high", RenderQuality.TierFor(
                auto, false, false, 1920, 1080, 96f));
            // Touch desktop/laptop: physical short side is large.
            Assert.AreEqual("high", RenderQuality.TierFor(
                auto, false, true, 1920, 1080, 96f));
            // Tablet (iPad-class dpi/short side) stays high.
            Assert.AreEqual("high", RenderQuality.TierFor(
                auto, false, true, 2388, 1668, 264f));
            // Explicit choice still wins on a phone.
            auto.graphicsQuality = "high";
            Assert.AreEqual("high", RenderQuality.TierFor(
                auto, false, true, 2556, 1179, 460f));
        }

        [Test]
        public void BalancedProfileTrimsPhoneLoad()
        {
            var b = RenderQuality.ProfileFor("balanced");
            var h = RenderQuality.ProfileFor("high");
            Assert.Less(b.RenderScale, h.RenderScale);
            Assert.AreEqual(0.80f, b.RenderScale, 0.001f);
            Assert.AreEqual(1, b.Msaa);
            Assert.Less(b.ShadowmapResolution,
                        h.ShadowmapResolution);
            Assert.Less(b.ShadowCascades, h.ShadowCascades);
            Assert.Less(b.ShadowDistance, h.ShadowDistance);
            Assert.IsTrue(b.Ssao);
            Assert.IsTrue(b.SsaoDownsample);
            Assert.IsFalse(b.Bloom);
            Assert.Less(b.StreamingBudgetMs, h.StreamingBudgetMs);
            Assert.Less(b.StreamingMaxBuilds, h.StreamingMaxBuilds);
            Assert.Less(b.ParticleScale, 1f);
            var low = RenderQuality.ProfileFor("low");
            Assert.IsFalse(low.Ssao);
            Assert.IsFalse(low.Bloom);
            Assert.Less(low.RenderScale, b.RenderScale);
        }

    }
}
