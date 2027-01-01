#if UNITY_EDITOR
using System.Collections;
using Game.Core;
using Game.Gameplay;
using Game.Presentation;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Sandbox.Borgo.Tests
{
    public sealed class BorgoTraversalTests
    {
        private const string ScenePath = "Assets/_Project/Sandbox/en/Graphics/Borgo.unity";
        private PlayerSimulation simulation;
        private SimulatedPlayer player;

        [UnitySetUp]
        public IEnumerator LoadCity()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var session = Object.FindAnyObjectByType<PrototypeSession>();
            simulation = session.GetComponent<PlayerSimulation>();
            player = session.Player;
            Assert.That(player, Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator LeaveCity()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
        }

        private PlayerState Advance(PlayerState state, PlayerCommand command, int steps)
        {
            for (int step = 0; step < steps; step++)
                state = PlayerMotor.Step(state, command, simulation.Tuning, simulation.World, 0.02f);
            return state;
        }

        [UnityTest]
        public IEnumerator SpawnSettlesOnRoofAndViewFollows()
        {
            for (int i = 0; i < 12; i++) yield return new WaitForFixedUpdate();
            yield return null;
            Assert.That(player.Current.Grounded, Is.True);
            Assert.That(player.Current.Position.y, Is.InRange(12f, 13f));
            Assert.That(Vector3.Distance(Object.FindAnyObjectByType<PlayerView>().transform.position,
                player.Current.Position), Is.LessThan(0.1f));
            Assert.That(Camera.main.GetComponent<FollowCamera>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator CourierAnimatesAndCarriesBothCableGuides()
        {
            var view = Object.FindAnyObjectByType<PlayerView>();
            var skin = view.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.That(skin, Is.Not.Null);
            Assert.That(skin.sharedMesh.bindposes.Length, Is.EqualTo(skin.bones.Length));
            Assert.That(skin.GetComponentsInChildren<Collider>(), Is.Empty);

            var fields = new UnityEditor.SerializedObject(view);
            var left = (Transform)fields.FindProperty("leftHand").objectReferenceValue;
            var right = (Transform)fields.FindProperty("rightHand").objectReferenceValue;
            Assert.That(left, Is.Not.SameAs(right));
            Assert.That(left.IsChildOf(skin.rootBone) && right.IsChildOf(skin.rootBone), Is.True);

            yield return new WaitForSeconds(0.5f);
            float height = skin.rootBone.localPosition.y;
            float maxChange = 0;
            for (int i = 0; i < 12; i++)
            {
                yield return new WaitForFixedUpdate();
                maxChange = Mathf.Max(maxChange, Mathf.Abs(skin.rootBone.localPosition.y - height));
            }
            Assert.That(maxChange, Is.GreaterThan(0.00001f), "Idle pose stayed frozen");
        }

        [Test]
        public void ReelToClockAndReleaseAbovePiazza()
        {
            var state = Advance(PlayerState.At(player.SpawnPoint), default, 20);
            var command = new PlayerCommand
            {
                Aim = (new Vector3(3, 19, 36) - PlayerMotor.Chest(state, simulation.Tuning)).normalized,
                Move = Vector2.up, Jump = true, GrappleLeft = true
            };
            state = Advance(state, command, 44);
            Assert.That(state.Left.Attached, Is.True);
            Assert.That(state.Left.Anchor.z, Is.InRange(33f, 34f));
            Assert.That(state.Grounded, Is.False);
            state = Advance(state, default, 6);
            Assert.That(state.AnyLineAttached, Is.False);
            Assert.That(state.Position.z, Is.GreaterThan(12f));
            Assert.That(state.Position.y, Is.GreaterThan(12f));
        }

        [Test]
        public void RightLineLiftsPlayerFromStreetAboveEaves()
        {
            var state = Advance(PlayerState.At(new Vector3(0, 0.1f, 8)), default, 20);
            Assert.That(state.Grounded, Is.True);
            var command = new PlayerCommand
            {
                Aim = (new Vector3(3, 25, 36) - PlayerMotor.Chest(state, simulation.Tuning)).normalized,
                Move = Vector2.up, Jump = true, GrappleRight = true
            };
            state = Advance(state, command, 46);
            Assert.That(state.Right.Attached, Is.True);
            Assert.That(state.Position.y, Is.GreaterThan(13f));
        }

        [Test]
        public void RunOffOneRidgeAndLandOnTheNext()
        {
            var state = Advance(PlayerState.At(new Vector3(-16, 16, 46)), default, 20);
            Assert.That(state.Grounded, Is.True);
            var run = new PlayerCommand { Move = Vector2.right };
            state = Advance(state, run, 40);
            Assert.That(state.Grounded, Is.False);
            state = Advance(state, run, 14);
            Assert.That(state.Grounded, Is.True);
            Assert.That(state.Position.y, Is.InRange(14f, 15f));
            Assert.That(state.Position.x, Is.GreaterThan(-4.5f));
        }
    }
}
#endif
