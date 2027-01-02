using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>The way of one dart.</summary>
    public struct DartShot
    {
        /// <summary>Something solid is in the way. If a creature was hit, it is behind it.</summary>
        public bool Blocked;
        public Vector3 End;

        /// <summary>Length 1. The darts of one press can spread.</summary>
        public Vector3 Direction;

        /// <summary>The creature whose weak point was hit, or -1.</summary>
        public int Creature;
        public int Ember;
    }

    /// <summary>
    /// What one step of a herd does to one player, and the other way round. Single player and the network
    /// call the same rules, and a client can replay them, because they change nothing but that player.
    /// </summary>
    public static class CreatureContact
    {
        private const float Touching = 0.3f;
        private const float FallWave = 7f;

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
                    damage = tuning.PulseOf(creature.Kind).Damage;
                    return CreatureCombat.PulseHits(creature, id, player, tuning);
                case CreatureMode.Charge:
                    damage = tuning.Kilnhorn.ChargeDamage;
                    return CreatureCombat.ChargeHits(creature, player, tuning);
                case CreatureMode.Stab:
                    damage = tuning.Wickstrider.StabDamage;
                    return CreatureCombat.StabHits(creature, player, tuning);
                case CreatureMode.Sweep:
                    damage = tuning.Wickstrider.SweepDamage;
                    return CreatureCombat.SweepHits(creature, player, tuning);
                default:
                    damage = 0f;
                    return false;
            }
        }

        /// <summary>What everyone sees and hears when an attack lands, or when a creature comes down.</summary>
        /// <returns>False if it shows itself, as a charge does.</returns>
        public static bool TryDescribe(in CreatureState creature, CreatureTuning tuning, out CombatEvent landed)
        {
            CreatureBody body = creature.Body;
            CombatEvent? described = creature.Mode switch
            {
                CreatureMode.Spit or CreatureMode.Spiral => new CombatEvent(CombatEventKind.BoltFired, creature.ToWorld(body.Muzzle)),
                CreatureMode.Stomp => new CombatEvent(CombatEventKind.StompLanded, creature.Position, amount: tuning.StompRange),
                CreatureMode.Stab => new CombatEvent(CombatEventKind.StabLanded, creature.Target + Vector3.down, amount: tuning.Wickstrider.StabRadius),
                CreatureMode.Fallen => new CombatEvent(CombatEventKind.CreatureFell, creature.Position, amount: FallWave),
                CreatureMode.Pulse => new CombatEvent(CombatEventKind.PulseLanded, creature.ToWorld(body.Centre),
                    amount: body.Reach + tuning.PulseOf(creature.Kind).Range),
                _ => null,
            };
            landed = described ?? default;
            return described.HasValue;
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
            player.DartsUsed = CreatureCombat.Refill(player.DartsUsed, tuning);
            damage = CreatureCombat.StrikeDamage(player.Velocity.magnitude, tuning);
            return true;
        }

        /// <summary>Finds a weak point that is within reach, but covered by armour. Asked once, when a strike starts.</summary>
        public static bool StrikesArmour(in PlayerState player, in PlayerState previous, IReadOnlyList<CreatureState> herd,
            CreatureTuning tuning, MovementTuning movement, out int creature, out int ember)
        {
            creature = ember = -1;
            bool starts = player.StrikeTimer > previous.StrikeTimer && !player.StrikeSpent;
            for (int i = 0; starts && creature < 0 && i < herd.Count; i++)
            {
                if (CreatureCombat.TryFindEmber(herd[i], PlayerMotor.Chest(previous, movement), PlayerMotor.Chest(player, movement),
                    tuning, out ember, out _, shut: true))
                {
                    creature = i;
                }
            }

            return creature >= 0;
        }

        /// <summary>
        /// Steps the player's launcher. Call it after the player has moved and before the creatures do: the
        /// player aimed from where they stood, at where the creatures still are.
        /// </summary>
        /// <param name="tuning">The player's own, with the launcher they carry.</param>
        /// <param name="shots">Receives one entry for each dart that left the launcher.</param>
        /// <param name="empty">True if the player tried, but has no darts left.</param>
        public static void Shoot(ref PlayerState player, in PlayerState previous, IReadOnlyList<CreatureState> herd,
            CreatureTuning tuning, MovementTuning movement, IWorldQuery world, float deltaTime, List<DartShot> shots, out bool empty)
        {
            shots.Clear();
            if (CreatureCombat.StepLauncher(ref player, previous.FireHeld, tuning, deltaTime, out empty))
            {
                Trace(PlayerMotor.Chest(previous, movement), player.FireAim, herd, tuning, world, shots);
            }
        }

        /// <summary>Where all darts of one press end.</summary>
        public static void Trace(Vector3 from, Vector3 aim, IReadOnlyList<CreatureState> herd, CreatureTuning tuning,
            IWorldQuery world, List<DartShot> shots)
        {
            for (int i = 0; i < tuning.DartPellets; i++)
            {
                shots.Add(Trace(from, LoadoutRules.PelletDirection(aim, i, tuning), herd, tuning, world));
            }
        }

        /// <summary>Where a dart ends. It flies so fast that it gets there at once.</summary>
        public static DartShot Trace(Vector3 from, Vector3 direction, IReadOnlyList<CreatureState> herd, CreatureTuning tuning, IWorldQuery world)
        {
            var shot = new DartShot { Direction = direction, Creature = -1, Ember = -1 };
            float distance = tuning.DartRange;
            shot.Blocked = world.Raycast(from, direction, distance, out SurfaceHit wall);
            distance = shot.Blocked ? wall.Distance : distance;
            for (int i = 0; i < herd.Count; i++)
            {
                if (CreatureCombat.TryFindEmberAhead(herd[i], from, direction, ref distance, out int ember))
                {
                    shot.Creature = i;
                    shot.Ember = ember;
                }
            }

            shot.End = from + direction * distance;
            return shot;
        }

        private static int Holder(in GrappleLine line, in GrappleLine before, IReadOnlyList<CreatureState> herd)
        {
            if (!line.Attached || before.Attached)
            {
                return line.Creature;
            }

            for (int i = 0; i < herd.Count; i++)
            {
                if (herd[i].Alive && herd[i].Body.DistanceToSurface(herd[i].ToLocal(line.Anchor)) < Touching)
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
