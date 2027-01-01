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
        private const string ScenePath = "Assets/_Project/Prototypes/Borgo/Borgo.unity";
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

            // These tests measure the city itself. Creatures walk about and would stand in the way.
            Object.FindAnyObjectByType<CreatureSimulation>().gameObject.SetActive(false);
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator LeaveCity()
        {
            // Bootstrap would open the city again, in the middle of the next test.
            Scene city = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After the city test"));
            yield return SceneManager.UnloadSceneAsync(city);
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
        public void ForestTrunksAcceptALineAndAvenueStaysOpen()
        {
            var state = PlayerState.At(new Vector3(-185, 7, 0));
            bool foundTree = false;
            for (int degree = -60; degree <= 60; degree++)
            {
                Vector3 aim = Quaternion.Euler(0, degree, 0) * new Vector3(-1, 0.26f, 0);
                if (PlayerMotor.TryFindAnchor(state, aim, simulation.Tuning, simulation.World, out var anchor)
                    && anchor.x < -190 && anchor.y > 13)
                {
                    foundTree = true;
                    break;
                }
            }
            Assert.That(foundTree);
            for (int z = -148; z <= 148; z += 2)
            {
                Vector3 centre = new(-49 + 10 * Mathf.Sin(z / 38f), 5, z);
                Assert.That(simulation.World.SphereCast(centre, 3, Vector3.up, 10, out _), Is.False,
                    $"Blocked avenue at {centre}");
            }
        }

        [Test]
        public void GroundExtendsToAllFourCornersOfTheValley()
        {
            foreach (int x in new[] { -249, 249 })
                foreach (int z in new[] { -249, 249 })
                {
                    Assert.That(simulation.World.Raycast(new Vector3(x, 80, z), Vector3.down, 90, out var ground));
                    Assert.That(ground.Point.y, Is.GreaterThan(5));
                    Assert.That(simulation.World.Raycast(new Vector3(x * 1.01f, 80, z), Vector3.down, 90, out _), Is.False);
                    Assert.That(simulation.World.Raycast(new Vector3(x, 80, z * 1.01f), Vector3.down, 90, out _), Is.False);
                }
        }

        [Test]
        public void TightRidgeGapAndOpenParadeGroundOfferDifferentRoutes()
        {
            Vector3 alley = new(-6.5f, 5, 46);
            Assert.That(simulation.World.Raycast(alley, Vector3.left, 3, out var left));
            Assert.That(simulation.World.Raycast(alley, Vector3.right, 3, out var right));
            Assert.That(left.Distance + right.Distance, Is.InRange(3f, 5f));
            Vector3 square = new(6, 4, -90);
            for (int i = 0; i < 24; i++)
            {
                Vector3 direction = Quaternion.Euler(0, i * 15, 0) * Vector3.forward;
                Assert.That(simulation.World.SphereCast(square, 0.5f, direction, 24, out _), Is.False);
            }
            var state = Advance(PlayerState.At(new Vector3(6, 0.1f, -90)), default, 15);
            var launch = new PlayerCommand
            {
                Aim = (new Vector3(6, 31, -131) - PlayerMotor.Chest(state, simulation.Tuning)).normalized,
                GrappleRight = true, Jump = true
            };
            state = Advance(state, launch, 40);
            Assert.That(state.Right.Attached, Is.True);
            Assert.That(state.Right.Anchor.y, Is.GreaterThan(25));
            Assert.That(state.Position.y, Is.GreaterThan(10));
        }

        [Test]
        public void AllThreeBridgesCanBeRunAcrossWithoutJumping()
        {
            foreach (int z in new[] { -80, 0, 95 })
            {
                var state = Advance(PlayerState.At(new Vector3(76, 0.1f, z)), default, 15);
                var run = new PlayerCommand { Move = Vector2.right };
                for (int step = 0; step < 310; step++)
                {
                    state = Advance(state, run, 1);
                    Assert.That(state.Position.y, Is.InRange(0f, 0.2f), $"Bridge at {z}, step {step}");
                }
                Assert.That(state.Position.x, Is.GreaterThan(146), $"Bridge at {z}");
            }
        }

        [Test]
        public void RunOutOfRiverAndGrappleAcrossAtTheNextTower()
        {
            var state = Advance(PlayerState.At(new Vector3(117, -2.9f, 45)), default, 15);
            Assert.That(state.Grounded, Is.True);
            state = Advance(state, new PlayerCommand { Move = Vector2.left }, 130);
            Assert.That(state.Position.x, Is.LessThan(96));
            Assert.That(state.Position.y, Is.GreaterThan(0));
            state = Advance(PlayerState.At(new Vector3(84, 0.1f, 0)), default, 15);
            Vector3 aim = new Vector3(137, 24, 10) - PlayerMotor.Chest(state, simulation.Tuning);
            state = Advance(state, new PlayerCommand
            {
                Aim = aim.normalized, Move = Vector2.right, Jump = true, GrappleLeft = true
            }, 52);
            Assert.That(state.Left.Anchor.x, Is.GreaterThan(130));
            Assert.That(state.Position.x, Is.GreaterThan(110));
            Assert.That(state.Position.y, Is.GreaterThan(8));
            state = Advance(state, new PlayerCommand { Move = Vector2.right }, 30);
            Assert.That(state.Position.x, Is.GreaterThan(130));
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
