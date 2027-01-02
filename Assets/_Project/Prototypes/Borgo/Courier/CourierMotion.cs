using Game.Core;
using Game.Gameplay;
using Game.Presentation;
using UnityEngine;

namespace Game.Sandbox.Borgo
{
    /// <summary>
    /// Poses the courier from the simulated movement, without recorded clips. Every pose is a mix of a few
    /// simple ones (standing, running, sliding, rising, falling, hanging on a line, bracing on a wall), and
    /// springs carry the weight from one to the next. Movement and collision stay with the simulation.
    /// </summary>
    /// <remarks>
    /// "Body space" below is the space of this object: feet at the origin, upright, facing where the player faces.
    /// </remarks>
    public sealed class CourierMotion : MonoBehaviour, IBodyPose
    {
        [System.Serializable]
        private class Side
        {
            public Transform thigh, shin, boot;
            public Transform shoulder, elbow;

            [System.NonSerialized] public int sign;
            [System.NonSerialized] public Spring grip;      // 1 while this hand holds a line
            [System.NonSerialized] public Spring recoil;    // the pull when a line goes taut
            [System.NonSerialized] public Spring3 aim;      // body space direction to the anchor
            [System.NonSerialized] public float ground;     // ground height under the foot, beyond the plain slope
            [System.NonSerialized] public bool attached;
        }

        // Measurements of the courier mesh, in metres.
        private const float Thigh = 0.436f;
        private const float Shin = 0.417f;
        private const float UpperArm = 0.301f;
        private const float Forearm = 0.235f;
        private const float HipHeight = 0.948f;
        private const float TurnCentre = 1f;
        private static readonly Vector3 Ball = new(0f, -0.095f, 0.13f);

        private const float TeleportDistance = 5f;

        [SerializeField] private PrototypeSession session;
        [SerializeField] private Transform hips, chest, head, scarf, tip;
        [SerializeField] private Side left, right;
        [SerializeField, Tooltip("Scales how far the body leans into speed, turns and braking.")]
        private float leanAmount = 1f;
        [SerializeField, Tooltip("Scales how deep the knees bend after a landing.")]
        private float landingAmount = 1f;

        private Spring lineTurn, exertion, armsUp, running, airborne, sliding, hanging, reeling, reaching, bracing;
        private Spring crouch, legSwing, twist;
        private Spring3 lean, look, cloth, clothTip, acceleration;
        private Vector3 groundNormal = Vector3.up;
        private Vector3 lastPosition, airVelocity, wallPoint, wallNormal = Vector3.back;
        private Vector3 travel = Vector3.forward;
        
        private float phase, clock, airTime, sag;
        private float lead = 0.5f;       // which knee goes up in a jump: -1 left, 1 right
        private float wallPhase;         // steps while being pulled up a wall
        private float knees;             // how far a hard landing keeps the knees bent
        private float heavy;             // 0 to 1: how hard that landing was
        private DartAim dartAim;
        private ICourierWeapon weapon;
        private MeleeWeapon carried;
        private static readonly CreatureTuning DefaultCombat = new();
        private bool pointing;           // an arm points where a dart went
        private bool started, wasGrounded;

        private void Awake()
        {
            left.sign = -1;
            right.sign = 1;
        }

        private void OnDestroy() => weapon?.Dispose();

        public void Pose(SimulatedPlayer player, MovementTuning tuning, IWorldQuery world, float drawBlend, float dt)
        {
            PlayerState state = player.Current;
            Vector3 position = transform.position;
            Quaternion facing = transform.rotation;
            Quaternion toBody = Quaternion.Inverse(facing);
            if (!started || (position - lastPosition).sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                Restart(state);
            }

            lastPosition = position;
            if (dt <= 0f)
            {
                return;
            }

            clock += dt;
            if (weapon == null || carried != state.Loadout.Melee)
            {
                weapon?.Dispose();
                carried = state.Loadout.Melee;
                weapon = CourierWeapon.Create(carried, hips, chest, GetComponent<SkinnedMeshRenderer>().sharedMaterial);
            }

            CreatureTuning combat = session != null && session.Simulation.Creatures != null
                ? session.Simulation.Creatures.TuningOf(state) : DefaultCombat;
            // The timer counts down on fixed steps. Advance within the step for a smooth draw.
            float remaining = Mathf.Max(0f, state.StrikeTimer - drawBlend * Time.fixedDeltaTime);
            float cutTurn = weapon.Step(remaining, combat);
            Vector3 velocity = Vector3.Lerp(player.Previous.Velocity, state.Velocity, drawBlend);
            Vector3 flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            float speed = flat.magnitude;
            float pace = Mathf.Clamp01(speed / tuning.RunSpeed);

            // --- What is the player doing? ---
            TakeOffOrLand(state, velocity, pace);
            airTime = state.Grounded ? 0f : airTime + dt;
            bool flying = !state.Grounded && (airTime > 0.06f || Mathf.Abs(velocity.y) > 4f);
            float air = airborne.Step(flying ? 1f : 0f, flying ? 5f : 7f, 1f, dt);
            float moving = Mathf.SmoothStep(0f, 1f, (speed - 0.3f) / 2f);
            float run = running.Step(moving, moving > running.Value ? 5f : 2.8f, 1f, dt);
            float wantedEffort = Mathf.Min(speed / tuning.RunSpeed, 1.1f);
            float effort = exertion.Step(wantedEffort, wantedEffort > exertion.Value ? 9f : 2.8f, 1f, dt); // legs wind down after a stop
            float slide = sliding.Step(state.Grounded ? Mathf.InverseLerp(1.08f, 1.4f, velocity.magnitude / tuning.RunSpeed) : 0f, 3.5f, 1f, dt);
            float hang = hanging.Step(flying && state.AnyLineAttached ? 1f : 0f, 3.5f, 1f, dt);
            float fastestReel = Mathf.Max(state.Left.ReelSpeed, state.Right.ReelSpeed);
            float reel = reeling.Step(flying ? Mathf.Clamp01(fastestReel / tuning.ReelSpeed) : 0f, 3f, 1f, dt);
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-5f, 8f, velocity.y));
            float plunge = Mathf.InverseLerp(-14f, -32f, velocity.y);
            float landingSoon = reaching.Step(flying ? LandingSoon(world, position, velocity) : 0f, 6f, 1f, dt);
            float brace = bracing.Step(FindWall(state, world, tuning, position, speed), 4.5f, 1f, dt);

            // --- Lean of the whole body, as a horizontal world vector in degrees ---
            Vector3 raw = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(state.Velocity - player.Previous.Velocity, Vector3.up)
                / Time.fixedDeltaTime, 120f);
            Vector3 push = acceleration.Step(raw, 3f, 1f, dt);
            Vector3 heading = facing * Vector3.forward;
            Vector3 groundLean = flat * (6f / tuning.RunSpeed) + Vector3.ClampMagnitude(push * 0.34f, 20f);
            groundLean = Vector3.Lerp(groundLean, Vector3.ClampMagnitude(push * 0.3f, 14f) - flat.normalized * 16f, slide);
            Vector3 airLean = flat * (Mathf.Lerp(0.9f, 1.15f, rise) * Mathf.Lerp(0.55f, 1f, 0.5f + 0.5f * Vector3.Dot(flat.normalized, heading)));
            airLean = Vector3.ClampMagnitude(airLean, 38f) + Vector3.ClampMagnitude(push * 0.3f, 22f);
            airLean = Vector3.Lerp(airLean, flat.normalized * -6f, landingSoon * 0.8f);
            airLean = Vector3.Lerp(airLean, LineLean(state, position + Vector3.up * tuning.ChestHeight, heading, airLean), hang);
            airLean = Vector3.Lerp(airLean, heading * -14f, brace);
            wallPhase = Mathf.Repeat(wallPhase + Mathf.Clamp(velocity.y / 1.7f, -2.6f, 2.6f) * dt, 1f);
            Vector3 burst = state.DashDirection * (45f * PlayerMotor.DashLeft(state, tuning));
            lean.Step((Vector3.Lerp(groundLean, airLean, air) + burst) * leanAmount, Mathf.Lerp(3.2f, 2.1f, air), 0.78f, dt);
            Vector3 bodyLean = toBody * lean.Value;

            // --- Hips and spine ---
            if (speed > 0.5f)
            {
                travel = Vector3.Slerp(travel, toBody * flat / speed, 1f - Mathf.Exp(-22f * dt)).normalized;
            }

            var stride = new Stride(effort * tuning.RunSpeed, Mathf.Clamp01(effort));
            phase = Mathf.Repeat(phase + stride.Frequency * dt * Mathf.Lerp(run, 0f, air), 1f);
            float step = Mathf.Cos(2f * Mathf.PI * phase);                                   // 1 as the left foot lands
            float bob = Mathf.Cos(4f * Mathf.PI * (phase - stride.GroundTime * 0.5f));       // 1 over a planted foot
            float gait = run * (1f - slide);
            float bounce = gait * (1f - air);
            float breath = Mathf.Sin(clock * 2.1f);
            float sway = Mathf.Sin(clock * 0.8f) * (1f - run);
            knees *= Mathf.Exp(-Mathf.Lerp(10f, Mathf.Lerp(2.6f, 6f, pace), heavy) * dt);
            float bend = Mathf.Clamp(crouch.Step(knees, 3.6f, 0.75f, dt), -0.02f, 0.42f);

            float height = HipHeight - 0.02f + 0.005f * breath * (1f - gait) - gait * pace * (0.035f + 0.028f * bob) - bend;
            height = Mathf.Lerp(height, 0.6f - bend * 0.3f, slide);
            var standing = new Vector3(0.02f * sway + 0.012f * step * gait, height, 0f);
            float twisted = twist.Step(0f, 3.2f, 0.7f, dt);
            float jumpTwist = lead * air * (1f - hang);
            Quaternion tilt = Tilt(bodyLean * Mathf.Lerp(0.45f, 1f, air));
            Quaternion hipsTurn = tilt * Quaternion.Euler(
                5f * bounce * pace - 7f * hang * (1f - reel) + 50f * bend,
                9f * bounce * step + 32f * slide - 8f * jumpTwist,
                4f * bounce * Mathf.Sin(2f * Mathf.PI * phase) + 1.5f * sway);
            Vector3 floating = Vector3.up * TurnCentre + tilt * (Vector3.up * (HipHeight - TurnCentre));
            Vector3 hipsPlace = Vector3.Lerp(standing, floating, air) + toBody * wallNormal * (0.24f * brace * air);

            // The torso turns towards a line, and the shoulder that holds it comes up.
            float pull = right.grip.Value - left.grip.Value;
            float toLine = lineTurn.Step(LineTurn(state, toBody, position), 4f, 1f, dt);
            Quaternion chestTurn = Tilt(bodyLean * Mathf.Lerp(0.55f, 0f, air)) * hipsTurn * Quaternion.Euler(
                3f + 7f * bounce * pace + 62f * bend + 1.3f * breath + 26f * slide
                    - air * (1f - hang) * Mathf.Lerp(4f, -6f, rise) + 8f * plunge * air - 5f * hang,
                -20f * bounce * step * Mathf.Lerp(0.4f, 1f, pace) - 20f * slide - 8f * pull + 15f * jumpTwist + twisted + toLine + cutTurn,
                9f * pull * air - 2f * sway);

            // --- Feet ---
            groundNormal = Vector3.Slerp(groundNormal, state.Grounded ? state.GroundNormal : Vector3.up, 1f - Mathf.Exp(-20f * dt)).normalized;
            Foot leftFoot = GroundFoot(left, stride, phase, gait, slide, bend, world, position, facing, dt);
            Foot rightFoot = GroundFoot(right, stride, Mathf.Repeat(phase + 0.5f, 1f), gait, slide, bend, world, position, facing, dt);

            // On slopes and steps, sink until both planted feet are within reach.
            float need = Mathf.Max(Overreach(left, leftFoot, hipsPlace, hipsTurn), Overreach(right, rightFoot, hipsPlace, hipsTurn));
            sag = Mathf.Max(need, sag * Mathf.Exp(-9f * dt));
            hipsPlace.y -= Mathf.Min(sag, 0.4f) * (1f - air);

            // Legs hang loose: they lag behind the swing of the body, and speed drags them back.
            Vector3 front = Vector3.forward;
            float pitchRate = Vector3.Dot(toBody * lean.Velocity, front);
            float pitchNow = Vector3.Dot(bodyLean, front);
            float drag = Mathf.Lerp(-3f, -15f, Mathf.Clamp01(speed / 30f));
            float trail = legSwing.Step(Mathf.Clamp(-0.1f * pitchRate, -30f, 30f) + drag * Mathf.InverseLerp(-15f, 15f, pitchNow)
                + 42f * Mathf.InverseLerp(0f, -30f, pitchNow), 1.9f, 0.55f, dt);
            AirFoot(left, ref leftFoot, velocity.y, hipsPlace, hipsTurn, air, hang, reel, rise, plunge, landingSoon, brace, trail);
            AirFoot(right, ref rightFoot, velocity.y, hipsPlace, hipsTurn, air, hang, reel, rise, plunge, landingSoon, brace, trail);

            // The arms come down after the feet have landed.
            float arms = armsUp.Step(flying ? 1f : 0f, flying ? 4.5f : 3.6f, 1f, dt);

            // --- Write the joints, parents first ---
            hips.SetLocalPositionAndRotation(hipsPlace, hipsTurn);
            chest.rotation = facing * chestTurn;
            Leg(left, leftFoot, hipsPlace, hipsTurn, facing, brace);
            Leg(right, rightFoot, hipsPlace, hipsTurn, facing, brace);
            Look(state, velocity, chestTurn, facing, toBody, air, landingSoon, dt);
            pointing = dartAim.Step(state, dt);
            Arm(left, Pointing(state.Left, state, position, tuning), -step, chestTurn, facing, dt, gait, effort, slide, bend, arms, hang, reel, rise, plunge, brace, landingSoon);
            Arm(right, state.Right, step, chestTurn, facing, dt, gait, effort, slide, bend, arms, hang, reel, rise, plunge, brace, landingSoon);
            Scarf(velocity, chestTurn, facing, dt);
            wasGrounded = state.Grounded;
        }

        /// <summary>The hand with the launcher, if it has just fired a dart and holds no line, reaches along its path, like along a line.</summary>
        private GrappleLine Pointing(GrappleLine line, in PlayerState state, Vector3 position, MovementTuning tuning)
        {
            if (!line.Attached && pointing)
            {
                line.Attached = true;
                line.Anchor = position + Vector3.up * tuning.ChestHeight + state.FireAim * 30f;
            }

            return line;
        }

        private struct Foot
        {
            public Vector3 ankle;
            public Quaternion turn;
            public float planted;
        }

        /// <summary>Forgets all motion, for the first frame and after a respawn.</summary>
        private void Restart(in PlayerState state)
        {
            started = true;
            wasGrounded = state.Grounded;
            lineTurn = exertion = armsUp = running = airborne = sliding = hanging = reeling = reaching = bracing = crouch = legSwing = twist = default;
            airborne.Snap(state.Grounded ? 0f : 1f);
            armsUp.Snap(state.Grounded ? 0f : 1f);
            lean = acceleration = default;
            look.Snap(Vector3.forward);
            cloth.Snap(Vector3.down);
            clothTip.Snap(Vector3.down);
            airVelocity = Vector3.zero;
            airTime = sag = knees = 0f;
            left.grip = left.recoil = right.grip = right.recoil = default;
            left.ground = right.ground = 0f;
            left.attached = right.attached = false;
        }

        /// <summary>Jumps off the planted leg, lands on the leading one, and turns an impact into bending knees.</summary>
        private void TakeOffOrLand(in PlayerState state, Vector3 velocity, float pace)
        {
            if (!state.Grounded)
            {
                if (wasGrounded && airborne.Value < 0.3f)
                {
                    // The left foot lands at phase 0, so it swings forward in the second half of the stride.
                    lead = (phase > 0.5f ? -1f : 1f) * Mathf.Lerp(0.4f, 1f, pace);
                }

                airVelocity = velocity;
                return;
            }

            if (wasGrounded)
            {
                return;
            }

            float impact = Mathf.Max(0f, -Vector3.Dot(airVelocity, state.GroundNormal));
            heavy = Mathf.InverseLerp(12f, 34f, impact);
            knees = Mathf.Lerp(0.04f, 0.34f, heavy) * Mathf.Lerp(1f, 0.55f, pace) * landingAmount;
            crouch.Velocity += Mathf.Min(impact * 0.22f, 5f) * Mathf.Lerp(1f, 0.7f, pace) * landingAmount;
            twist.Velocity += lead * impact * 5f;
            if (airborne.Value > 0.9f)
            {
                phase = lead < 0f ? 0f : 0.5f;
            }
        }

        /// <summary>0 to 1: how close a landing is, so the legs reach for the ground before they touch it.</summary>
        private static float LandingSoon(IWorldQuery world, Vector3 position, Vector3 velocity)
        {
            const float warning = 0.32f;
            float speed = velocity.magnitude;
            if (world == null || velocity.y > -2f
                || !world.Raycast(position + Vector3.up * 0.3f, velocity / speed, speed * warning + 0.3f, out SurfaceHit hit)
                || hit.Normal.y < 0.6f)
            {
                return 0f;
            }

            return 1f - Mathf.Clamp01((hit.Distance - 0.3f) / (speed * warning));
        }

        /// <summary>1 while a line holds the player against a wall that the feet can stand on.</summary>
        private float FindWall(in PlayerState state, IWorldQuery world, MovementTuning tuning, Vector3 position, float speed)
        {
            if (world == null || state.Grounded || !state.AnyLineAttached || speed > 9f)
            {
                return 0f;
            }

            Vector3 anchor = state.Left.Attached ? state.Left.Anchor : state.Right.Anchor;
            Vector3 towards = Vector3.ProjectOnPlane(anchor - position, Vector3.up).normalized;
            if (!world.Raycast(position + Vector3.up * 0.75f, towards, tuning.Radius + 0.45f, out SurfaceHit hit)
                || Mathf.Abs(hit.Normal.y) > 0.35f || Vector3.Dot(transform.forward, hit.Normal) > -0.3f)
            {
                return 0f;
            }

            wallPoint = hit.Point;
            wallNormal = hit.Normal;
            return 1f;
        }

        /// <summary>The body hangs from its lines: its head points along their pull.</summary>
        private static Vector3 LineLean(in PlayerState state, Vector3 chestPosition, Vector3 heading, Vector3 withoutLine)
        {
            Vector3 pull = Vector3.zero;
            if (state.Left.Attached)
            {
                pull += (state.Left.Anchor - chestPosition).normalized;
            }

            if (state.Right.Attached)
            {
                pull += (state.Right.Anchor - chestPosition).normalized;
            }

            if (pull.sqrMagnitude < 0.01f)
            {
                return withoutLine;
            }

            Vector3 flat = Vector3.ProjectOnPlane(pull, Vector3.up);
            float angle = Vector3.Angle(Vector3.up, pull);
            float ahead = 0.5f + 0.5f * Vector3.Dot(flat.normalized, heading);
            float taut = Mathf.Lerp(0.5f, 0.85f, state.Velocity.magnitude / 28f);
            Vector3 hangingLean = flat.normalized * Mathf.Min(angle * taut, Mathf.Lerp(34f, 58f, ahead));

            // A line to something below does not carry the body.
            return Vector3.Lerp(withoutLine, hangingLean, Mathf.InverseLerp(-0.35f, 0.15f, pull.normalized.y));
        }

        /// <summary>Degrees the torso turns to face the attached lines.</summary>
        private static float LineTurn(in PlayerState state, Quaternion toBody, Vector3 position)
        {
            float turn = 0f;
            int lines = 0;
            foreach (GrappleLine line in stackalloc[] { state.Left, state.Right })
            {
                if (!line.Attached)
                {
                    continue;
                }

                Vector3 towards = toBody * (line.Anchor - position);
                float aside = new Vector2(towards.x, towards.z).magnitude / Mathf.Max(0.1f, towards.magnitude);
                turn += Mathf.Clamp(Mathf.Atan2(towards.x, towards.z) * Mathf.Rad2Deg, -70f, 70f) * 0.6f * aside;
                lines++;
            }

            return lines == 0 ? 0f : turn / lines;
        }

        private static Quaternion Tilt(Vector3 bodyLean)
        {
            float angle = bodyLean.magnitude;
            return angle < 0.01f ? Quaternion.identity : Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, bodyLean / angle));
        }

        private Foot GroundFoot(Side side, in Stride stride, float footPhase, float gait, float slide, float bend, IWorldQuery world,
            Vector3 position, Quaternion facing, float dt)
        {
            stride.Foot(footPhase, out float along, out float lift, out float pitch);

            // Standing: feet a little apart, one slightly ahead. They spread to catch a hard landing.
            var place = new Vector3(side.sign * (0.115f + 0.3f * bend), 0f, 0.13f + side.sign * (0.035f + 0.2f * bend));
            float yaw = side.sign * 9f;
            Vector3 running = travel * along + Vector3.right * (side.sign * 0.07f);
            place = Vector3.Lerp(place, running, gait);

            // Changing between the two is a step, not a shuffle.
            lift = lift * gait + 0.16f * gait * (1f - gait) * (side.sign > 0 ? 1f : 0.2f);
            pitch *= gait;
            yaw = Mathf.Lerp(yaw, side.sign * 3f, gait);

            // Sliding: one leg ahead with the heel down, the other folded below the body.
            bool ahead = side.sign < 0;
            Vector3 slidePlace = travel * (ahead ? 0.72f : -0.16f) + Vector3.right * (side.sign * (ahead ? 0.06f : 0.16f));
            place = Vector3.Lerp(place, slidePlace, slide);
            lift *= 1f - slide;
            pitch = Mathf.Lerp(pitch, ahead ? -6f : 42f, slide);
            yaw = Mathf.Lerp(yaw, ahead ? 12f : 30f, slide);

            Vector3 normal = Quaternion.Inverse(facing) * groundNormal;
            float slope = -(normal.x * place.x + normal.z * place.z) / Mathf.Max(0.3f, normal.y);
            float rest = 0f;
            if (world != null && world.Raycast(position + facing * new Vector3(place.x, 0f, place.z) + Vector3.up * 0.7f, Vector3.down, 1.25f, out SurfaceHit hit))
            {
                rest = Mathf.Clamp(hit.Point.y - position.y - slope, -0.4f, 0.4f);
            }

            side.ground = Mathf.Lerp(side.ground, rest, 1f - Mathf.Exp(-35f * dt));
            place.y = slope + side.ground + lift;
            Quaternion level = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), 1f - Mathf.Clamp01(lift * 4f));
            Quaternion turn = level * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f);
            return new Foot { ankle = place - turn * Ball, turn = turn, planted = 1f - Mathf.Clamp01(lift * 12f) };
        }

        /// <summary>How far the hips have to sink before a planted foot is within reach.</summary>
        private static float Overreach(Side side, in Foot foot, Vector3 hipsPlace, Quaternion hipsTurn)
        {
            Vector3 joint = hipsPlace + hipsTurn * new Vector3(side.sign * 0.099f, 0f, 0f);
            const float reach = (Thigh + Shin) * 0.992f;
            float across = new Vector2(joint.x - foot.ankle.x, joint.z - foot.ankle.z).magnitude;
            float allowed = foot.ankle.y + Mathf.Sqrt(Mathf.Max(0.05f, reach * reach - across * across));
            return Mathf.Max(0f, joint.y - allowed) * foot.planted;
        }

        /// <summary>Moves a foot from the ground to where it hangs in the air. Angles are in degrees.</summary>
        private void AirFoot(Side side, ref Foot foot, float climb, Vector3 hipsPlace, Quaternion hipsTurn, float air, float hang, float reel, float rise,
            float plunge, float landingSoon, float brace, float trail)
        {
            if (air < 0.001f)
            {
                return;
            }

            float first = 0.5f + 0.5f * side.sign * lead; // 1 for the knee that goes up in a jump
            float drift = Mathf.Sin(clock * 5.2f + side.sign * 1.4f);

            // Jump: drive one knee up and push off the other leg. Fall: both legs loose.
            float hip = Mathf.Lerp(Mathf.Lerp(4f, 40f, first) + 7f * drift, Mathf.Lerp(-22f, 74f, first), rise);
            float knee = Mathf.Lerp(Mathf.Lerp(44f, 58f, first) + 8f * drift, Mathf.Lerp(24f, 92f, first), rise);
            float toes = 32f;
            hip = Mathf.Lerp(hip, Mathf.Lerp(14f, 52f, first) + 12f * drift, plunge * (1f - rise));
            knee = Mathf.Lerp(knee, Mathf.Lerp(62f, 78f, first) + 10f * drift, plunge * (1f - rise));

            // On a line: legs trail together when reeling, and scissor loosely when swinging.
            float swingHip = trail + Mathf.Lerp(Mathf.Lerp(-12f, 24f, first) + 4f * drift, Mathf.Lerp(-7f, 9f, first), reel);
            float swingKnee = Mathf.Lerp(Mathf.Lerp(30f, 54f, first), Mathf.Lerp(12f, 26f, first), reel);
            hip = Mathf.Lerp(hip, swingHip, hang);
            knee = Mathf.Lerp(knee, swingKnee, hang);

            // Reach for the ground.
            hip = Mathf.Lerp(hip, Mathf.Lerp(12f, 30f, first), landingSoon);
            knee = Mathf.Lerp(knee, Mathf.Lerp(26f, 30f, first), landingSoon);
            toes = Mathf.Lerp(toes, 2f, landingSoon);

            Quaternion thigh = hipsTurn * Quaternion.Euler(-hip, 0f, side.sign * Mathf.Lerp(7f, 4f, hang));
            Quaternion shin = thigh * Quaternion.Euler(Mathf.Max(4f, knee), 0f, 0f);
            Vector3 joint = hipsPlace + hipsTurn * new Vector3(side.sign * 0.099f, 0f, 0f);
            Vector3 ankle = joint + thigh * (Vector3.down * Thigh) + shin * (Vector3.down * Shin);
            Quaternion turn = shin * Quaternion.Euler(toes, side.sign * 5f, 0f);

            if (brace > 0.001f)
            {
                // Stand on the wall, one foot higher than the other, and walk up it while the line pulls.
                float step = 2f * Mathf.PI * (wallPhase + (side.sign > 0 ? 0f : 0.5f));
                Vector3 normal = transform.InverseTransformDirection(wallNormal);
                Vector3 wall = transform.InverseTransformPoint(wallPoint);
                Quaternion sole = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, normal), normal);
                Vector3 place = wall + Vector3.ProjectOnPlane(Vector3.right * (side.sign * 0.17f), normal);
                place.y = 0.62f + 0.17f * Mathf.Cos(step);
                place += normal * (0.14f * Mathf.Max(0f, -Mathf.Sin(step)) * Mathf.Clamp01(Mathf.Abs(climb) / 4f));
                ankle = Vector3.Lerp(ankle, place + normal * 0.095f, brace);
                turn = Quaternion.Slerp(turn, sole, brace);
            }

            foot.ankle = Vector3.Lerp(foot.ankle, ankle, air);
            foot.turn = Quaternion.Slerp(foot.turn, turn, air);
        }

        private static void Leg(Side side, in Foot foot, Vector3 hipsPlace, Quaternion hipsTurn, Quaternion facing, float brace)
        {
            Vector3 joint = hipsPlace + hipsTurn * new Vector3(side.sign * 0.099f, 0f, 0f);
            Vector3 kneeTowards = hipsTurn * new Vector3(side.sign * Mathf.Lerp(0.12f, 0.5f, brace), Mathf.Lerp(0.3f, 1f, brace), Mathf.Lerp(1f, 0f, brace));
            Limb.Solve(foot.ankle - joint, kneeTowards, Thigh, Shin, 1, out Quaternion thigh, out Quaternion shin);
            side.thigh.rotation = facing * thigh;
            side.shin.rotation = facing * shin;
            side.boot.rotation = facing * foot.turn;
        }

        /// <summary>The eyes go first: towards the line, the landing or the way ahead.</summary>
        private void Look(in PlayerState state, Vector3 velocity, Quaternion chestTurn, Quaternion facing, Quaternion toBody, float air,
            float landingSoon, float dt)
        {
            Vector3 ahead = facing * Vector3.forward;
            Vector3 wanted = ahead + Vector3.up * 0.02f;
            if (velocity.magnitude > 4f)
            {
                wanted = Vector3.Slerp(wanted, velocity.normalized, 0.45f * air + 0.3f * landingSoon);
            }

            else if (state.Grounded)
            {
                // Standing around: glance to either side now and then.
                float glance = Mathf.SmoothStep(0f, 1f, Mathf.Abs(Mathf.Sin(clock * 0.37f)) * 3f - 1.9f) * Mathf.Sign(Mathf.Sin(clock * 0.37f));
                wanted += facing * Vector3.right * (0.45f * glance);
            }

            if (state.AnyLineAttached)
            {
                Vector3 anchor = state.Left.Attached ? state.Left.Anchor : state.Right.Anchor;
                wanted = Vector3.Slerp(wanted, (anchor - head.position).normalized, 0.4f);
            }

            Vector3 eyes = look.Step(toBody * wanted, 3.5f, 0.9f, dt);
            if (eyes.sqrMagnitude < 0.01f)
            {
                eyes = Vector3.forward;
            }

            // Tilt the head halfway with the body, or it looks like a gyroscope.
            Quaternion level = Quaternion.LookRotation(eyes, Vector3.Slerp(Vector3.up, chestTurn * Vector3.up, 0.5f));
            Quaternion local = Quaternion.Inverse(chestTurn) * level;
            head.localRotation = Quaternion.RotateTowards(Quaternion.identity, local, 52f);
        }

        private void Arm(Side side, in GrappleLine line, float swing, Quaternion chestTurn, Quaternion facing, float dt, float gait, float pace,
            float slide, float bend, float air, float hang, float reel, float rise, float plunge, float brace, float landingSoon)
        {
            // Angles of a free arm: forwards, out to the side, and bent at the elbow.
            float first = 0.5f - 0.5f * side.sign * lead; // the arm opposite the leading knee
            float forward = 4f + 1.5f * Mathf.Sin(clock * 2.1f - 0.6f);
            float outward = 10f;
            float elbow = 16f;

            float effort = Mathf.Lerp(0.5f, 1f, pace);
            forward = Mathf.Lerp(forward, -6f + 54f * swing * effort, gait);
            outward = Mathf.Lerp(outward, 13f, gait);
            elbow = Mathf.Lerp(elbow, Mathf.Lerp(40f, 88f, pace) + 20f * swing * effort, gait);

            forward = Mathf.Lerp(forward, side.sign > 0 ? 38f : -42f, slide);
            outward = Mathf.Lerp(outward, side.sign > 0 ? 38f : 48f, slide);
            elbow = Mathf.Lerp(elbow, side.sign > 0 ? 48f : 18f, slide);
            forward += 70f * bend;
            outward += 60f * bend;

            float circle = clock * 7f + side.sign * 0.9f;
            float airForward = Mathf.Lerp(Mathf.Lerp(12f, -14f, plunge) + Mathf.Lerp(12f, 20f, plunge) * Mathf.Sin(circle), Mathf.Lerp(-38f, 62f, first), rise);
            float airOutward = Mathf.Lerp(Mathf.Lerp(54f, 98f, plunge) + Mathf.Lerp(8f, 15f, plunge) * Mathf.Cos(circle), Mathf.Lerp(34f, 24f, first), rise);
            float airElbow = Mathf.Lerp(Mathf.Lerp(30f, 38f, plunge), Mathf.Lerp(34f, 62f, first), rise);

            // The hand without a line trails behind for balance.
            airForward = Mathf.Lerp(airForward, Mathf.Lerp(-22f, -40f, reel) + 5f * Mathf.Sin(circle * 0.5f), hang);
            airOutward = Mathf.Lerp(airOutward, Mathf.Lerp(44f, 22f, reel), hang);
            airElbow = Mathf.Lerp(airElbow, Mathf.Lerp(30f, 14f, reel), hang);
            airForward = Mathf.Lerp(airForward, 20f, brace);
            airOutward = Mathf.Lerp(airOutward, 48f, landingSoon);

            forward = Mathf.Lerp(forward, airForward, air);
            outward = Mathf.Lerp(outward, airOutward, air);
            elbow = Mathf.Lerp(elbow, airElbow, air);
            Quaternion upper = chestTurn * Quaternion.Euler(-forward, -side.sign * Mathf.Max(0f, forward) * 0.25f, side.sign * outward);
            Quaternion lower = upper * Quaternion.Euler(-Mathf.Max(3f, elbow), 0f, 0f);

            // A line: the hand goes to it, and the arm gives when it pulls.
            if (line.Attached)
            {
                Vector3 towards = Quaternion.Inverse(chestTurn) * (Quaternion.Inverse(facing) * (line.Anchor - side.shoulder.position).normalized);

                // Keep the arm out of the face and chest when the anchor is on the other side.
                towards.x = side.sign * Mathf.Max(side.sign * towards.x, 0.16f);
                towards.z = Mathf.Max(towards.z, -0.55f);
                towards.Normalize();
                if (!side.attached)
                {
                    side.aim.Snap(towards);
                    side.recoil.Velocity = 9f;
                }

                side.aim.Step(towards, 7f, 1f, dt);
            }

            side.attached = line.Attached;
            float grip = Mathf.Clamp01(side.grip.Step(line.Attached ? 1f : 0f, line.Attached ? 6.5f : 3.2f, 0.9f, dt));
            float give = side.recoil.Step(line.Attached ? 0.3f * reel : 0f, 3f, 0.5f, dt);
            if (grip > 0.001f)
            {
                Vector3 reach = side.aim.Value.normalized * ((UpperArm + Forearm) * Mathf.Clamp(0.975f - 0.3f * give, 0.6f, 0.99f));
                Limb.Solve(chestTurn * reach, chestTurn * new Vector3(side.sign * 0.9f, -0.55f, -0.5f), UpperArm, Forearm, -1,
                    out Quaternion heldUpper, out Quaternion heldLower);
                Quaternion bentBy = Quaternion.Inverse(upper) * lower;
                Quaternion heldBend = Quaternion.Inverse(heldUpper) * heldLower;
                upper = Quaternion.Slerp(upper, heldUpper, grip);
                lower = upper * Quaternion.Slerp(bentBy, heldBend, grip);
            }

            weapon.Arm(side.sign, side.shoulder, facing, UpperArm, Forearm, ref upper, ref lower);
            side.shoulder.rotation = facing * upper;
            side.elbow.rotation = facing * lower;
            weapon.Place(side.sign, side.elbow.TransformPoint(0, -Forearm - 0.045f, 0), facing);
        }

        /// <summary>The scarf hangs, and the wind of the movement lifts it.</summary>
        private void Scarf(Vector3 velocity, Quaternion chestTurn, Quaternion facing, float dt)
        {
            float wind = Mathf.Clamp01(velocity.magnitude / 26f);
            Vector3 flow = (Vector3.down * 7f - velocity + facing * (Vector3.back * 1.5f)).normalized;
            Vector3 across = Vector3.Cross(flow, facing * Vector3.up);
            float flutter = Mathf.Lerp(3f, 15f, wind);
            Vector3 wave = across * (Mathf.Sin(clock * flutter) * Mathf.Lerp(0.03f, 0.2f, wind));
            Vector3 waveTip = (across + facing * Vector3.up * 0.5f) * (Mathf.Sin(clock * flutter - 1.3f) * Mathf.Lerp(0.05f, 0.42f, wind));
            cloth.Step(flow + wave, 3f, 0.45f, dt);
            clothTip.Step(flow + waveTip, 2.6f, 0.35f, dt);

            Quaternion chestWorld = facing * chestTurn;
            Quaternion turn = Behind(Quaternion.Inverse(chestWorld) * cloth.Value, 0.16f);
            scarf.localRotation = turn;
            Quaternion end = Behind(Quaternion.Inverse(chestWorld) * clothTip.Value, 0.1f);
            tip.localRotation = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Inverse(turn) * end, 55f);
        }

        /// <summary>Hangs the cloth along a chest-space direction, but never through the back or over the head.</summary>
        private static Quaternion Behind(Vector3 direction, float gap)
        {
            direction.z = Mathf.Min(direction.z, -gap);
            direction.y = Mathf.Min(direction.y, 0.35f * -direction.z);
            return Quaternion.FromToRotation(Vector3.down, direction.normalized);
        }
    }
}
