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
