#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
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
    /// <summary>The Kilnhorn, the Wickstrider and the Gloamdrift in the real city.</summary>
    public sealed class BorgoCreatureKindTests
    {
        private CreatureSimulation creatures;
        private PlayerSimulation players;
        private readonly List<CombatEvent> events = new();

        [UnitySetUp]
        public IEnumerator LoadCity()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Prototypes/Borgo/Borgo.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            creatures = Object.FindAnyObjectByType<CreatureSimulation>();
            players = Object.FindAnyObjectByType<PrototypeSession>().Simulation;
            events.Clear();
            creatures.Happened += events.Add;
            Time.timeScale = 5f;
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
        public void TwoOfEachKindRoamTheCity()
        {
            foreach (CreatureKind kind in System.Enum.GetValues(typeof(CreatureKind)))
            {
                Assert.That(creatures.Creatures.Count(creature => creature.Kind == kind), Is.EqualTo(2), kind.ToString());
            }

            foreach (SimulatedCreature creature in creatures.Creatures)
            {
                float nearest = creatures.Creatures.Where(other => other != creature)
                    .Min(other => Vector3.Distance(other.Current.Position, creature.Current.Position));
                Assert.That(nearest, Is.GreaterThan(30f), $"Creature {creature.Id} starts next to another one.");
            }
        }

        [UnityTest]
        public IEnumerator AKilnhornChargesAlongTheStreetAndOpensItsCoreAfterwards()
        {
            SimulatedCreature creature = First(CreatureKind.Kilnhorn);
            SimulatedPlayer bait = Add(creature, new Vector3(0f, 0.1f, 20f), out _);
            yield return Until(() => creature.Current.Mode == CreatureMode.Charge, 20f);
            Assert.That(creature.Current.Mode, Is.EqualTo(CreatureMode.Charge));
            Vector3 start = creature.Current.Position;
            float fastest = 0f;
            yield return Until(() =>
            {
                fastest = Mathf.Max(fastest, creature.Current.Velocity.magnitude);
                Assert.That(DistanceToPaths(creature.Current.Position), Is.LessThan(2f), "It must stay in the street.");
                return creature.Current.Mode != CreatureMode.Charge;
            }, 5f);
            Assert.That(creature.Current.Mode, Is.EqualTo(CreatureMode.Overheat));
            Assert.That(fastest, Is.GreaterThan(20f));
            Assert.That(Vector3.Distance(creature.Current.Position, start), Is.InRange(10f, creatures.Tuning.Kilnhorn.ChargeRange));
            Assert.That(events.Any(happened => happened.Kind == CombatEventKind.PlayerHurt && happened.Player == bait), Is.True);
            Assert.That(creature.Current.IsOpen(CreatureBody.Core), Is.True);
            yield return Until(() => creature.Current.Velocity == Vector3.zero, 1f);
            Assert.That(DistanceToPaths(creature.Current.Position), Is.LessThan(2f));
        }

        [UnityTest]
        public IEnumerator AKilnhornShrugsOffStrikesUntilItOpens()
        {
            creatures.Tuning.NoticeRange = 0f;
            SimulatedCreature creature = First(CreatureKind.Kilnhorn);
            SimulatedPlayer player = Add(creature, new Vector3(0f, 7f, 0f), out ScriptedCommands commands);
            yield return Strike(commands);
            Assert.That(creature.Current.Embers[CreatureBody.Core], Is.EqualTo(creatures.Tuning.Kilnhorn.CoreHealth));
            Assert.That(events.Count(happened => happened.Kind == CombatEventKind.ArmourStruck && happened.Player == player), Is.EqualTo(1));

            creatures.Tuning.NoticeRange = 45f;
            players.Place(player, creature.Current.ToWorld(new Vector3(0f, 0.1f, 20f)));
            yield return Until(() => creature.Current.Mode == CreatureMode.Overheat, 20f);
            Assert.That(creature.Current.Mode, Is.EqualTo(CreatureMode.Overheat));
            players.Place(player, creature.Current.ToWorld(new Vector3(0f, 7f, 0f)));
            yield return Strike(commands);
            Assert.That(creature.Current.Embers[CreatureBody.Core], Is.LessThan(creatures.Tuning.Kilnhorn.CoreHealth));
        }

        [UnityTest]
        public IEnumerator AWickstriderStabsAtPlayersOnTheGround()
        {
            SimulatedCreature creature = First(CreatureKind.Wickstrider);
            SimulatedPlayer player = Add(creature, new Vector3(0f, 0.1f, 12f), out _);
            yield return Until(() => player.Current.Damage > 0f, 8f);
            Assert.That(events.Any(happened => happened.Kind == CombatEventKind.StabLanded), Is.True);
            Assert.That(player.Current.Damage, Is.EqualTo(creatures.Tuning.Wickstrider.StabDamage).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator AWickstriderThatFallsTakesItsColliderWithIt()
        {
            creatures.Tuning.NoticeRange = 0f;
            SimulatedCreature creature = First(CreatureKind.Wickstrider);
            Assert.That(Solid(creature, 17.5f), Is.True);
            creatures.Damage(creature.Id, CreatureBody.LeftKnee, 1000f);
            creatures.Damage(creature.Id, CreatureBody.RightKnee, 1000f);
            Assert.That(creature.Current.Mode, Is.EqualTo(CreatureMode.Fallen));
            yield return Until(() => events.Any(happened => happened.Kind == CombatEventKind.CreatureFell), 2f);
            Assert.That(Solid(creature, 17.5f), Is.False);
            Assert.That(Solid(creature, 3f), Is.True);
            yield return Until(() => creature.Current.Mode == CreatureMode.Walk, 12f);
            Assert.That(Solid(creature, 17.5f), Is.True);
            Assert.That(events.Count(happened => happened.Kind == CombatEventKind.EmbersRelit), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator AGloamdriftHitsWhoeverStandsStill()
        {
            SimulatedCreature creature = First(CreatureKind.Gloamdrift);
            SimulatedPlayer player = Add(creature, new Vector3(0f, 0.1f, 22f), out _);
            yield return Until(() => player.Current.Damage > 0f, 10f);
            Assert.That(player.Current.Damage, Is.GreaterThan(0f));
            Assert.That(events.Count(happened => happened.Kind == CombatEventKind.BoltFired), Is.GreaterThan(1));
        }

        [UnityTest]
        public IEnumerator AGloamdriftShakesOffWhoeverHangsOnIt()
        {
            creatures.Tuning.Gloamdrift.SpiralRange = 0f;
            SimulatedCreature creature = First(CreatureKind.Gloamdrift);
            SimulatedPlayer player = Add(creature, new Vector3(7f, 0.1f, 0f), out ScriptedCommands commands);
            yield return new WaitForFixedUpdate();
            commands.Next.Aim = creature.Current.ToWorld(creature.Current.Body.Centre) - player.Current.Position - Vector3.up * 1.2f;
            commands.Next.GrappleLeft = true;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(player.Current.Left.Creature, Is.EqualTo(creature.Id + 1));
            yield return Until(() => events.Any(happened => happened.Kind == CombatEventKind.PulseLanded), 4f);
            Assert.That(player.Current.Left.Attached, Is.False);
            Assert.That(player.Current.Damage, Is.EqualTo(creatures.Tuning.Gloamdrift.Pulse.Damage).Within(0.01f));
        }

        private SimulatedCreature First(CreatureKind kind) => creatures.Creatures.First(creature => creature.Kind == kind);

        private SimulatedPlayer Add(SimulatedCreature creature, Vector3 local, out ScriptedCommands commands)
        {
            commands = new ScriptedCommands();
            return players.AddPlayer(commands, creature.Current.ToWorld(local));
        }

        /// <summary>Whether something solid is at this height in the middle of the creature.</summary>
        private static bool Solid(SimulatedCreature creature, float height)
        {
            return Physics.CheckSphere(creature.Current.Position + Vector3.up * height, 0.3f);
        }

        private float DistanceToPaths(Vector3 position)
        {
            return creatures.Paths.Links.Min(link => CreatureShape.DistanceToSegment(position,
                creatures.Paths.Points[link.x], creatures.Paths.Points[link.y]));
        }

        private static IEnumerator Until(System.Func<bool> condition, float seconds)
        {
            float end = Time.time + seconds;
            while (!condition() && Time.time < end)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        private static IEnumerator Strike(ScriptedCommands commands)
        {
            commands.Next.Strike = true;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            commands.Next.Strike = false;
            yield return new WaitForFixedUpdate();
        }

        private sealed class ScriptedCommands : ICommandSource
        {
            public PlayerCommand Next;

            public PlayerCommand NextCommand() => Next;
        }
    }
}
#endif
