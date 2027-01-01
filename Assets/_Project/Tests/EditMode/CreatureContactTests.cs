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
        public void AStrike_HitsOnlyOnce()
        {
            PlayerState player = PlayerState.At(creature.ToWorld(CreatureShape.Embers[0]) - PlayerMotor.Chest(PlayerState.At(Vector3.zero), movement));
            PlayerState previous = player;
            player.StrikeHeld = true;
            CreatureCombat.StepPlayer(ref player, false, tuning, 0.02f);
            CreatureState[] herd = { creature };
            Assert.That(CreatureContact.TryStrike(ref player, previous, herd, tuning, movement, out int struck, out int ember, out float damage), Is.True);
            Assert.That((struck, ember), Is.EqualTo((0, 0)));
            Assert.That(damage, Is.GreaterThan(0f));
            Assert.That(CreatureContact.TryStrike(ref player, previous, herd, tuning, movement, out _, out _, out _), Is.False);
        }
    }
}
