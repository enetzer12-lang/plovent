using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Moves one player by one fixed step. It is a pure function of state, command and world, so
    /// multiplayer can later replay steps and tests can run without a scene.
    /// </summary>
    public static class PlayerMotor
    {
        /// <summary>Gap kept between the body and surfaces, so sweeps never start inside them.</summary>
        public const float Skin = 0.02f;
        private const float GroundSnapDistance = 0.25f;
        private const float LeavingGroundSpeed = 0.5f;
        private const int MaxSlides = 5;
        private const int LineIterations = 4;
        private const float MinSteerSpeed = 1f;

        public static PlayerState Step(PlayerState state, in PlayerCommand command, MovementTuning tuning,
            IWorldQuery world, float deltaTime)
        {
            UpdateLine(ref state.Left, command.GrappleLeft, state.GrappleLeftHeld, state, command, tuning, world);
            UpdateLine(ref state.Right, command.GrappleRight, state.GrappleRightHeld, state, command, tuning, world);

            bool jumpPressed = command.Jump && !state.JumpHeld;
            state.CoyoteTimer = state.Grounded ? tuning.CoyoteTime : Mathf.Max(0f, state.CoyoteTimer - deltaTime);
            state.JumpBufferTimer = jumpPressed ? tuning.JumpBufferTime : Mathf.Max(0f, state.JumpBufferTimer - deltaTime);

            // A press that fires a line's reel in mid-air must not also be saved as a jump for later.
            if (state.AnyLineAttached && state.CoyoteTimer <= 0f)
            {
                state.JumpBufferTimer = 0f;
            }

            Vector3 wish = Quaternion.Euler(0f, command.Yaw, 0f)
                * Vector3.ClampMagnitude(new Vector3(command.Move.x, 0f, command.Move.y), 1f);

            if (state.JumpBufferTimer > 0f && state.CoyoteTimer > 0f)
            {
                state.Velocity.y = Mathf.Max(state.Velocity.y, 0f) + tuning.JumpSpeed;
                state.Grounded = false;
                state.CoyoteTimer = 0f;
                state.JumpBufferTimer = 0f;
            }

            Vector3 dash = Dash(ref state, command, tuning, deltaTime);
            bool reeling = command.Jump && state.AnyLineAttached;
            float startSpeed = state.Velocity.magnitude;
            float awayLeft = 0f;
            float awayRight = 0f;
            if (state.Grounded && !reeling)
            {
                AccelerateOnGround(ref state, wish, tuning, deltaTime);
            }
            else
            {
                Vector3 sideways = SidewaysInput(state, wish, tuning);
                awayLeft = SteeringAway(state.Left, state, sideways, tuning);
                awayRight = SteeringAway(state.Right, state, sideways, tuning);
                TurnFlight(ref state, wish, tuning, deltaTime);
                AccelerateInAir(ref state, wish, tuning, deltaTime);
            }

            ShortenLine(ref state.Left, state, reeling, awayLeft, tuning, deltaTime);
            ShortenLine(ref state.Right, state, reeling, awayRight, tuning, deltaTime);
            ApplyLines(ref state, startSpeed, Mathf.Max(awayLeft, awayRight), tuning, deltaTime);
            state.Velocity = Vector3.ClampMagnitude(state.Velocity, tuning.MaxSpeed);

            Slide(ref state, world, deltaTime);
            Shift(ref state, dash, world, deltaTime);
            FindGround(ref state, tuning, world);

            state.MoveInput = wish;
            state.JumpHeld = command.Jump;
            state.DashLeftHeld = command.DashLeft;
            state.DashRightHeld = command.DashRight;
            state.GrappleLeftHeld = command.GrappleLeft;
            state.GrappleRightHeld = command.GrappleRight;
            state.StrikeHeld = command.Strike;
            if (command.Fire && !state.FireHeld)
            {
                state.FireAim = command.FireAim;
            }

            state.FireHeld = command.Fire;
            return state;
        }

        public static Vector3 Chest(in PlayerState state, MovementTuning tuning)
        {
            return state.Position + Vector3.up * tuning.ChestHeight;
        }

        /// <summary>How much of the current dash is left: 1 at its start, 0 without one.</summary>
        public static float DashLeft(in PlayerState state, MovementTuning tuning)
        {
            return Mathf.Clamp01((state.DashTimer - tuning.DashInterval + tuning.DashTime) / tuning.DashTime);
        }

        /// <summary>How far the dash has recharged: 0 just after a press, 1 when it is ready.</summary>
        public static float DashCharge(in PlayerState state, MovementTuning tuning)
        {
            return 1f - Mathf.Clamp01(state.DashTimer / tuning.DashInterval);
        }

        /// <summary>Finds where a line fired now would attach. The crosshair uses the same rule.</summary>
        public static bool TryFindAnchor(in PlayerState state, Vector3 aim, MovementTuning tuning, IWorldQuery world,
            out Vector3 anchor)
        {
            anchor = default;
            if (aim.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            Vector3 chest = Chest(state, tuning);
            Vector3 direction = aim.normalized;
            if (!world.Raycast(chest, direction, tuning.MaxRange, out SurfaceHit hit)
                && !world.SphereCast(chest, tuning.AimAssistRadius, direction, tuning.MaxRange, out hit))
            {
                return false;
            }

            anchor = hit.Point;
            return true;
        }

        private static void UpdateLine(ref GrappleLine line, bool held, bool wasHeld, in PlayerState state,
            in PlayerCommand command, MovementTuning tuning, IWorldQuery world)
        {
            if (!held)
            {
                line = default;
            }
            else if (!wasHeld && TryFindAnchor(state, command.Aim, tuning, world, out Vector3 anchor))
            {
                line = new GrappleLine
                {
                    Attached = true,
                    Anchor = anchor,
                    Length = Mathf.Max(tuning.MinLineLength, Vector3.Distance(Chest(state, tuning), anchor)),
                };
            }
        }

        /// <summary>Starts a dash if asked to, and returns how far the current one shifts the player in this step.</summary>
        private static Vector3 Dash(ref PlayerState state, in PlayerCommand command, MovementTuning tuning, float deltaTime)
        {
            int side = (command.DashRight && !state.DashRightHeld ? 1 : 0) - (command.DashLeft && !state.DashLeftHeld ? 1 : 0);
            if (side != 0 && state.DashTimer <= 0f)
            {
                state.DashTimer = tuning.DashInterval;
                state.DashDirection = Quaternion.Euler(0f, command.Yaw, 0f) * new Vector3(side, 0f, 0f);
            }

            // The part flown after a given time is 1 - left * left, which starts fast and eases out. Taking the
            // difference makes one long step end in the same place as two short ones: servers combine steps.
            float before = DashLeft(state, tuning);
            state.DashTimer = Mathf.Max(0f, state.DashTimer - deltaTime);
            float after = DashLeft(state, tuning);
            return state.DashDirection * (tuning.DashDistance * (before * before - after * after));
        }

        /// <summary>
        /// Moves the body sideways without touching its velocity. So a dash never costs or adds momentum, also
        /// when a wall stops it, and it cannot make a strike hit harder. A line lets out as much as it needs.
        /// </summary>
        private static void Shift(ref PlayerState state, Vector3 offset, IWorldQuery world, float deltaTime)
        {
            float distance = offset.magnitude;
            if (distance < 0.00001f)
            {
                return;
            }

            if (state.Grounded)
            {
                // Along the slope, instead of into it or off it.
                offset = Vector3.ProjectOnPlane(offset, state.GroundNormal).normalized * distance;
            }

            PlayerState moved = state;
            moved.Velocity = offset / deltaTime;
            Slide(ref moved, world, deltaTime);
            state.Position = moved.Position;
        }

        private static void AccelerateOnGround(ref PlayerState state, Vector3 wish, MovementTuning tuning, float deltaTime)
        {
            // Run along the slope instead of into it.
            Vector3 target = Vector3.ProjectOnPlane(wish, state.GroundNormal).normalized * (wish.magnitude * tuning.RunSpeed);
            float speed = state.Velocity.magnitude;
            float rate = tuning.GroundAcceleration * tuning.MoveResponse;
            if (speed > tuning.RunSpeed * 1.05f)
            {
                // Sliding keeps momentum, but input still steers it, and input against it brakes.
                float against = Mathf.Clamp01(-Vector3.Dot(wish, state.Velocity / speed));
                rate = Mathf.Lerp(tuning.SlideDeceleration, rate, against);
                TurnFlight(ref state, wish, tuning, deltaTime);
                state.Velocity = Vector3.ProjectOnPlane(state.Velocity, state.GroundNormal).normalized * speed;
            }

            state.Velocity = Vector3.MoveTowards(state.Velocity, target, rate * deltaTime);
        }

        private static void AccelerateInAir(ref PlayerState state, Vector3 wish, MovementTuning tuning, float deltaTime)
        {
            float amount = wish.magnitude;
            if (amount > 0.001f)
            {
                Vector3 direction = wish / amount;
                Vector3 before = Flat(state.Velocity);
                float against = Mathf.Clamp01(-Vector3.Dot(direction, before.normalized));
                float rate = state.AnyLineAttached
                    ? Mathf.Lerp(tuning.LineAcceleration, tuning.LineBrake, against)
                    : Mathf.Lerp(tuning.AirAcceleration, tuning.AirBrake, against) * tuning.MoveResponse;
                float missing = tuning.AirControlSpeed * amount - Vector3.Dot(before, direction);
                Vector3 after = before + direction * Mathf.Clamp(missing, 0f, rate * amount * deltaTime);

                // Pushing across the flight direction would otherwise add speed without end.
                after = Vector3.ClampMagnitude(after, Mathf.Max(before.magnitude, tuning.AirControlSpeed * amount));
                state.Velocity = new Vector3(after.x, state.Velocity.y, after.z);
            }

            state.Velocity += Vector3.down * (tuning.Gravity * deltaTime);
        }

        private static Vector3 Flat(Vector3 vector)
        {
            return new Vector3(vector.x, 0f, vector.z);
        }

        /// <summary>The part of the input across the flight direction, 0 to 1. It fades out at low speed.</summary>
        private static Vector3 SidewaysInput(in PlayerState state, Vector3 wish, MovementTuning tuning)
        {
            Vector3 flat = Flat(state.Velocity);
            float speed = flat.magnitude;
            return speed < MinSteerSpeed
                ? Vector3.zero
                : Vector3.ProjectOnPlane(wish, flat / speed) * Mathf.Clamp01(speed / tuning.RunSpeed);
        }

        /// <summary>How much sideways input pulls against a line, 0 to 1.</summary>
        private static float SteeringAway(in GrappleLine line, in PlayerState state, Vector3 sideways, MovementTuning tuning)
        {
            return line.Attached
                ? Mathf.Clamp01(Vector3.Dot(sideways, (Chest(state, tuning) - line.Anchor).normalized))
                : 0f;
        }

        /// <summary>Turns the flight direction towards the input, equally fast at any speed and without changing it.</summary>
        private static void TurnFlight(ref PlayerState state, Vector3 wish, MovementTuning tuning, float deltaTime)
        {
            Vector3 flat = Flat(state.Velocity);
            float speed = flat.magnitude;
            if (speed < MinSteerSpeed || wish.sqrMagnitude < 0.0001f)
            {
                return;
            }

            // Input against the flight brakes instead of turning the player around.
            float amount = Vector3.Dot(wish, flat) < 0f
                ? Vector3.ProjectOnPlane(wish, flat / speed).magnitude
                : wish.magnitude;
            amount *= Mathf.Clamp01(speed / tuning.RunSpeed);
            float rate = state.AnyLineAttached
                ? tuning.LineTurnRate * tuning.SteerStrength
                : tuning.AirTurnRate * tuning.MoveResponse;
            Vector3 turned = Vector3.RotateTowards(flat, wish.normalized * speed, rate * amount * deltaTime * Mathf.Deg2Rad, 0f);
            state.Velocity = new Vector3(turned.x, state.Velocity.y, turned.z);
        }

        private static void ShortenLine(ref GrappleLine line, in PlayerState state, bool reeling, float away,
            MovementTuning tuning, float deltaTime)
        {
            if (!line.Attached)
            {
                return;
            }

            // Take up slack, so the player always swings instead of dropping onto a loose line.
            float distance = Vector3.Distance(Chest(state, tuning), line.Anchor);
            line.Length = Mathf.Max(tuning.MinLineLength, Mathf.Min(line.Length, distance));

            float target = reeling ? tuning.ReelSpeed : state.Grounded ? 0f : tuning.SwingReelSpeed;
            float rate = tuning.ReelAcceleration;
            if (away > 0f)
            {
                // A taut line cancels every push away from its anchor, so steering has to let some line out.
                float payOut = tuning.SteerPayOut * tuning.SteerStrength * Flat(state.Velocity).magnitude;
                target = target * (1f - Mathf.Clamp01(tuning.SteerReelCut * tuning.SteerStrength) * away) - payOut * away;
                target = distance < tuning.MaxRange ? target : Mathf.Max(0f, target);
                rate = tuning.SteerReelAcceleration;
            }

            line.ReelSpeed = Mathf.MoveTowards(line.ReelSpeed, target, rate * deltaTime);

            // Measured from the real distance, so a blocked player does not store up a huge pull.
            line.Length = Mathf.Max(tuning.MinLineLength, Mathf.Max(line.Length, distance) - line.ReelSpeed * deltaTime);
        }

        /// <summary>Bends the velocity so that the step ends inside the reach of every attached line.</summary>
        private static void ApplyLines(ref PlayerState state, float startSpeed, float away, MovementTuning tuning,
            float deltaTime)
        {
            if (!state.AnyLineAttached)
            {
                return;
            }

            Vector3 chest = Chest(state, tuning);
            Vector3 next = chest + state.Velocity * deltaTime;
            for (int i = 0; i < LineIterations; i++)
            {
                next = Constrain(state.Left, next);
                next = Constrain(state.Right, next);
            }

            state.Velocity = (next - chest) / deltaTime;

            // Letting line out costs speed. Give it back, but never more than the player would have without
            // a line: the speed at the start of the step, less what climbing costs.
            float speed = state.Velocity.magnitude;
            float free = Mathf.Sqrt(Mathf.Max(0f, startSpeed * startSpeed - 2f * tuning.Gravity * (next.y - chest.y)));
            if (away > 0f && speed > MinSteerSpeed && speed < free)
            {
                float kept = Mathf.Min(free, speed + tuning.SteerMomentumKept * away * deltaTime);
                state.Velocity *= kept / speed;
            }
        }

        private static Vector3 Constrain(in GrappleLine line, Vector3 chest)
        {
            return line.Attached ? line.Anchor + Vector3.ClampMagnitude(chest - line.Anchor, line.Length) : chest;
        }

        /// <summary>Moves the body, sliding along everything it touches.</summary>
        private static void Slide(ref PlayerState state, IWorldQuery world, float deltaTime)
        {
            state.Position = world.PushOut(state.Position);
            Vector3 remaining = state.Velocity * deltaTime;
            Vector3 firstNormal = default;
            for (int i = 0; i < MaxSlides; i++)
            {
                float distance = remaining.magnitude;
                if (distance < 0.00001f)
                {
                    return;
                }

                Vector3 direction = remaining / distance;
                if (!world.SweepBody(state.Position, direction, distance + Skin * 4f, out SurfaceHit hit))
                {
                    state.Position += remaining;
                    return;
                }

                // Stop where the gap along the surface normal is still one skin wide.
                float approach = Mathf.Max(0.05f, -Vector3.Dot(direction, hit.Normal));
                float travel = Mathf.Clamp(hit.Distance - Skin / approach, 0f, distance);
                state.Position += direction * travel;
                if (travel >= distance)
                {
                    return;
                }

                remaining -= direction * travel;
                if (i > 0 && Vector3.Dot(firstNormal, hit.Normal) < 0.99f)
                {
                    // Between two surfaces, only the direction along their shared edge is free.
                    Vector3 edge = Vector3.Cross(firstNormal, hit.Normal).normalized;
                    remaining = Vector3.Project(remaining, edge);
                    state.Velocity = Vector3.Project(state.Velocity, edge);
                }
                else
                {
                    remaining = RemoveInto(remaining, hit.Normal);
                    state.Velocity = RemoveInto(state.Velocity, hit.Normal);
                }

                firstNormal = hit.Normal;
            }
        }

        private static void FindGround(ref PlayerState state, MovementTuning tuning, IWorldQuery world)
        {
            bool wasGrounded = state.Grounded;
            state.Grounded = false;
            state.GroundNormal = Vector3.up;

            // While grounded, follow the ground down slopes. In the air, only accept real contact.
            float reach = wasGrounded ? GroundSnapDistance : Skin * 2f;
            if (!world.SweepBody(state.Position, Vector3.down, reach, out SurfaceHit hit)
                || Vector3.Angle(hit.Normal, Vector3.up) > tuning.MaxSlopeAngle
                || Vector3.Dot(state.Velocity, hit.Normal) > LeavingGroundSpeed)
            {
                return;
            }

            state.Grounded = true;
            state.GroundNormal = hit.Normal;
            state.Position += Vector3.down * Mathf.Max(0f, hit.Distance - Skin / Mathf.Max(0.05f, hit.Normal.y));
            state.Velocity = RemoveInto(state.Velocity, hit.Normal);
        }

        /// <summary>Removes the part of a vector that points into a surface.</summary>
        private static Vector3 RemoveInto(Vector3 vector, Vector3 normal)
        {
            return vector - normal * Mathf.Min(0f, Vector3.Dot(vector, normal));
        }
    }
}
