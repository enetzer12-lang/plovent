#if UNITY_EDITOR
using System.Collections;
using System.Linq;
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
    /// <summary>The herd in the real city.</summary>
    public sealed class BorgoCreatureTests
    {
        private const string ScenePath = "Assets/_Project/Prototypes/Borgo/Borgo.unity";

        private CreatureSimulation creatures;
        private PlayerSimulation players;
        private SimulatedPlayer player;

        [UnitySetUp]
        public IEnumerator LoadCity()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            creatures = Object.FindAnyObjectByType<CreatureSimulation>();
            var session = Object.FindAnyObjectByType<PrototypeSession>();
            players = session.Simulation;
            player = session.Player;
        }

        [UnityTearDown]
        public IEnumerator LeaveCity()
        {
            Time.timeScale = 1f;
            Scene city = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Empty " + System.Guid.NewGuid()));
            yield return SceneManager.UnloadSceneAsync(city);
        }

        [Test]
        public void EveryStreetOnTheirPathsIsWideEnough()
        {
            foreach (Rigidbody body in creatures.GetComponentsInChildren<Rigidbody>())
            {
                body.gameObject.SetActive(false);
            }

            Physics.SyncTransforms();
            Assert.That(Fits(new Vector3(0f, 0f, -11f), Quaternion.identity), Is.False, "The check must notice the wall of the launch house.");
            foreach (Vector2Int link in creatures.Paths.Links)
            {
                Vector3 from = creatures.Paths.Points[link.x];
                Vector3 to = creatures.Paths.Points[link.y];
                Quaternion heading = Quaternion.LookRotation(to - from);
                for (float along = 0f; along <= Vector3.Distance(from, to); along += 1f)
                {
                    Vector3 position = Vector3.MoveTowards(from, to, along);
                    Assert.That(Fits(position, heading), Is.True, $"Path {link.x}-{link.y} is blocked at {position}");
                    Assert.That(Physics.Raycast(position + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 4f), Is.True);
                    Assert.That(ground.point.y, Is.EqualTo(position.y).Within(0.15f), $"Path {link.x}-{link.y} leaves the ground");
                }
            }
        }

        private static bool Fits(Vector3 position, Quaternion heading)
        {
            Vector3 centre = position + CreatureShape.BodyCentre;
            Vector3 end = heading * Vector3.forward * (CreatureShape.BodyHalfLength - CreatureShape.BodyRadius);
            return !Physics.CheckCapsule(centre - end, centre + end, CreatureShape.BodyRadius + 0.2f)
                && !Physics.CheckBox(position + Vector3.up * 3.3f, new Vector3(2.2f, 2.8f, 3.4f), heading);
        }

        [UnityTest]
        public IEnumerator TheHerdKeepsWalkingAndStaysOnItsPaths()
        {
            float[] before = creatures.Creatures.Select(creature => creature.Current.Stride).ToArray();
            Time.timeScale = 20f;
            float end = Time.time + 90f;
            while (Time.time < end)
            {
                yield return new WaitForFixedUpdate();
                foreach (SimulatedCreature creature in creatures.Creatures)
                {
                    Assert.That(DistanceToPaths(creature.Current.Position), Is.LessThan(2.5f));
                }
            }

            for (int i = 0; i < before.Length; i++)
            {
                Assert.That(creatures.Creatures[i].Current.Stride - before[i], Is.GreaterThan(100f), $"Creature {i} got stuck");
            }
        }

        private float DistanceToPaths(Vector3 position)
        {
            return creatures.Paths.Links.Min(link => CreatureShape.DistanceToSegment(position,
                creatures.Paths.Points[link.x], creatures.Paths.Points[link.y]));
        }

        [UnityTest]
        public IEnumerator ALineOnACreatureMovesWithIt()
        {
            SimulatedCreature creature = creatures.Creatures[0];
            var commands = new ScriptedCommands();
            SimulatedPlayer second = players.AddPlayer(commands, creature.Current.ToWorld(new Vector3(0f, 0.1f, 30f)));
            yield return new WaitForFixedUpdate();
            commands.Next.Aim = creature.Current.ToWorld(CreatureShape.BodyCentre) - second.Current.Position - Vector3.up * 1.2f;
            commands.Next.GrappleLeft = true;
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(second.Current.Left.Creature, Is.EqualTo(creature.Id + 1));
            Vector3 held = creature.Current.ToLocal(second.Current.Left.Anchor);
            Vector3 start = creature.Current.Position;
            for (int i = 0; i < 40; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(Vector3.Distance(creature.Current.Position, start), Is.GreaterThan(1f));
            Assert.That(Vector3.Distance(creature.Current.ToLocal(second.Current.Left.Anchor), held), Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator StandingInFrontOfACreatureGetsYouKnockedOut()
        {
            SimulatedCreature creature = creatures.Creatures[0];
            var commands = new ScriptedCommands();
            SimulatedPlayer second = players.AddPlayer(commands, creature.Current.ToWorld(new Vector3(0f, 0.1f, 20f)));
            int hits = 0;
            SimulatedPlayer knockedOut = null;
            creatures.Happened += happened =>
            {
                hits += happened.Kind == CombatEventKind.PlayerHurt ? 1 : 0;
                knockedOut = happened.Kind == CombatEventKind.PlayerKnockedOut ? happened.Player : knockedOut;
            };

            Time.timeScale = 10f;
            float end = Time.time + 60f;
            while (knockedOut == null && Time.time < end)
            {
                // Runs straight back at it after every hit.
                Vector3 way = creature.Current.Position - second.Current.Position;
                commands.Next.Move = Vector2.ClampMagnitude(new Vector2(way.x, way.z), 1f);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(knockedOut, Is.SameAs(second));
            Assert.That(hits, Is.EqualTo(2), "The third hit should be the last.");
            Assert.That(Vector3.Distance(second.Current.Position, second.SpawnPoint), Is.LessThan(5f));
            Assert.That(second.Current.Damage, Is.EqualTo(0f));
            Assert.That(player.Current.Damage, Is.EqualTo(0f), "The other player was not there.");
        }

        private sealed class ScriptedCommands : ICommandSource
        {
            public PlayerCommand Next;

            public PlayerCommand NextCommand()
            {
                return Next;
            }
        }
    }
}
#endif
