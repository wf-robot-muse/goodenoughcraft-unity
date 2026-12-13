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
    }
}
