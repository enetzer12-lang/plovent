using Game.Core;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>What players do to one another online.</summary>
    public sealed class PlayerCombatTests
    {
        private const float Step = 0.02f;

        private CreatureTuning tuning;
        private MovementTuning movement;
        private PlayerState attacker;

        [SetUp]
        public void CreateAttacker()
        {
            tuning = new CreatureTuning();
            movement = new MovementTuning();
            attacker = PlayerState.At(Vector3.zero);
            attacker.StrikeHeld = true;
            CreatureCombat.StepPlayer(ref attacker, false, tuning, Step);
        }

        [Test]
        public void AStrike_HitsTheNearestPlayerWithinReach()
        {
            float reach = tuning.StrikeReach + movement.Radius;
            Assert.That(Struck(new[] { Vector3.right * (reach - 0.1f), Vector3.left * 2f }), Is.EqualTo(1));
            Assert.That(Struck(new[] { Vector3.right * (reach - 0.1f) }), Is.EqualTo(0));
            Assert.That(Struck(new[] { Vector3.right * (reach + 0.1f) }), Is.EqualTo(-1));
        }

        [Test]
        public void AStrike_DoesNotGoThroughAWall()
        {
            Assert.That(Struck(new[] { Vector3.right * 2f }, 1f), Is.EqualTo(-1));
        }

        [Test]
        public void OneStrike_HitsOnlyOnce()
        {
            attacker.StrikeSpent = true;
            Assert.That(Struck(new[] { Vector3.right }), Is.EqualTo(-1));
        }

        [Test]
        public void OneFastStrike_IsSurvivedAndTwoAreNot()
        {
            float fast = PlayerCombat.StrikeDamage(60f, tuning);
            Assert.That(PlayerCombat.StrikeDamage(0f, tuning), Is.LessThan(fast));
            PlayerState victim = PlayerState.At(Vector3.right);
            victim.Left.Attached = true;
            Vector3 push = PlayerCombat.Push(Vector3.zero, victim.Position, tuning);
            Assert.That(CreatureCombat.Hurt(ref victim, push, fast, tuning), Is.False);
            Assert.That(victim.Left.Attached, Is.False);
            Assert.That(victim.Velocity.x, Is.GreaterThan(0f), "Away from the attacker.");
            Assert.That(CreatureCombat.IsSpared(victim, tuning), "Hits must not chain.");
            Assert.That(CreatureCombat.Hurt(ref victim, push, fast, tuning), Is.True);
        }

        [TestCase(0f, true)]
        [TestCase(0.5f, true)]
        [TestCase(0.7f, false)]
        public void ADart_HitsAPlayerNearItsPath(float beside, bool hits)
        {
            float distance = 60f;
            bool ahead = PlayerCombat.IsAhead(Vector3.up, Vector3.forward, new Vector3(beside, 0f, 20f), tuning, movement, ref distance);
            Assert.That(ahead, Is.EqualTo(hits));
            Assert.That(distance, hits ? Is.InRange(19f, 20f) : Is.EqualTo(60f));
        }

        [Test]
        public void ADart_MissesPlayersBehindOrBeyondAWallOrAboveTheHead()
        {
            float distance = 10f;
            Assert.That(PlayerCombat.IsAhead(Vector3.up, Vector3.forward, Vector3.forward * 20f, tuning, movement, ref distance), Is.False);
            Assert.That(PlayerCombat.IsAhead(Vector3.up, Vector3.forward, Vector3.back * 5f, tuning, movement, ref distance), Is.False);
            Assert.That(PlayerCombat.IsAhead(Vector3.up * 2.2f, Vector3.forward, Vector3.forward * 5f, tuning, movement, ref distance), Is.False);
            Assert.That(PlayerCombat.IsAhead(Vector3.up * 10f, Vector3.down, Vector3.zero, tuning, movement, ref distance), Is.True, "Straight from above.");
        }

        [Test]
        public void ADart_NeitherStopsAPlayerNorShieldsThem()
        {
            PlayerState victim = PlayerState.At(Vector3.zero);
            victim.Velocity = Vector3.forward * 30f;
            victim.Right.Attached = true;
            Assert.That(PlayerCombat.Sting(ref victim, tuning.DartDamage, tuning), Is.False);
            Assert.That(victim.Damage, Is.EqualTo(tuning.DartDamage));
            Assert.That(victim.Velocity, Is.EqualTo(Vector3.forward * 30f));
            Assert.That(victim.Right.Attached);
            Assert.That(CreatureCombat.IsSpared(victim, tuning), Is.False);
            Assert.That(victim.RecoverTimer, Is.GreaterThan(0f), "Health does not come back during a fight.");
        }

        [Test]
        public void AfterAKnockout_ThereIsATruce()
        {
            PlayerState state = PlayerCombat.Return(Vector3.one, tuning);
            Assert.That(state.Position, Is.EqualTo(Vector3.one));
            Assert.That(state.Damage, Is.EqualTo(0f));
            int steps = 0;
            while (PlayerCombat.IsFresh(state, tuning) && steps < 1000)
            {
                CreatureCombat.StepPlayer(ref state, false, tuning, Step);
                steps++;
            }

            Assert.That(steps * Step, Is.EqualTo(tuning.SpawnTruce).Within(0.05f));
            Assert.That(PlayerCombat.IsFresh(PlayerState.At(Vector3.zero), tuning), Is.False, "Only a knockout gives a truce.");
        }

        [Test]
        public void ATrail_KnowsWhereAPlayerWas()
        {
            var trail = new PlayerTrail();
            Assert.That(trail.TryRecall(5, out _), Is.False);
            for (uint tick = 100; tick <= 200; tick++)
            {
                trail.Record(tick, 1, PlayerState.At(Vector3.right * tick));
            }

            Assert.That(trail.TryRecall(200 - PlayerTrail.Longest, out PlayerState then), Is.True);
            Assert.That(then.Position.x, Is.EqualTo(200f - PlayerTrail.Longest));
            Assert.That(trail.TryRecall(120, out _), Is.False, "Too long ago.");

            trail.Record(203, 3, PlayerState.At(Vector3.up));
            Assert.That(trail.TryRecall(202, out then) && then.Position == Vector3.up, "The server combined three steps.");
            trail.Clear();
            Assert.That(trail.TryRecall(203, out _), Is.False);
            trail.Record(204, 1, PlayerState.At(Vector3.zero));
            Assert.That(trail.TryRecall(203, out _), Is.False, "Before the knockout they were somewhere else.");
            Assert.That(trail.TryRecall(204, out _), Is.True);
        }

        private int Struck(Vector3[] others, float wall = 1000f)
        {
            return PlayerCombat.FindStruck(attacker, attacker, others, tuning, movement, new Wall { Distance = wall });
        }

        /// <summary>A wall at a fixed distance in every direction.</summary>
        private sealed class Wall : IWorldQuery
        {
            public float Distance;

            public bool Raycast(Vector3 origin, Vector3 direction, float distance, out SurfaceHit hit)
            {
                hit = new SurfaceHit { Point = origin + direction * Distance, Normal = -direction, Distance = Distance };
                return Distance <= distance;
            }

            public bool SphereCast(Vector3 origin, float radius, Vector3 direction, float distance, out SurfaceHit hit) =>
                Raycast(origin, direction, distance, out hit);

            public bool SweepBody(Vector3 feet, Vector3 direction, float distance, out SurfaceHit hit) =>
                Raycast(feet, direction, distance, out hit);

            public Vector3 PushOut(Vector3 feet) => feet;
        }
    }
}
