using System;
using System.IO;
using System.Linq;
using Game.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Tests.EditMode
{
    /// <summary>Turns the architecture and project-settings decisions into checks.</summary>
    public sealed class ProjectRulesTests
    {
        [TestCase("Game.Core", "")]
        [TestCase("Game.Gameplay", "Game.Core")]
        [TestCase("Game.Story", "Game.Core,Game.Gameplay")]
        [TestCase("Game.Networking", "Game.Core,Game.Gameplay")]
        [TestCase("Game.Presentation", "Game.Core,Game.Gameplay")]
        [TestCase("Game.Modes", "Game.Core,Game.Gameplay,Game.Networking,Game.Presentation,Game.Story")]
        [TestCase("Game.Autoplay", "Game.Core,Game.Gameplay,Game.Presentation")]
        public void Assembly_DependsOnlyOnAllowedGameAssemblies(string assemblyName, string allowed)
        {
            Assembly assembly = CompilationPipeline.GetAssemblies(AssembliesType.Editor)
                .SingleOrDefault(candidate => candidate.name == assemblyName);
            Assert.That(assembly, Is.Not.Null, $"{assemblyName} was not compiled.");

            string[] gameReferences = assembly.assemblyReferences
                .Select(reference => reference.name)
                .Where(name => name.StartsWith("Game.", StringComparison.Ordinal))
                .ToArray();
            string[] allowedReferences = allowed.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

            Assert.That(gameReferences, Is.SubsetOf(allowedReferences));
        }

        [Test]
        public void EditorBuildSettings_MatchTheShippedSceneList()
        {
            string[] enabledScenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            Assert.That(enabledScenes, Is.EqualTo(BuildCommand.Scenes));
        }

        [Test]
        public void ProjectSettings_KeepAssetsMergeable()
        {
            Assert.That(EditorSettings.serializationMode, Is.EqualTo(SerializationMode.ForceText));
            Assert.That(VersionControlSettings.mode, Is.EqualTo("Visible Meta Files"));
        }

        [Test]
        public void RenderPipeline_IsUniversal()
        {
            Assert.That(GraphicsSettings.defaultRenderPipeline, Is.InstanceOf<UniversalRenderPipelineAsset>());
        }

        /// <summary>
        /// URP fills this list while building a player, and the Editor empties it on the next save.
        /// If a filled list is committed, every fresh clone has changes after its first import.
        /// </summary>
        [Test]
        public void RenderPipelineGlobalSettings_HaveNoBuildOnlyData()
        {
            string[] paths = AssetDatabase.FindAssets("t:RenderPipelineGlobalSettings", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .ToArray();

            Assert.That(paths, Is.Not.Empty);
            foreach (string path in paths)
            {
                Assert.That(File.ReadAllText(path), Does.Match(@"m_RuntimeSettings:\s+m_List: \[\]"), path);
            }
        }
    }
}
