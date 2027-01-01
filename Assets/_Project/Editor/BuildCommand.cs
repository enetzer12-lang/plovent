using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Batch-mode build entry point, called by <c>tools/dev.py build</c>. CI will call the same
    /// command, so build options belong here and not in Editor menus.
    /// </summary>
    public static class BuildCommand
    {
        /// <summary>Every scene that ships, in load order. The first one must be Bootstrap.</summary>
        public static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/Bootstrap.unity",
        };

        public static void Run()
        {
            try
            {
                EditorApplication.Exit(Build() ? 0 : 1);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static bool Build()
        {
            string output = RequireArgument("-gameBuildOutput");
            string profile = RequireArgument("-gameBuildProfile");

            BuildOptions options = BuildOptions.StrictMode | BuildOptions.DetailedBuildReport;
            switch (profile)
            {
                case "development":
                    options |= BuildOptions.Development | BuildOptions.AllowDebugging;
                    break;
                case "release":
                    options |= BuildOptions.CleanBuildCache;
                    break;
                default:
                    throw new ArgumentException($"Unknown build profile '{profile}'.");
            }

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Path.Combine(output, PlayerSettings.productName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = options,
            });

            BuildSummary summary = report.summary;
            Debug.Log($"[BuildCommand] {profile}: {summary.result}, {summary.totalErrors} errors, {summary.totalSize} bytes");
            return summary.result == BuildResult.Succeeded;
        }

        private static string RequireArgument(string name)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, name);
            if (index < 0 || index + 1 >= arguments.Length)
            {
                throw new ArgumentException($"Missing command-line argument {name}.");
            }

            return arguments[index + 1];
        }
    }
}
