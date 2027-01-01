using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>Moves one creature by one fixed step. Like the player's motor, it is a pure function.</summary>
    public static class CreatureMotor
    {
        /// <summary>Turning on the spot also moves the feet: metres of stride per degree.</summary>
        private const float StridePerDegree = 0.03f;

        public static CreatureState Step(CreatureState state, in CreatureCommand command, CreatureTuning tuning, float deltaTime)
        {
            state.ModeTime += deltaTime;
            state.AttackCooldown = Mathf.Max(0f, state.AttackCooldown - deltaTime);
            if (state.Mode == CreatureMode.Walk)
            {
                if (command.Attack != CreatureAttack.None && state.AttackCooldown <= 0f)
                {
                    Enter(ref state, ModeOf(command.Attack));
                }
            }
            else if (state.ModeTime >= Duration(state.Mode, tuning))
            {
                state.AttackCooldown = Cooldown(state.Mode, tuning);
                Enter(ref state, state.Mode == CreatureMode.Dying ? CreatureMode.Dead : CreatureMode.Walk);
            }

            bool walking = state.Mode == CreatureMode.Walk;
            bool aiming = (state.Mode == CreatureMode.Snap && state.ModeTime < tuning.SnapWindup) || state.Mode == CreatureMode.Spit;
            if (aiming)
            {
                state.Target = command.Target;
            }

            Vector3 facing = Vector3.ProjectOnPlane(command.Facing, Vector3.up);
            if ((walking || aiming) && facing.sqrMagnitude > 0.0001f)
            {
                float target = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
                float turned = Mathf.MoveTowardsAngle(state.Yaw, target, tuning.TurnRate * deltaTime);
                state.Stride += Mathf.Abs(Mathf.DeltaAngle(state.Yaw, turned)) * StridePerDegree;
                state.Yaw = Mathf.Repeat(turned, 360f);
            }

            Vector3 wanted = Vector3.zero;
            if (walking && command.Move.sqrMagnitude > 0.0001f)
            {
                // Turn first, then walk, so that it does not slide sideways.
                Vector3 move = Vector3.ClampMagnitude(command.Move, 1f);
                float aligned = Mathf.Clamp01(Vector3.Dot(state.Rotation * Vector3.forward, move.normalized));
                wanted = move * (tuning.HuntSpeed * aligned);
            }

            state.Velocity = Vector3.MoveTowards(state.Velocity, wanted, tuning.Acceleration * deltaTime);
            state.Position += state.Velocity * deltaTime;
            state.Stride += state.Velocity.magnitude * deltaTime;
            return state;
        }

        /// <summary>
        /// True in a step in which the current attack lands. A volley lands once for every shot, and its
        /// interval is always longer than a step.
        /// </summary>
        public static bool Lands(in CreatureState previous, in CreatureState current, CreatureTuning tuning)
        {
            float windup = Windup(current.Mode, tuning);
            if (previous.Mode != current.Mode || windup <= 0f)
            {
                return false;
            }

            int landings = current.Mode == CreatureMode.Spit ? tuning.SpitShots : 1;
            for (int i = 0; i < landings; i++)
            {
                float time = windup + i * tuning.SpitInterval;
                if (previous.ModeTime < time && current.ModeTime >= time)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True while an attack is announced and can still be evaded.</summary>
        public static bool IsWindingUp(in CreatureState state, CreatureTuning tuning)
        {
            return state.ModeTime < Windup(state.Mode, tuning);
        }

        /// <summary>Damages one weak point. Bursting one interrupts the creature, and bursting the last one kills it.</summary>
        /// <returns>True if the weak point burst.</returns>
        public static bool Damage(ref CreatureState state, int ember, float amount)
        {
            if (!state.Alive || state.Embers[ember] <= 0f)
            {
                return false;
            }

            state.Embers[ember] = Mathf.Max(0f, state.Embers[ember] - amount);
            if (state.Embers[ember] > 0f)
            {
                return false;
            }

            Enter(ref state, state.EmbersLeft == 0 ? CreatureMode.Dying : CreatureMode.Stagger);
            return true;
        }

        private static void Enter(ref CreatureState state, CreatureMode mode)
        {
            state.Mode = mode;
            state.ModeTime = 0f;
        }

        private static CreatureMode ModeOf(CreatureAttack attack)
        {
            return attack switch
            {
                CreatureAttack.Stomp => CreatureMode.Stomp,
                CreatureAttack.Snap => CreatureMode.Snap,
                CreatureAttack.Pulse => CreatureMode.Pulse,
                CreatureAttack.Spit => CreatureMode.Spit,
                _ => CreatureMode.Walk,
            };
        }

        /// <summary>Time from the start of an attack until it lands. 0 for everything that is not an attack.</summary>
        private static float Windup(CreatureMode mode, CreatureTuning tuning)
        {
            return mode switch
            {
                CreatureMode.Stomp => tuning.StompWindup,
                CreatureMode.Snap => tuning.SnapWindup,
                CreatureMode.Pulse => tuning.PulseWindup,
                CreatureMode.Spit => tuning.SpitWindup,
                _ => 0f,
            };
        }

        private static float Cooldown(CreatureMode mode, CreatureTuning tuning)
        {
            return mode switch
            {
                CreatureMode.Stomp => tuning.StompCooldown,
                CreatureMode.Snap => tuning.SnapCooldown,
                CreatureMode.Pulse => tuning.PulseCooldown,
                CreatureMode.Spit => tuning.SpitCooldown,
                _ => 0f,
            };
        }

        private static float Duration(CreatureMode mode, CreatureTuning tuning)
        {
            return mode switch
            {
                CreatureMode.Stomp => tuning.StompTime,
                CreatureMode.Snap => tuning.SnapTime,
                CreatureMode.Pulse => tuning.PulseTime,
                CreatureMode.Spit => tuning.SpitWindup + tuning.SpitShots * tuning.SpitInterval + 0.2f,
                CreatureMode.Stagger => tuning.StaggerTime,
                CreatureMode.Dying => tuning.DyingTime,
                _ => float.PositiveInfinity,
            };
        }
    }
}
