using NUnit.Framework;
using GoodEnoughCraft;

namespace GoodEnoughCraft.Tests
{
    public sealed class SettingsTests
    {
        [Test]
        public void SaveClampsOutOfRangeValues()
        {
            Settings.MasterVolume = 7f;
            Settings.QualityLevel = 99;
            Settings.Save();
            Settings.Load();

            Assert.AreEqual(1f, Settings.MasterVolume);
            Assert.AreEqual(5, Settings.QualityLevel);
        }
    }
}
