using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>What one player does to another. Pure rules without a scene.</summary>
    public static class PlayerCombat
    {
        /// <summary>A knocked out player just came back. Until this ends, no player can hurt them, and they hurt nobody.</summary>
        public static bool IsFresh(in PlayerState player, CreatureTuning tuning)
        {
            return player.RecoverTimer > tuning.RecoverDelay;
        }

        /// <summary>A knocked out player, back at their spawn point. Everyone starts there, so they need a moment.</summary>
        public static PlayerState Return(Vector3 spawnPoint, CreatureTuning tuning)
        {
            PlayerState state = PlayerState.At(spawnPoint);
            state.RecoverTimer = tuning.RecoverDelay + tuning.SpawnTruce;
            return state;
        }

        public static float StrikeDamage(float speed, CreatureTuning tuning)
        {
            return Mathf.Lerp(tuning.SlowDuelDamage, tuning.FastDuelDamage,
                Mathf.InverseLerp(tuning.SlowStrikeSpeed, tuning.FastStrikeSpeed, speed));
        }

        /// <summary>Finds the nearest player within reach of a strike, unless a wall is in between.</summary>
        /// <param name="others">Where the feet of the other players are.</param>
        /// <returns>The index of that player, or -1.</returns>
        public static int FindStruck(in PlayerState player, in PlayerState previous, IReadOnlyList<Vector3> others,
            CreatureTuning tuning, MovementTuning movement, IWorldQuery world)
        {
            int struck = -1;
            if (!CreatureCombat.CanHit(player, tuning))
            {
                return struck;
            }

            Vector3 from = PlayerMotor.Chest(previous, movement);
            Vector3 to = PlayerMotor.Chest(player, movement);
            float nearest = tuning.StrikeReach;
            for (int i = 0; i < others.Count; i++)
            {
                Vector3 chest = others[i] + Vector3.up * movement.ChestHeight;
                float gap = CreatureShape.DistanceToSegment(chest, from, to) - movement.Radius;
                Vector3 way = chest - to;
                if (gap <= nearest && !world.Raycast(to, way.normalized, way.magnitude, out _))
                {
                    struck = i;
                    nearest = gap;
                }
            }

            return struck;
        }

        /// <summary>Whether a straight line meets a player before the given distance, which then becomes shorter.</summary>
        /// <param name="direction">Length 1.</param>
        /// <param name="feet">Where the player stands.</param>
        public static bool IsAhead(Vector3 from, Vector3 direction, Vector3 feet, CreatureTuning tuning,
            MovementTuning movement, ref float distance)
        {
            // The closest points of the line and of the axis of the body.
            float low = movement.Radius;
            float high = movement.Height - movement.Radius;
            Vector3 offset = from - feet;
            float level = 1f - direction.y * direction.y;
            float along = level > 0.0001f ? Mathf.Max(0f, (direction.y * offset.y - Vector3.Dot(direction, offset)) / level) : 0f;
            Vector3 middle = feet + Vector3.up * Mathf.Clamp(offset.y + direction.y * along, low, high);
            along = Vector3.Dot(middle - from, direction);

            float depth = tuning.DuelDartRadius * tuning.DuelDartRadius - (middle - from - direction * along).sqrMagnitude;
            float surface = Mathf.Max(0f, along - Mathf.Sqrt(Mathf.Max(0f, depth)));
            if (depth < 0f || along < 0f || surface >= distance)
            {
                return false;
            }

            distance = surface;
            return true;
        }

        /// <summary>A strike throws the other player away from the attacker and cuts their lines.</summary>
        public static Vector3 Push(Vector3 attacker, Vector3 victim, CreatureTuning tuning)
        {
            var away = new Vector3(victim.x - attacker.x, 0f, victim.z - attacker.z);
            return (away.normalized + Vector3.up * 0.6f) * tuning.Knockback;
        }

        /// <summary>
        /// A dart only takes health. It neither stops the player nor protects them from the next hit, as the
        /// hits of creatures do. Otherwise a weak dart would be a shield against a strike.
        /// </summary>
        /// <param name="damage">Of the attacker's dart.</param>
        /// <param name="tuning">The victim's own, because their loadout decides their health.</param>
        /// <returns>True if this knocked them out.</returns>
        public static bool Sting(ref PlayerState player, float damage, CreatureTuning tuning)
        {
            // A little less than the protected time, because rounding could otherwise protect them after all.
            const float margin = 0.01f;
            player.Damage += damage;
            player.RecoverTimer = Mathf.Max(player.RecoverTimer, tuning.RecoverDelay - tuning.MercyTime - margin);
            return player.Damage >= tuning.PlayerHealth;
        }
    }
}
