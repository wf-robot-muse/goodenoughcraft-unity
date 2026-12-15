using System.Runtime.InteropServices;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// WebGL platform bridge: IndexedDB persistence sync, profile zip
    /// download, and file-input import. No-ops off WebGL.
    /// Unity's WebGL persistentDataPath lives in IndexedDB; writes are
    /// only durable after FS.syncfs, so GameApp calls Sync() after
    /// every save/settings/profile change.
    /// </summary>
    public static class WebFileBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void GEC_SyncFs();
        [DllImport("__Internal")]
        private static extern void GEC_DownloadFile(string name, string base64);
        [DllImport("__Internal")] private static extern void GEC_PickImportFile();
        [DllImport("__Internal")]
        private static extern void GEC_InstallAudioUnlock();
        [DllImport("__Internal")]
        private static extern void GEC_ResumeAudio();
#endif

        public static bool IsWebGl =>
#if UNITY_WEBGL && !UNITY_EDITOR
            true;
#else
            false;
#endif

        public static void Sync()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GEC_SyncFs();
#endif
        }

        public static void DownloadZip(string fileName, byte[] bytes)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GEC_DownloadFile(fileName, System.Convert.ToBase64String(bytes));
#endif
        }

        public static void PickImportFile()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GEC_PickImportFile();
#endif
        }

        /// <summary>
        /// WebGL: register JS gesture listeners that resume the
        /// browser AudioContext synchronously inside real
        /// touchend/click/keydown handlers (iOS Safari requires
        /// this; a C# flag + Play() is not enough — Loop 5 gate
        /// failure 2026-12-15). No-op off WebGL.
        /// </summary>
        public static void InstallAudioUnlock()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GEC_InstallAudioUnlock();
#endif
        }

        /// <summary>WebGL: resume AudioContext if not running
        /// (suspended/interrupted). Cheap; safe every Play.</summary>
        public static void ResumeAudio()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GEC_ResumeAudio();
#endif
        }
    }
}
