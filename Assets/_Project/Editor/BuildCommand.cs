using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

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
            "Assets/_Project/Prototypes/Borgo/Borgo.unity",
        };

        public static void Run()
        {
            try
            {
                bool succeeded;
                try
                {
                    succeeded = Build();
                }
                finally
                {
                    RemoveBuildOnlyData();
                }

                EditorApplication.Exit(succeeded ? 0 : 1);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// URP saves its stripped runtime settings into the global settings asset during a build.
        /// Saving the asset again afterwards empties that list, so builds leave no changes behind.
        /// </summary>
        private static void RemoveBuildOnlyData()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:RenderPipelineGlobalSettings", new[] { "Assets" }))
            {
                var settings = AssetDatabase.LoadAssetAtPath<RenderPipelineGlobalSettings>(AssetDatabase.GUIDToAssetPath(guid));
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
            }
        }

        private static bool Build()
        {
            string output = RequireArgument("-gameBuildOutput");
            string profile = RequireArgument("-gameBuildProfile");

            BuildOptions options = BuildOptions.StrictMode | BuildOptions.DetailedBuildReport;
            string[] scenes = Scenes;
            string[] defines = Array.Empty<string>();
            bool server = false;
            switch (profile)
            {
                case "development":
                    options |= BuildOptions.Development | BuildOptions.AllowDebugging;
                    break;
                case "release":
                    options |= BuildOptions.CleanBuildCache;
                    break;
                case "server":
                    // The dedicated multiplayer server, for a Linux machine without a screen.
                    options |= BuildOptions.Development;
                    server = true;
                    break;
                case "playtest":
                    // One scene, which does not have to ship, plus the autopilot behind "dev.py autoplay".
                    scenes = new[] { RequireArgument("-gameBuildScene") };
                    defines = new[] { "GAME_AUTOPLAY" };
                    break;
                default:
                    throw new ArgumentException($"Unknown build profile '{profile}'.");
            }

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                extraScriptingDefines = defines,
                locationPathName = Path.Combine(output, PlayerSettings.productName + (server ? ".x86_64" : ".exe")),
                target = server ? BuildTarget.StandaloneLinux64 : BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)(server ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player),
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
