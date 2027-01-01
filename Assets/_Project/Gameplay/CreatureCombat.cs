using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>Who hits whom, and how hard. Pure rules without a scene.</summary>
    public static class CreatureCombat
    {
        private const float StandingOnDistance = 0.6f;

        /// <summary>Starts strikes and restores health. Runs once per step, after the player has moved.</summary>
        public static void StepPlayer(ref PlayerState state, bool wasHeld, CreatureTuning tuning, float deltaTime)
        {
            state.StrikeTimer = Mathf.Max(0f, state.StrikeTimer - deltaTime);
            if (state.StrikeHeld && !wasHeld && state.StrikeTimer <= 0f)
            {
                state.StrikeTimer = tuning.StrikeTime;
                state.StrikeSpent = false;
            }

            state.RecoverTimer = Mathf.Max(0f, state.RecoverTimer - deltaTime);
            if (state.RecoverTimer <= 0f)
            {
                state.Damage = Mathf.Max(0f, state.Damage - tuning.RecoverRate * deltaTime);
            }
        }

        public static bool CanHit(in PlayerState player, CreatureTuning tuning)
        {
            return !player.StrikeSpent && player.StrikeTimer > tuning.StrikeTime - tuning.StrikeActiveTime;
        }

        public static float StrikeDamage(float speed, CreatureTuning tuning)
        {
            return Mathf.Lerp(tuning.SlowStrikeDamage, tuning.FastStrikeDamage,
                Mathf.InverseLerp(tuning.SlowStrikeSpeed, tuning.FastStrikeSpeed, speed));
        }

        /// <summary>
        /// Finds the nearest weak point within reach of the way the chest moved in this step. Checking only
        /// where the step ends would let a fast player fly past one.
        /// </summary>
        public static bool TryFindEmber(in CreatureState creature, Vector3 from, Vector3 to, CreatureTuning tuning,
            out int ember, out float distance)
        {
            ember = -1;
            distance = tuning.StrikeReach;
            for (int i = 0; creature.Alive && i < CreatureShape.Embers.Length; i++)
            {
                float gap = CreatureShape.DistanceToSegment(creature.ToWorld(CreatureShape.Embers[i]), from, to)
                    - CreatureShape.EmberRadius;
                if (creature.Embers[i] > 0f && gap <= distance)
                {
                    ember = i;
                    distance = gap;
                }
            }

            return ember >= 0;
        }

        public static bool StompHits(in CreatureState creature, in PlayerState player, CreatureTuning tuning)
        {
            Vector3 offset = player.Position - creature.Position;
            return Mathf.Abs(offset.y) <= tuning.StompHeight && Flat(offset).magnitude <= tuning.StompRange;
        }

        public static bool LashHits(in CreatureState creature, in PlayerState player, CreatureTuning tuning)
        {
            Vector3 local = creature.ToLocal(player.Position);
            return local.y > tuning.StompHeight && local.y < CreatureShape.Head.y + 2f
                && Flat(local).magnitude <= tuning.LashRange
                && Vector3.Angle(Vector3.forward, Flat(local)) <= tuning.LashHalfAngle;
        }

        public static bool StandsOn(in CreatureState creature, in PlayerState player)
        {
            return player.Grounded && creature.Alive
                && CreatureShape.DistanceToSurface(creature.ToLocal(player.Position)) < StandingOnDistance;
        }

        /// <summary>A building between the two protects the player. The creature's own body does not.</summary>
        public static bool CanReach(in CreatureState creature, in PlayerState player, MovementTuning movement, IWorldQuery world)
        {
            Vector3 chest = PlayerMotor.Chest(player, movement);
            Vector3 way = creature.ToWorld(CreatureShape.BodyCentre) - chest;
            return !world.Raycast(chest, way.normalized, way.magnitude, out SurfaceHit hit)
                || CreatureShape.DistanceToSurface(creature.ToLocal(hit.Point)) < StandingOnDistance;
        }

        /// <summary>Hurts a player, throws them away from the creature and cuts their lines.</summary>
        /// <returns>True if this knocked them out.</returns>
        public static bool Hurt(ref PlayerState player, in CreatureState creature, float damage, CreatureTuning tuning)
        {
            Vector3 away = Flat(player.Position - creature.Position);
            away = away.sqrMagnitude > 0.01f ? away.normalized : creature.Rotation * Vector3.back;
            player.Velocity = (away + Vector3.up * 0.6f) * tuning.Knockback;
            player.Grounded = false;
            player.CoyoteTimer = 0f;
            player.Left = player.Right = default;
            player.Damage += damage;
            player.RecoverTimer = tuning.RecoverDelay;
            return player.Damage >= tuning.PlayerHealth;
        }

        private static Vector3 Flat(Vector3 vector)
        {
            return new Vector3(vector.x, 0f, vector.z);
        }
    }
}
