#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Game.Core;
using Game.Gameplay;
using Game.Modes;
using Game.Presentation;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Sandbox.Borgo.Tests
{
    /// <summary>
    /// Takes pictures of every kind of creature in its most important moments. Not a check: run it by name
    /// after changing how a creature looks. The pictures go to <c>.dev/portraits/</c>.
    /// </summary>
    public sealed class CreaturePortraits
    {
        private const string Folder = ".dev/portraits";
        private const int Width = 960;
        private const int Height = 720;

        private static readonly Vector3 Place = new(-45.9f, 0.02f, 12f);

        private CreatureSimulation creatures;
        private Camera camera;

        [UnityTest, Explicit("Only makes pictures"), Timeout(600000)]
        public IEnumerator Shoot()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Prototypes/Borgo/Borgo.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Object.FindAnyObjectByType<OnlineMode>().enabled = false;
            creatures = Object.FindAnyObjectByType<CreatureSimulation>();
            creatures.enabled = false;
            camera = Object.FindAnyObjectByType<PrototypeSession>().ViewCamera.GetComponent<Camera>();
            camera.GetComponent<FollowCamera>().enabled = false;
            camera.fieldOfView = 50f;
            Directory.CreateDirectory(Folder);

            CreatureTuning tuning = creatures.Tuning;
            CreatureState kiln = CreatureState.At(Place, 12f, tuning, CreatureKind.Kilnhorn);
            yield return Take("kilnhorn-1-walk", kiln, new Vector3(6f, 4.5f, 9f), 3f);
            yield return Take("kilnhorn-2-charge", In(kiln, CreatureMode.Charge, 0.8f), new Vector3(3f, 6f, 16f), 3f);
            yield return Take("kilnhorn-3-open", In(kiln, CreatureMode.Overheat, 1f), new Vector3(-5f, 9f, 4f), 4f);
            yield return Take("kilnhorn-4-shut", kiln, new Vector3(-5f, 9f, -5f), 4f);

            CreatureState strider = CreatureState.At(Place, 12f, tuning, CreatureKind.Wickstrider);
            yield return Take("wickstrider-1-walk", strider, new Vector3(6f, 5f, 24f), 11f);
            CreatureState stab = In(strider, CreatureMode.Stab, 0.55f);
            stab.Target = stab.ToWorld(new Vector3(2f, 1f, 9f));
            yield return Take("wickstrider-2-stab", stab, new Vector3(8f, 7f, 24f), 9f);
            yield return Take("wickstrider-3-sweep", In(strider, CreatureMode.Sweep, 1.05f), new Vector3(4f, 20f, 26f), 15f);
            CreatureState fallen = In(strider, CreatureMode.Fallen, 2f);
            fallen.Embers = new Vector3(0f, 0f, tuning.Wickstrider.CrownHealth);
            fallen.Drop = tuning.Wickstrider.FallDrop;
            yield return Take("wickstrider-4-fallen", fallen, new Vector3(5f, 5f, 11f), 3.5f);
            yield return Take("wickstrider-5-crown", strider, new Vector3(3f, 20f, 9f), 18.5f);

            CreatureState drift = CreatureState.At(Place, 12f, tuning, CreatureKind.Gloamdrift);
            yield return Take("gloamdrift-1-float", drift, new Vector3(6f, 9f, 16f), 14f);
            yield return Take("gloamdrift-2-draws", In(drift, CreatureMode.Spiral, 0.8f), new Vector3(0f, 4f, 18f), 14f);
            CreatureState relight = drift;
            relight.Embers = new Vector3(0f, 100f, 100f);
            relight.Relight = 1f;
            yield return Take("gloamdrift-3-relights", relight, new Vector3(-5f, 15f, 12f), 13.5f);

            CreatureState lantern = CreatureState.At(Place, 12f, tuning);
            yield return Take("lanternback-1-walk", lantern, new Vector3(7f, 6f, 15f), 7f);
            yield return Take("lanternback-2-stomp", In(lantern, CreatureMode.Stomp, 0.75f), new Vector3(7f, 6f, 17f), 7f);
        }

        private static CreatureState In(CreatureState state, CreatureMode mode, float time)
        {
            state.Mode = mode;
            state.ModeTime = time;
            return state;
        }

        /// <param name="from">Where the camera is, seen from the creature.</param>
        private IEnumerator Take(string name, CreatureState state, Vector3 from, float lookHeight)
        {
            creatures.BeginShowing();
            creatures.Show(new[] { state }, new[] { state }, new SimulatedPlayer[] { null }, new EmberBolt[0], 1f);
            creatures.Raise(new CombatEvent(CombatEventKind.HerdArrived, default));
            Quaternion heading = state.Rotation;
            camera.transform.position = state.Position + heading * from;
            camera.transform.LookAt(state.Position + Vector3.up * lookHeight);
            yield return null;
            yield return null;
            var target = new RenderTexture(Width, Height, 24) { antiAliasing = 4 };
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            camera.targetTexture = null;
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), image.EncodeToJPG(88));
            Object.Destroy(image);
            creatures.EndShowing();
            yield return null;
            Assert.That(Object.FindObjectsByType<CreatureView>().Length, Is.EqualTo(creatures.Creatures.Count()));
        }
    }
}
#endif
