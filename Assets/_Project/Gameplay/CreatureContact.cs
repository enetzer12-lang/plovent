using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// What one step of a herd does to one player, and the other way round. Single player and the network
    /// call the same rules, and a client can replay them, because they change nothing but that player.
    /// </summary>
    public static class CreatureContact
    {
        private const float Touching = 0.3f;

        /// <summary>Remembers which creature a new line holds on to, so that its anchor moves along.</summary>
        public static void HoldOn(ref PlayerState player, in PlayerState previous, IReadOnlyList<CreatureState> herd)
        {
            player.Left.Creature = Holder(player.Left, previous.Left, herd);
            player.Right.Creature = Holder(player.Right, previous.Right, herd);
        }

        /// <summary>Takes a player's lines, and a player standing on its back, along with a creature.</summary>
        public static void Carry(ref PlayerState player, int id, in CreatureState before, in CreatureState after)
        {
            CarryLine(ref player.Left, id, before, after);
            CarryLine(ref player.Right, id, before, after);
            if (CreatureCombat.StandsOn(before, player))
            {
                player.Position = after.ToWorld(before.ToLocal(player.Position));
            }
        }

        /// <summary>Whether an attack that lands in this step hits the player. Bolts are not part of this.</summary>
        public static bool Touches(in CreatureState creature, int id, in PlayerState player, CreatureTuning tuning, out float damage)
        {
            switch (creature.Mode)
            {
                case CreatureMode.Stomp when CreatureCombat.StandsOn(creature, player):
                    // Being thrown off is enough.
                    damage = 0f;
                    return true;
                case CreatureMode.Stomp:
                    damage = tuning.StompDamage;
                    return CreatureCombat.StompHits(creature, player, tuning);
                case CreatureMode.Snap:
                    damage = tuning.SnapDamage;
                    return CreatureCombat.SnapHits(creature, player.Position, tuning);
                case CreatureMode.Pulse:
                    damage = tuning.PulseDamage;
                    return CreatureCombat.PulseHits(creature, id, player, tuning);
                default:
                    damage = 0f;
                    return false;
            }
        }

        /// <summary>The velocity of a player who was hit by a bolt.</summary>
        public static Vector3 PushByBolt(in PlayerState player, Vector3 boltVelocity, CreatureTuning tuning)
        {
            return player.Velocity * tuning.BoltMomentumKept + boltVelocity.normalized * tuning.BoltPush;
        }

        /// <summary>Lets a striking player hit the nearest weak point on the way they moved in this step.</summary>
        public static bool TryStrike(ref PlayerState player, in PlayerState previous, IReadOnlyList<CreatureState> herd,
            CreatureTuning tuning, MovementTuning movement, out int creature, out int ember, out float damage)
        {
            creature = ember = -1;
            damage = 0f;
            if (!CreatureCombat.CanHit(player, tuning))
            {
                return false;
            }

            Vector3 from = PlayerMotor.Chest(previous, movement);
            Vector3 to = PlayerMotor.Chest(player, movement);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < herd.Count; i++)
            {
                if (CreatureCombat.TryFindEmber(herd[i], from, to, tuning, out int found, out float distance) && distance < nearest)
                {
                    creature = i;
                    ember = found;
                    nearest = distance;
                }
            }

            if (creature < 0)
            {
                return false;
            }

            player.StrikeSpent = true;
            damage = CreatureCombat.StrikeDamage(player.Velocity.magnitude, tuning);
            return true;
        }

        private static int Holder(in GrappleLine line, in GrappleLine before, IReadOnlyList<CreatureState> herd)
        {
            if (!line.Attached || before.Attached)
            {
                return line.Creature;
            }

            for (int i = 0; i < herd.Count; i++)
            {
                if (herd[i].Alive && CreatureShape.DistanceToSurface(herd[i].ToLocal(line.Anchor)) < Touching)
                {
                    return i + 1;
                }
            }

            return 0;
        }

        private static void CarryLine(ref GrappleLine line, int id, in CreatureState before, in CreatureState after)
        {
            if (!line.Attached || line.Creature != id + 1)
            {
                return;
            }

            if (after.Alive)
            {
                line.Anchor = after.ToWorld(before.ToLocal(line.Anchor));
            }
            else
            {
                line = default;
            }
        }
    }
}
