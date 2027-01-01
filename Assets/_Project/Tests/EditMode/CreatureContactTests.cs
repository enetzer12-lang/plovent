using Game.Core;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>What a creature and a player do to each other in one step, in single player and online.</summary>
    public sealed class CreatureContactTests
    {
        private CreatureTuning tuning;
        private MovementTuning movement;
        private CreatureState creature;
        private CreatureState moved;

        [SetUp]
        public void CreateHerd()
        {
            tuning = new CreatureTuning();
            movement = new MovementTuning();
            creature = CreatureState.At(new Vector3(10f, 0f, 5f), 30f, tuning);
            moved = creature;
            moved.Position += new Vector3(0.1f, 0f, 0.2f);
            moved.Yaw += 2f;
        }

        [Test]
        public void ANewLineOnACreature_MovesWithIt()
        {
            PlayerState player = PlayerState.At(Vector3.zero);
            player.Left.Attached = player.Right.Attached = true;
            player.Left.Anchor = creature.ToWorld(CreatureShape.BodyCentre + Vector3.up * CreatureShape.BodyRadius);
            player.Right.Anchor = Vector3.one * 50f;
            CreatureContact.HoldOn(ref player, PlayerState.At(Vector3.zero), new[] { creature });
            Assert.That(player.Left.Creature, Is.EqualTo(1));
            Assert.That(player.Right.Creature, Is.EqualTo(0), "This one holds on to the city.");

            CreatureContact.Carry(ref player, 0, creature, moved);
            Vector3 expected = moved.ToWorld(CreatureShape.BodyCentre + Vector3.up * CreatureShape.BodyRadius);
            Assert.That(Vector3.Distance(player.Left.Anchor, expected), Is.LessThan(0.001f));
            Assert.That(player.Right.Anchor, Is.EqualTo(Vector3.one * 50f));
        }

        [Test]
        public void ALineOnACreatureThatDies_IsLost()
        {
            PlayerState player = PlayerState.At(Vector3.zero);
            player.Left = new GrappleLine { Attached = true, Creature = 1, Anchor = creature.ToWorld(CreatureShape.BodyCentre) };
            moved.Mode = CreatureMode.Dead;
            CreatureContact.Carry(ref player, 0, creature, moved);
            Assert.That(player.Left.Attached, Is.False);
        }

        [Test]
        public void ADart_HitsTheFirstWeakPointUnlessAWallIsInFront()
        {
            Vector3 ember = creature.ToWorld(CreatureShape.Embers[CreatureShape.BackEmber]);
            Vector3 start = ember + Vector3.up * 20f;
            DartShot open = CreatureContact.Trace(start, Vector3.down, new[] { creature }, tuning, new Wall { Distance = 1000f });
            Assert.That((open.Creature, open.Ember), Is.EqualTo((0, CreatureShape.BackEmber)));
            Assert.That(Vector3.Distance(open.End, ember), Is.EqualTo(CreatureShape.EmberRadius).Within(0.01f));

            DartShot blocked = CreatureContact.Trace(start, Vector3.down, new[] { creature }, tuning, new Wall { Distance = 5f });
            Assert.That(blocked.Creature, Is.EqualTo(-1));
            Assert.That(blocked.Blocked, Is.True);
            Assert.That(Vector3.Distance(blocked.End, start), Is.EqualTo(5f).Within(0.01f));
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

        [Test]
        public void AStrike_HitsOnlyOnce()
        {
            PlayerState player = PlayerState.At(creature.ToWorld(CreatureShape.Embers[0]) - PlayerMotor.Chest(PlayerState.At(Vector3.zero), movement));
            PlayerState previous = player;
            player.StrikeHeld = true;
            player.DartsUsed = 5;
            CreatureCombat.StepPlayer(ref player, false, tuning, 0.02f);
            CreatureState[] herd = { creature };
            Assert.That(CreatureContact.TryStrike(ref player, previous, herd, tuning, movement, out int struck, out int ember, out float damage), Is.True);
            Assert.That((struck, ember), Is.EqualTo((0, 0)));
            Assert.That(damage, Is.GreaterThan(0f));
            Assert.That(player.DartsUsed, Is.EqualTo(0), "A strike that hits refills the darts.");
            Assert.That(CreatureContact.TryStrike(ref player, previous, herd, tuning, movement, out _, out _, out _), Is.False);
        }
    }
}
