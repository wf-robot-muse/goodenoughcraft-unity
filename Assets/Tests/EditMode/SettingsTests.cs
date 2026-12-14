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
    }
}
