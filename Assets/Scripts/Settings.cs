using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Player settings persisted via PlayerPrefs.
    /// Values are validated on load: persisted data is untrusted input.
    /// </summary>
    public static class Settings
    {
        private const string VolumeKey = "settings.masterVolume";
        private const string QualityKey = "settings.qualityLevel";

        public static float MasterVolume { get; set; } = 1f;
        public static int QualityLevel { get; set; } = 2;

        public static void Load()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            QualityLevel = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, 2), 0, 5);
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(MasterVolume));
            PlayerPrefs.SetInt(QualityKey, Mathf.Clamp(QualityLevel, 0, 5));
            PlayerPrefs.Save();
        }
    }
}
