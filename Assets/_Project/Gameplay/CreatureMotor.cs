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
                    Enter(ref state, command.Attack == CreatureAttack.Stomp ? CreatureMode.Stomp : CreatureMode.Lash);
                }
            }
            else if (state.ModeTime >= Duration(state.Mode, tuning))
            {
                state.AttackCooldown = state.Mode is CreatureMode.Stomp or CreatureMode.Lash ? tuning.AttackCooldown : 0f;
                Enter(ref state, state.Mode == CreatureMode.Dying ? CreatureMode.Dead : CreatureMode.Walk);
            }

            bool walking = state.Mode == CreatureMode.Walk;
            bool aiming = state.Mode == CreatureMode.Lash && state.ModeTime < tuning.LashWindup;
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

        /// <summary>True in the one step in which the current attack lands.</summary>
        public static bool Lands(in CreatureState previous, in CreatureState current, CreatureTuning tuning)
        {
            float windup = current.Mode switch
            {
                CreatureMode.Stomp => tuning.StompWindup,
                CreatureMode.Lash => tuning.LashWindup,
                _ => float.PositiveInfinity,
            };
            return previous.Mode == current.Mode && previous.ModeTime < windup && current.ModeTime >= windup;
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

        private static float Duration(CreatureMode mode, CreatureTuning tuning)
        {
            return mode switch
            {
                CreatureMode.Stomp => tuning.StompTime,
                CreatureMode.Lash => tuning.LashTime,
                CreatureMode.Stagger => tuning.StaggerTime,
                CreatureMode.Dying => tuning.DyingTime,
                _ => float.PositiveInfinity,
            };
        }
    }
}
