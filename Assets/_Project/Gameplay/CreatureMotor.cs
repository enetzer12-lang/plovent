using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>Moves one creature by one fixed step. Like the player's motor, it is a pure function.</summary>
    public static class CreatureMotor
    {
        /// <summary>Turning on the spot also moves the feet: metres of stride per degree.</summary>
        private const float StridePerDegree = 0.03f;

        /// <summary>A charging creature follows the bends of a street, whatever its normal turn rate.</summary>
        private const float ChargeTurnRate = 200f;

        /// <summary>How fast a dying creature comes down, in metres per second.</summary>
        private const float DeathFallSpeed = 16f;

        public static CreatureState Step(CreatureState state, in CreatureCommand command, CreatureTuning tuning, float deltaTime)
        {
            CreatureGait gait = tuning.GaitOf(state.Kind);
            state.ModeTime += deltaTime;
            state.AttackCooldown = Mathf.Max(0f, state.AttackCooldown - deltaTime);
            LightUpAgain(ref state, tuning, deltaTime);
            if (state.Mode == CreatureMode.Walk)
            {
                if (command.Attack != CreatureAttack.None && state.AttackCooldown <= 0f)
                {
                    Enter(ref state, ModeOf(command.Attack));
                }
            }
            else if (state.ModeTime >= Duration(state, tuning) || (IsCharging(state, tuning) && command.Move == Vector3.zero))
            {
                Leave(ref state, tuning);
            }

            state.Drop = DropOf(state, tuning, deltaTime);
            bool walking = state.Mode == CreatureMode.Walk;
            bool charging = IsCharging(state, tuning);
            bool aiming = IsAiming(state, tuning);
            if (aiming)
            {
                state.Target = command.Target;
            }

            Vector3 facing = Vector3.ProjectOnPlane(command.Facing, Vector3.up);
            if ((walking || aiming || charging) && facing.sqrMagnitude > 0.0001f)
            {
                float target = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
                float turned = Mathf.MoveTowardsAngle(state.Yaw, target, (charging ? ChargeTurnRate : gait.TurnRate) * deltaTime);
                state.Stride += Mathf.Abs(Mathf.DeltaAngle(state.Yaw, turned)) * StridePerDegree;
                state.Yaw = Mathf.Repeat(turned, 360f);
            }

            Vector3 wanted = Vector3.zero;
            if (walking && command.Move.sqrMagnitude > 0.0001f)
            {
                // Turn first, then walk, so that it does not slide sideways.
                Vector3 move = Vector3.ClampMagnitude(command.Move, 1f);
                float aligned = Mathf.Clamp01(Vector3.Dot(state.Rotation * Vector3.forward, move.normalized));
                wanted = move * (gait.HuntSpeed * aligned);
            }
            else if (charging)
            {
                wanted = command.Move.normalized * tuning.Kilnhorn.ChargeSpeed;
            }

            bool hard = state.Mode is CreatureMode.Charge or CreatureMode.Overheat;
            float acceleration = hard ? tuning.Kilnhorn.ChargeAcceleration : gait.Acceleration;
            state.Velocity = Vector3.MoveTowards(state.Velocity, wanted, acceleration * deltaTime);
            state.Position += state.Velocity * deltaTime;
            state.Stride += state.Velocity.magnitude * deltaTime;
            return state;
        }

        /// <summary>
        /// True in a step in which the current attack can hit. A volley lands once for every shot, and its
        /// interval is always longer than a step. A charge and a sweep can hit in every step of their way.
        /// </summary>
        public static bool Lands(in CreatureState previous, in CreatureState current, CreatureTuning tuning)
        {
            if (previous.Mode != current.Mode)
            {
                return false;
            }

            float windup = Windup(current, tuning);
            switch (current.Mode)
            {
                case CreatureMode.Charge:
                    return current.ModeTime >= windup;
                case CreatureMode.Sweep:
                    return current.ModeTime >= windup && previous.ModeTime < windup + tuning.Wickstrider.SweepDuration;
                case CreatureMode.Spit:
                case CreatureMode.Spiral:
                    return ShotsFired(current, tuning) > ShotsFired(previous, tuning);
                case CreatureMode.Fallen:
                    windup = tuning.Wickstrider.FallTime;
                    break;
            }

            return windup > 0f && previous.ModeTime < windup && current.ModeTime >= windup;
        }

        /// <summary>How many shots of the current volley have left so far.</summary>
        public static int ShotsFired(in CreatureState state, CreatureTuning tuning)
        {
            bool spiral = state.Mode == CreatureMode.Spiral;
            int shots = spiral ? tuning.Gloamdrift.SpiralShots : tuning.SpitShots;
            float interval = spiral ? tuning.Gloamdrift.SpiralInterval : tuning.SpitInterval;
            float windup = Windup(state, tuning);
            int fired = 0;
            while (fired < shots && state.ModeTime >= windup + fired * interval)
            {
                fired++;
            }

            return fired;
        }

        /// <summary>True while an attack is announced and can still be evaded.</summary>
        public static bool IsWindingUp(in CreatureState state, CreatureTuning tuning)
        {
            return state.ModeTime < Windup(state, tuning);
        }

        /// <summary>True while a Kilnhorn runs, after its wind-up.</summary>
        public static bool IsCharging(in CreatureState state, CreatureTuning tuning)
        {
            return state.Mode == CreatureMode.Charge && !IsWindingUp(state, tuning);
        }

        /// <summary>
        /// Damages one weak point. Bursting one interrupts the creature, and bursting the last one kills it. It
        /// does not ask whether armour covers it, because a server hears of a strike a little late.
        /// </summary>
        /// <returns>True if the weak point burst.</returns>
        public static bool Damage(ref CreatureState state, int ember, float amount, CreatureTuning tuning)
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

            bool strider = state.Kind == CreatureKind.Wickstrider;
            if (state.EmbersLeft == 0 || (strider && ember == CreatureBody.Crown))
            {
                state.Embers = default;
                state.Relight = 0f;
                Enter(ref state, CreatureMode.Dying);
            }
            else if (strider && state.Embers[CreatureBody.LeftKnee] <= 0f && state.Embers[CreatureBody.RightKnee] <= 0f)
            {
                Enter(ref state, CreatureMode.Fallen);
            }
            else
            {
                bool drifts = state.Kind == CreatureKind.Gloamdrift;
                state.Relight = drifts && state.Relight <= 0f ? tuning.Gloamdrift.RelightTime : state.Relight;
                Enter(ref state, CreatureMode.Stagger);
            }

            return true;
        }

        private static void Leave(ref CreatureState state, CreatureTuning tuning)
        {
            state.AttackCooldown = Cooldown(state, tuning);
            if (state.Mode == CreatureMode.Rise)
            {
                // It stands on its knees again, so they burn again.
                Vector3 full = tuning.EmberHealthOf(state.Kind);
                state.Embers.x = full.x;
                state.Embers.y = full.y;
            }

            Enter(ref state, state.Mode switch
            {
                CreatureMode.Dying => CreatureMode.Dead,
                CreatureMode.Charge => CreatureMode.Overheat,
                CreatureMode.Fallen => CreatureMode.Rise,
                _ => CreatureMode.Walk,
            });
        }

        /// <summary>Whoever is too slow finds every burst lantern of a Gloamdrift burning again.</summary>
        private static void LightUpAgain(ref CreatureState state, CreatureTuning tuning, float deltaTime)
        {
            if (state.Relight <= 0f)
            {
                return;
            }

            state.Relight = Mathf.Max(0f, state.Relight - deltaTime);
            for (int i = 0; state.Relight <= 0f && i < state.Body.Embers.Count; i++)
            {
                state.Embers[i] = state.Embers[i] > 0f ? state.Embers[i] : tuning.EmberHealthOf(state.Kind)[i];
            }
        }

        private static float DropOf(in CreatureState state, CreatureTuning tuning, float deltaTime)
        {
            WickstriderTuning strider = tuning.Wickstrider;
            switch (state.Mode)
            {
                case CreatureMode.Fallen:
                    float fallen = Mathf.Clamp01(state.ModeTime / strider.FallTime);
                    return strider.FallDrop * fallen * fallen;
                case CreatureMode.Rise:
                    return strider.FallDrop * (1f - Mathf.SmoothStep(0f, 1f, state.ModeTime / strider.RiseTime));
                case CreatureMode.Dying:
                    float lowest = state.Kind switch
                    {
                        CreatureKind.Wickstrider => strider.FallDrop,
                        CreatureKind.Gloamdrift => tuning.Gloamdrift.DeathDrop,
                        _ => 0f,
                    };
                    return Mathf.MoveTowards(state.Drop, lowest, DeathFallSpeed * deltaTime);
                case CreatureMode.Dead:
                    return state.Drop;
                default:
                    return 0f;
            }
        }

        /// <summary>It still turns to its target, and the target may still move.</summary>
        private static bool IsAiming(in CreatureState state, CreatureTuning tuning)
        {
            return state.Mode switch
            {
                CreatureMode.Spit => true,
                CreatureMode.Stab => state.ModeTime < tuning.Wickstrider.StabWindup - tuning.Wickstrider.StabLock,
                CreatureMode.Snap or CreatureMode.Charge or CreatureMode.Sweep or CreatureMode.Spiral => IsWindingUp(state, tuning),
                _ => false,
            };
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
                CreatureAttack.Charge => CreatureMode.Charge,
                CreatureAttack.Stab => CreatureMode.Stab,
                CreatureAttack.Sweep => CreatureMode.Sweep,
                CreatureAttack.Spiral => CreatureMode.Spiral,
                _ => CreatureMode.Walk,
            };
        }

        /// <summary>Time from the start of an attack until it lands. 0 for everything that is not an attack.</summary>
        private static float Windup(in CreatureState state, CreatureTuning tuning)
        {
            return state.Mode switch
            {
                CreatureMode.Stomp => tuning.StompWindup,
                CreatureMode.Snap => tuning.SnapWindup,
                CreatureMode.Pulse => tuning.PulseOf(state.Kind).Windup,
                CreatureMode.Spit => tuning.SpitWindup,
                CreatureMode.Charge => tuning.Kilnhorn.ChargeWindup,
                CreatureMode.Stab => tuning.Wickstrider.StabWindup,
                CreatureMode.Sweep => tuning.Wickstrider.SweepWindup,
                CreatureMode.Spiral => tuning.Gloamdrift.SpiralWindup,
                _ => 0f,
            };
        }

        private static float Cooldown(in CreatureState state, CreatureTuning tuning)
        {
            return state.Mode switch
            {
                CreatureMode.Stomp => tuning.StompCooldown,
                CreatureMode.Snap => tuning.SnapCooldown,
                CreatureMode.Pulse => tuning.PulseOf(state.Kind).Cooldown,
                CreatureMode.Spit => tuning.SpitCooldown,
                CreatureMode.Overheat => tuning.Kilnhorn.OverheatCooldown,
                CreatureMode.Stab => tuning.Wickstrider.StabCooldown,
                CreatureMode.Sweep => tuning.Wickstrider.SweepCooldown,
                CreatureMode.Spiral => tuning.Gloamdrift.SpiralCooldown,
                _ => 0f,
            };
        }

        private static float Duration(in CreatureState state, CreatureTuning tuning)
        {
            const float recoil = 0.2f;
            return state.Mode switch
            {
                CreatureMode.Stomp => tuning.StompTime,
                CreatureMode.Snap => tuning.SnapTime,
                CreatureMode.Pulse => tuning.PulseOf(state.Kind).Time,
                CreatureMode.Spit => tuning.SpitWindup + tuning.SpitShots * tuning.SpitInterval + recoil,
                CreatureMode.Charge => tuning.Kilnhorn.ChargeWindup + tuning.Kilnhorn.ChargeTime,
                CreatureMode.Stab => tuning.Wickstrider.StabTime,
                CreatureMode.Sweep => tuning.Wickstrider.SweepTime,
                CreatureMode.Spiral => tuning.Gloamdrift.SpiralWindup + tuning.Gloamdrift.SpiralShots * tuning.Gloamdrift.SpiralInterval + recoil,
                CreatureMode.Stagger => state.Kind == CreatureKind.Gloamdrift ? tuning.Gloamdrift.StaggerTime : tuning.StaggerTime,
                CreatureMode.Overheat => tuning.Kilnhorn.OverheatTime,
                CreatureMode.Fallen => tuning.Wickstrider.FallenTime,
                CreatureMode.Rise => tuning.Wickstrider.RiseTime,
                CreatureMode.Dying => tuning.DyingTime,
                _ => float.PositiveInfinity,
            };
        }
    }
}
