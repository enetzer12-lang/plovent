using System;
using System.IO;
using Game.Presentation;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Sandbox.LagSpike.Editor
{
    /// <summary>Batch-mode entry points that create the spike's assets and build it.</summary>
    public static class SpikeBuild
    {
        private const string Folder = "Assets/_Project/Sandbox/en/LagSpike";
        private const string PrefabPath = Folder + "/SpikePlayer.prefab";
        private const string MapPath = "Assets/_Project/Sandbox/en/Graphics/Borgo.unity";
        private const string ScenePath = Folder + "/LagSpike.unity";

        public static void Windows()
        {
            Exit(() => Build(BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player, "Builds/LagSpike/Windows/LagSpike.exe"));
        }

        public static void LinuxServer()
        {
            Exit(() => Build(BuildTarget.StandaloneLinux64, StandaloneBuildSubtarget.Server, "Builds/LagSpike/LinuxServer/LagSpike.x86_64"));
        }

        private static void Exit(Func<bool> build)
        {
            try
            {
                EditorApplication.Exit(build() ? 0 : 1);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static bool Build(BuildTarget target, StandaloneBuildSubtarget subtarget, string path)
        {
            CreateAssets();
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.GetFullPath(path),
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)subtarget,
                options = BuildOptions.Development | BuildOptions.StrictMode,
            });
            Debug.Log($"[SpikeBuild] {target} {subtarget}: {report.summary.result}, {report.summary.totalErrors} errors");
            return report.summary.result == BuildResult.Succeeded;
        }

        private static void CreateAssets()
        {
            bool missing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null;
            if (missing)
            {
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
                PrefabUtility.SaveAsPrefabAsset(body, PrefabPath);
                UnityEngine.Object.DestroyImmediate(body);
            }

            // Applied to an existing prefab too, so that a changed setting here reaches it.
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                if (!contents.TryGetComponent(out GhostObject ghost))
                {
                    ghost = contents.AddComponent<GhostObject>();
                }

                ghost.FullTickSmoothing = FullTickSmoothingMode.Interpolate;
                ghost.HasOwner = true;
                ghost.SupportAutoCommandTarget = true;
                ghost.DefaultGhostMode = GhostMode.OwnerPredicted;
                ghost.SupportedGhostModes = GhostModeMask.All;
                ghost.UseUniformScale = true;
                if (missing)
                {
                    contents.AddComponent<SpikePlayer>();
                }

                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                PrefabUtility.UnloadPrefabContents(contents);
            }

            // Always made from the current Borgo scene, so the spike follows changes to the map.
            Scene scene = EditorSceneManager.OpenScene(MapPath, OpenSceneMode.Single);
            UnityEngine.Object.DestroyImmediate(UnityEngine.Object.FindAnyObjectByType<PrototypeSession>().gameObject);
            var session = new GameObject("Spike session").AddComponent<SpikeSession>();
            var serialized = new SerializedObject(session);
            serialized.FindProperty("playerPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
