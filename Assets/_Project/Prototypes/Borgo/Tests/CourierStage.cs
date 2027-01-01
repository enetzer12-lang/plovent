#if UNITY_EDITOR
using System;
using System.Collections;
using Game.Core;
using Game.Gameplay;
using Game.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Sandbox.Borgo.Tests
{
    /// <summary>The real city with the courier under scripted control instead of a keyboard.</summary>
    internal sealed class CourierStage : ICommandSource
    {
        private const string ScenePath = "Assets/_Project/Prototypes/Borgo/Borgo.unity";

        public static readonly Vector3 Square = new(6, 0.1f, -90);

        private readonly Transform[] boots = new Transform[2];
        private readonly Vector3[] lastSoles = new Vector3[2];
        private readonly int[] framesDown = new int[2];
        private Func<float, PlayerState, PlayerCommand> play = (_, _) => default;
        private float time;

        public PrototypeSession Session { get; private set; }
        public PlayerView View { get; private set; }
        public SkinnedMeshRenderer Skin { get; private set; }
        public SimulatedPlayer Player { get; private set; }

        public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Session = UnityEngine.Object.FindAnyObjectByType<PrototypeSession>();
            View = UnityEngine.Object.FindAnyObjectByType<PlayerView>();
            Skin = View.GetComponentInChildren<SkinnedMeshRenderer>();
            boots[0] = Bone("left boot");
            boots[1] = Bone("right boot");
            Player = Session.Simulation.AddPlayer(this, Square);
            View.Bind(Player, Session.Simulation);
            Time.captureDeltaTime = 1f / 60f;
        }

        public IEnumerator Unload()
        {
            Time.captureDeltaTime = 0;
            Scene city = View.gameObject.scene;
            SceneManager.SetActiveScene(SceneManager.CreateScene("After the courier"));
            yield return SceneManager.UnloadSceneAsync(city);
        }

        public Transform Bone(string name) => Array.Find(Skin.bones, bone => bone.name == name);

        /// <summary>Puts the player somewhere, lets them stand for a moment, then starts the script.</summary>
        public IEnumerator Begin(Vector3 start, Func<float, PlayerState, PlayerCommand> script, int settleFrames = 40)
        {
            play = (_, _) => default;
            Session.Simulation.Place(Player, start);
            for (int i = 0; i < settleFrames; i++)
                yield return null;
            time = 0;
            play = script;
            framesDown[0] = framesDown[1] = 0;
        }

        public PlayerCommand NextCommand()
        {
            PlayerCommand command = play(time, Player.Current);
            time += Time.fixedDeltaTime;
            return command;
        }

        /// <summary>
        /// Call once per frame. Returns how fast a sole on the ground moves across it, in m/s, or -1 if none
        /// has been down for at least the given number of frames.
        /// </summary>
        public float Slip(int minFramesDown)
        {
            float slip = -1;
            for (int i = 0; i < 2; i++)
            {
                Vector3 sole = boots[i].TransformPoint(0, -0.095f, 0.13f);
                Vector3 moved = sole - lastSoles[i];
                lastSoles[i] = sole;
                bool down = Session.Simulation.World.Raycast(sole + Vector3.up * 0.5f, Vector3.down, 0.515f, out _);
                framesDown[i] = down ? framesDown[i] + 1 : 0;
                if (framesDown[i] >= minFramesDown)
                    slip = Mathf.Max(slip, new Vector2(moved.x, moved.z).magnitude / Time.deltaTime);
            }
            return slip;
        }

        public static PlayerCommand AimAt(Vector3 target, PlayerState state, PlayerCommand command)
        {
            command.Aim = (target - (state.Position + Vector3.up * 1.2f)).normalized;
            return command;
        }
    }
}
#endif
