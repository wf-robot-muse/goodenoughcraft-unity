using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Minimal game shell: owns pause state and settings persistence.
    /// Every game built on this foundation replaces the placeholder
    /// behaviour here, keeping the pause/settings/save seams.
    /// </summary>
    public sealed class GameShell : MonoBehaviour
    {
        public static GameShell Instance { get; private set; }

        public bool IsPaused { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            Settings.Load();
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        private void OnApplicationQuit()
        {
            Settings.Save();
        }
    }
}
