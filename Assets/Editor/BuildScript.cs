using System.IO;
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GoodEnoughCraft.Editor
{
    /// <summary>
    /// Batch-mode build entry point used by CI.
    /// Usage: Unity -batchmode -executeMethod GoodEnoughCraft.Editor.BuildScript.Build
    ///          -buildTarget StandaloneLinux64 -buildOutput build/GoodEnoughCraft
    /// Exits non-zero when the build fails so CI goes red.
    /// </summary>
    public static class BuildScript
    {
        public static void Build()
        {
            string targetName = GetArg("-buildTarget") ?? "StandaloneLinux64";
            string output = GetArg("-buildOutput") ?? "build/GoodEnoughCraft";

            if (!Enum.TryParse(targetName, out BuildTarget target))
            {
                Debug.LogError($"Unknown build target: {targetName}");
                EditorApplication.Exit(2);
                return;
            }

            if (target == BuildTarget.Android)
                ConfigureAndroidSigning();

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = target,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"Build {summary.result}: {summary.totalSize} bytes, {summary.totalErrors} errors");

            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>
        /// Android release signing (Wade decision (b) 2026-12-17:
        /// NEW keystore, Godot pattern). CI decodes
        /// ANDROID_KEYSTORE_BASE64 to a temp file and passes its
        /// path + alias + password via environment; nothing secret
        /// is committed. Absent secrets = debug signing with a
        /// loud warning (secrets are added by Robot via the
        /// signed-in browser, Wade never handles them).
        /// </summary>
        private static void ConfigureAndroidSigning()
        {
            string keystore =
                Environment.GetEnvironmentVariable(
                    "ANDROID_KEYSTORE_PATH");
            string alias =
                Environment.GetEnvironmentVariable(
                    "ANDROID_KEY_ALIAS");
            string password =
                Environment.GetEnvironmentVariable(
                    "ANDROID_KEY_PASSWORD");
            if (string.IsNullOrEmpty(keystore) ||
                string.IsNullOrEmpty(alias) ||
                string.IsNullOrEmpty(password) ||
                !File.Exists(keystore))
            {
                Debug.LogWarning(
                    "ANDROID SIGNING: release keystore secrets " +
                    "absent; building DEBUG-signed APK.");
                PlayerSettings.Android.useCustomKeystore = false;
                return;
            }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = password;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = password;
            Debug.Log("ANDROID SIGNING: release keystore configured" +
                      " (alias " + alias + ").");
        }

        private static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                    return args[i + 1];
            }
            return null;
        }
    }
}
