using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using UnityEngine;

namespace GoodEnoughCraft
{
    /// <summary>
    /// Native file pickers (Wade decision (e) 2026-12-17).
    /// Desktop: OS dialog via PowerShell (Windows), zenity/kdialog
    /// (Linux), osascript (macOS) on a worker thread; result is
    /// marshalled back through Poll() on the main thread.
    /// Android: SAF ACTION_OPEN_DOCUMENT via the bundled Java
    /// fragment plugin (Assets/Plugins/Android), which copies the
    /// picked document into app cache and reports the path through
    /// UnitySendMessage to GameApp.OnNativeFilePicked.
    /// WebGL: unchanged (browser upload / My Music fallback).
    /// Typed-path entry remains as fallback everywhere. Picked
    /// files go through the same validation as typed paths
    /// (extension allowlist, size cap) before any use.
    /// </summary>
    public static class FilePicker
    {
        private static readonly Queue<KeyValuePair<Action<string>, string>>
            Pending = new Queue<KeyValuePair<Action<string>, string>>();
        private static Action<string> _androidCallback;

        public static bool IsAvailable =>
#if UNITY_WEBGL && !UNITY_EDITOR
            false;
#else
            true;
#endif

        /// <summary>Pure validation, unit-tested. Returns null when
        /// acceptable, else a user-facing error.</summary>
        public static string ValidatePickedFile(string path,
            string[] extensions, long maxBytes)
        {
            if (string.IsNullOrWhiteSpace(path))
                return "No file chosen.";
            if (path.Length > 1024) return "File path too long.";
            string ext = Path.GetExtension(path).ToLowerInvariant();
            bool ok = false;
            foreach (string e in extensions)
                if (ext == e.ToLowerInvariant()) ok = true;
            if (!ok)
                return "File type not allowed (expected " +
                       string.Join(", ", extensions) + ").";
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists) return "File not found.";
                if (info.Length > maxBytes)
                    return "File too large (" +
                           (maxBytes / (1024 * 1024)) + " MB max).";
            }
            catch (Exception ex)
            {
                return "Could not read file: " + ex.Message;
            }
            return null;
        }

        /// <summary>Open the native picker. Callback receives the
        /// chosen path, or null on cancel/unavailable (caller then
        /// falls back to typed-path entry).</summary>
        public static void Pick(string title, string[] extensions,
                                Action<string> callback)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                _androidCallback = callback;
                using (var player = new AndroidJavaClass(
                           "com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity =
                       player.GetStatic<AndroidJavaObject>(
                           "currentActivity"))
                using (var picker = new AndroidJavaClass(
                           "com.wf.robot.muse.gec.FilePickerFragment"))
                {
                    string mime = extensions.Length > 0 &&
                                  extensions[0] == ".zip"
                        ? "application/zip" : "audio/*";
                    picker.CallStatic("pick", activity, mime,
                                      "GameApp", "OnNativeFilePicked");
                }
                return;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning(
                    "Android file picker unavailable: " + e.Message);
                _androidCallback = null;
                callback(null);
                return;
            }
#elif UNITY_WEBGL && !UNITY_EDITOR
            callback(null);
#else
            var thread = new Thread(() =>
            {
                string path = null;
                try { path = PickDesktop(title, extensions); }
                catch { path = null; }
                lock (Pending)
                    Pending.Enqueue(
                        new KeyValuePair<Action<string>, string>(
                            callback, path));
            })
            { IsBackground = true };
            thread.Start();
#endif
        }

        /// <summary>Android plugin callback (via GameApp).</summary>
        public static void OnAndroidPicked(string path)
        {
            Action<string> cb = _androidCallback;
            _androidCallback = null;
            cb?.Invoke(string.IsNullOrEmpty(path) ? null : path);
        }

        /// <summary>Dispatch queued desktop results. Call every
        /// frame from the main thread (GameApp.Update).</summary>
        public static void Poll()
        {
            while (true)
            {
                KeyValuePair<Action<string>, string> item;
                lock (Pending)
                {
                    if (Pending.Count == 0) return;
                    item = Pending.Dequeue();
                }
                item.Key?.Invoke(item.Value);
            }
        }

        private static string PickDesktop(string title,
                                          string[] extensions)
        {
            string extList = string.Join(";", Array.ConvertAll(
                extensions, e => "*" + e));
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            string script =
                "Add-Type -AssemblyName System.Windows.Forms;" +
                "$d = New-Object System.Windows.Forms.OpenFileDialog;" +
                "$d.Title = '" + title.Replace("'", "''") + "';" +
                "$d.Filter = 'Files (" + extList + ")|" + extList +
                "|All files (*.*)|*.*';" +
                "if ($d.ShowDialog() -eq 'OK') { $d.FileName }";
            return RunCapture("powershell",
                "-NoProfile -STA -Command \"" +
                script.Replace("\"", "\\\"") + "\"");
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            string types = string.Join(", ", Array.ConvertAll(
                extensions, e => "\"" + e.TrimStart('.') + "\""));
            return RunCapture("osascript",
                "-e 'POSIX path of (choose file with prompt \"" +
                title.Replace("\"", "") + "\" of type {" + types +
                "})'");
#else
            string filter = string.Join(" ", Array.ConvertAll(
                extensions, e => "*" + e));
            string path = RunCapture("zenity",
                "--file-selection --title=\"" + title + "\" " +
                "--file-filter=\"" + filter + "\"");
            if (!string.IsNullOrEmpty(path)) return path;
            return RunCapture("kdialog",
                "--getopenfilename . \"" + filter + "\"");
#endif
        }

        private static string RunCapture(string fileName, string args)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = args,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using (Process p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(300000);
                string path = (output ?? "").Trim();
                return path.Length > 0 && File.Exists(path)
                    ? path : null;
            }
        }
    }
}
