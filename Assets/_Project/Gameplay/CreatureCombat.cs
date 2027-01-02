using System.Collections.Generic;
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

        /// <summary>Runs once per step, after the player has moved.</summary>
        /// <param name="empty">True if the player tried to fire without any darts left.</param>
        /// <returns>True if a dart leaves the launcher in this step.</returns>
        public static bool StepLauncher(ref PlayerState state, bool wasHeld, CreatureTuning tuning, float deltaTime, out bool empty)
        {
            state.FireTimer = Mathf.Max(0f, state.FireTimer - deltaTime);
            bool pressed = state.FireHeld && !wasHeld && state.FireTimer <= 0f;
            empty = pressed && state.DartsUsed >= tuning.Darts;
            if (!pressed || empty)
            {
                return false;
            }

            state.DartsUsed++;
            state.FireTimer = tuning.DartInterval;
            return true;
        }

        /// <summary>How many darts count as used after a strike that hits has given some back.</summary>
        public static int Refill(int used, CreatureTuning tuning)
        {
            return Mathf.Max(0, used - Mathf.CeilToInt(tuning.Darts * tuning.DartRefill));
        }

        /// <summary>Finds the first weak point on a straight line, if one is closer than the given distance.</summary>
        public static bool TryFindEmberAhead(in CreatureState creature, Vector3 from, Vector3 direction, ref float distance, out int ember)
        {
            ember = -1;
            IReadOnlyList<Vector3> embers = creature.Body.Embers;
            for (int i = 0; i < embers.Count; i++)
            {
                if (!creature.IsOpen(i))
                {
                    continue;
                }

                Vector3 offset = creature.ToWorld(embers[i]) - from;
                float along = Vector3.Dot(offset, direction);
                float depth = CreatureShape.EmberRadius * CreatureShape.EmberRadius - (offset - direction * along).sqrMagnitude;
                if (depth < 0f || along < 0f)
                {
                    continue;
                }

                float surface = Mathf.Max(0f, along - Mathf.Sqrt(depth));
                if (surface < distance)
                {
                    distance = surface;
                    ember = i;
                }
            }

            return ember >= 0;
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
        /// <param name="shut">Looks for the ones that armour covers instead of the open ones.</param>
        public static bool TryFindEmber(in CreatureState creature, Vector3 from, Vector3 to, CreatureTuning tuning,
            out int ember, out float distance, bool shut = false)
        {
            ember = -1;
            distance = tuning.StrikeReach;
            IReadOnlyList<Vector3> embers = creature.Body.Embers;
            for (int i = 0; i < embers.Count; i++)
            {
                float gap = CreatureShape.DistanceToSegment(creature.ToWorld(embers[i]), from, to) - CreatureShape.EmberRadius;
                bool counts = shut ? creature.Alive && creature.IsShut(i) : creature.IsOpen(i);
                if (counts && gap <= distance)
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

        /// <summary>
        /// The head covers the front and the tail covers the back, as long as the tail's ember glows. Nothing
        /// covers the sides. Players near the ground are safe from it, but not from the stomp.
        /// </summary>
        public static bool SnapHits(in CreatureState creature, Vector3 feet, CreatureTuning tuning)
        {
            Vector3 local = creature.ToLocal(feet);
            if (local.y <= tuning.StompHeight || local.y >= CreatureShape.Head.y + 3f || Flat(local).magnitude > tuning.SnapRange)
            {
                return false;
            }

            float angle = Vector3.Angle(Vector3.forward, Flat(local));
            return angle <= tuning.SnapFrontHalfAngle
                || (creature.Embers[CreatureShape.TailEmber] > 0f && angle >= 180f - tuning.SnapBackHalfAngle);
        }

        /// <summary>The pulse runs along every line that holds on to the body, and jumps over to players next to it.</summary>
        public static bool PulseHits(in CreatureState creature, int id, in PlayerState player, CreatureTuning tuning)
        {
            return HoldsOn(player, id)
                || DistanceTo(creature, player) <= tuning.PulseOf(creature.Kind).Range;
        }

        /// <summary>From a player's middle to the surface of the body.</summary>
        public static float DistanceTo(in CreatureState creature, in PlayerState player)
        {
            return creature.Body.DistanceToSurface(creature.ToLocal(player.Position + Vector3.up));
        }

        /// <summary>A charge hits everyone in front of it and beside it, except a player who rides on its back.</summary>
        public static bool ChargeHits(in CreatureState creature, in PlayerState player, CreatureTuning tuning)
        {
            return DistanceTo(creature, player) <= tuning.Kilnhorn.ChargeReach && !StandsOn(creature, player);
        }

        public static bool StabHits(in CreatureState creature, in PlayerState player, CreatureTuning tuning)
        {
            return Vector3.Distance(player.Position + Vector3.up, creature.Target) <= tuning.Wickstrider.StabRadius;
        }

        /// <summary>Where the long arm points during a sweep, in degrees to the right of forward.</summary>
        public static float SweepAngle(in CreatureState creature, CreatureTuning tuning)
        {
            WickstriderTuning strider = tuning.Wickstrider;
            return Mathf.Lerp(-strider.SweepHalfAngle, strider.SweepHalfAngle,
                (creature.ModeTime - strider.SweepWindup) / strider.SweepDuration);
        }

        /// <summary>High enough and close enough for the long arm.</summary>
        public static bool IsInSweep(in CreatureState creature, Vector3 feet, CreatureTuning tuning)
        {
            Vector3 local = creature.ToLocal(feet + Vector3.up);
            return local.y >= tuning.Wickstrider.SweepLow && local.y <= tuning.Wickstrider.SweepHigh
                && Flat(local).magnitude <= tuning.Wickstrider.SweepRange;
        }

        /// <summary>The arm hits a player when it comes past them, and not before.</summary>
        public static bool SweepHits(in CreatureState creature, in PlayerState player, CreatureTuning tuning)
        {
            Vector3 local = Flat(creature.ToLocal(player.Position));
            Vector3 arm = Quaternion.Euler(0f, SweepAngle(creature, tuning), 0f) * Vector3.forward * tuning.Wickstrider.SweepRange;
            return IsInSweep(creature, player.Position, tuning)
                && CreatureShape.DistanceToSegment(local, Vector3.zero, arm) <= tuning.Wickstrider.SweepWidth;
        }

        public static bool HoldsOn(in PlayerState player, int id)
        {
            return (player.Left.Attached && player.Left.Creature == id + 1)
                || (player.Right.Attached && player.Right.Creature == id + 1);
        }

        /// <summary>Where a player will be if they keep doing what they did in the last step.</summary>
        public static Vector3 Predict(in PlayerState previous, in PlayerState current, float ahead, float deltaTime)
        {
            // A fall or a swing bends the path. Limited, because a landing or a hit is a sudden jump in speed.
            Vector3 bend = Vector3.ClampMagnitude((current.Velocity - previous.Velocity) / deltaTime, 40f);
            return current.Position + current.Velocity * ahead + bend * (0.5f * ahead * ahead);
        }

        /// <summary>The point to aim at so that a bolt meets the player's middle, if they do not react.</summary>
        /// <param name="lead">How long after the player's current step the bolt is fired, in seconds.</param>
        public static Vector3 AimAhead(Vector3 muzzle, in PlayerState previous, in PlayerState current, CreatureTuning tuning,
            float ground, float deltaTime, float lead = 0f)
        {
            Vector3 point = current.Position;
            for (int i = 0; i < 3; i++)
            {
                float flight = Mathf.Min(Vector3.Distance(muzzle, point) / tuning.BoltSpeed, tuning.AimAhead);
                point = Predict(previous, current, lead + flight, deltaTime);
                point.y = Mathf.Max(point.y, ground);
            }

            return point + Vector3.up;
        }

        /// <summary>The newest shot of the current volley.</summary>
        public static EmberBolt Fire(in CreatureState creature, int id, CreatureTuning tuning)
        {
            Vector3 muzzle = creature.ToWorld(creature.Body.Muzzle);
            Vector3 way = (creature.Target - muzzle).normalized;
            if (creature.Mode != CreatureMode.Spiral)
            {
                return new EmberBolt
                {
                    Id = id, Position = muzzle, Velocity = way * tuning.BoltSpeed, Lifetime = tuning.BoltLifetime, Damage = tuning.BoltDamage,
                };
            }

            GloamdriftTuning drift = tuning.Gloamdrift;
            int shot = CreatureMotor.ShotsFired(creature, tuning) - 1;
            way = Quaternion.Euler(0f, shot * drift.SpiralStep, 0f) * way;

            // It starts outside the body, which would stop it otherwise.
            return new EmberBolt
            {
                Id = id,
                Position = muzzle + way * (creature.Body.Reach + tuning.BoltRadius),
                Velocity = way * drift.SpiralBoltSpeed,
                Lifetime = drift.SpiralBoltLifetime,
                Damage = drift.SpiralDamage,
            };
        }

        /// <summary>Checks the whole way that the bolt and the player moved towards each other in this step.</summary>
        public static bool BoltHits(Vector3 boltFrom, Vector3 boltTo, in PlayerState previous, in PlayerState current, CreatureTuning tuning)
        {
            Vector3 from = boltFrom - previous.Position;
            Vector3 to = boltTo - current.Position;
            return CreatureShape.DistanceToSegment(Vector3.up, from, to) <= tuning.BoltRadius;
        }

        public static bool StandsOn(in CreatureState creature, in PlayerState player)
        {
            return player.Grounded && creature.Alive
                && creature.Body.DistanceToSurface(creature.ToLocal(player.Position)) < StandingOnDistance;
        }

        /// <summary>A building between the two protects the player. The creature's own body does not.</summary>
        public static bool CanReach(in CreatureState creature, in PlayerState player, MovementTuning movement, IWorldQuery world)
        {
            Vector3 chest = PlayerMotor.Chest(player, movement);
            Vector3 way = creature.ToWorld(creature.Body.Centre) - chest;
            return !world.Raycast(chest, way.normalized, way.magnitude, out SurfaceHit hit)
                || creature.Body.DistanceToSurface(creature.ToLocal(hit.Point)) < StandingOnDistance;
        }

        /// <summary>Just after a hit, nothing else can hit the player.</summary>
        public static bool IsSpared(in PlayerState player, CreatureTuning tuning)
        {
            return player.RecoverTimer > tuning.RecoverDelay - tuning.MercyTime;
        }

        /// <summary>The velocity of a player who is thrown away from a creature.</summary>
        public static Vector3 ThrowAway(in CreatureState creature, in PlayerState player, CreatureTuning tuning)
        {
            Vector3 away = Flat(player.Position - creature.Position);
            away = away.sqrMagnitude > 0.01f ? away.normalized : creature.Rotation * Vector3.back;
            return (away + Vector3.up * 0.6f) * tuning.Knockback;
        }

        /// <summary>Hurts a player, cuts their lines and sends them flying with the given velocity.</summary>
        /// <returns>True if this knocked them out.</returns>
        public static bool Hurt(ref PlayerState player, Vector3 velocity, float damage, CreatureTuning tuning)
        {
            player.Velocity = velocity;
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
