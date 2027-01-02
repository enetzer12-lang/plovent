using Game.Core;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Movement rules, checked in a world that has only an endless floor and ceiling.</summary>
    public sealed class PlayerMotorTests
    {
        private const float DeltaTime = 0.02f;
        private const float CeilingHeight = 40f;
        private const float CornerSpeed = 30f;

        private static readonly Vector3 UpAndForward = new Vector3(0f, 1f, 1f).normalized;

        private readonly IWorldQuery world = new FloorAndCeiling();
        private MovementTuning tuning;

        [SetUp]
        public void ResetTuning()
        {
            tuning = new MovementTuning();
        }

        [Test]
        public void Running_ReachesRunSpeedInTheViewDirection()
        {
            PlayerState state = Run(Standing(), new PlayerCommand { Move = Vector2.up, Yaw = 90f }, 50);

            Assert.That(state.Grounded, Is.True);
            Assert.That(state.Velocity.x, Is.EqualTo(tuning.RunSpeed).Within(0.01f));
            Assert.That(state.Velocity.z, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void HoldingJump_JumpsOnceAndLands()
        {
            var jump = new PlayerCommand { Jump = true };
            PlayerState rising = Run(Standing(), jump, 5);
            Assert.That(rising.Grounded, Is.False);
            Assert.That(rising.Position.y, Is.GreaterThan(0.5f));

            PlayerState later = Run(rising, jump, 100);
            Assert.That(later.Grounded, Is.True, "Holding the button must not jump again.");
        }

        [Test]
        public void JumpPressedJustBeforeLanding_StillJumps()
        {
            PlayerState state = Falling(new Vector3(0f, 0.3f, 0f), new Vector3(0f, -5f, 0f));
            state = Run(state, new PlayerCommand { Jump = true }, 1);
            state = Run(state, default, 6);

            Assert.That(state.Velocity.y, Is.GreaterThan(0f));
        }

        [Test]
        public void Grapple_AttachesOnlyWithinRange()
        {
            var fire = new PlayerCommand { Aim = Vector3.up, GrappleLeft = true };
            Assert.That(Run(Standing(), fire, 1).Left.Attached, Is.True);

            tuning.MaxRange = 10f;
            Assert.That(Run(Standing(), fire, 1).Left.Attached, Is.False);
        }

        [Test]
        public void GrappleLines_WorkIndependently()
        {
            PlayerState state = Run(Standing(), new PlayerCommand { Aim = Vector3.up, GrappleLeft = true }, 1);
            state = Run(state, new PlayerCommand { Aim = UpAndForward, GrappleLeft = true, GrappleRight = true }, 1);
            Assert.That(state.Left.Attached && state.Right.Attached, Is.True);
            Assert.That(state.Left.Anchor, Is.Not.EqualTo(state.Right.Anchor));

            state = Run(state, new PlayerCommand { GrappleRight = true }, 1);
            Assert.That(state.Left.Attached, Is.False);
            Assert.That(state.Right.Attached, Is.True);
        }

        [Test]
        public void Swinging_NeverStretchesTheLineAndPassesUnderTheAnchor()
        {
            PlayerState state = Falling(new Vector3(0f, 20f, 0f), Vector3.zero);
            var hold = new PlayerCommand { Aim = UpAndForward, GrappleLeft = true };
            state = Run(state, hold, 1);
            float anchorZ = state.Left.Anchor.z;
            float fastest = 0f;
            for (int i = 0; i < 200; i++)
            {
                state = Run(state, hold, 1);
                float distance = Vector3.Distance(PlayerMotor.Chest(state, tuning), state.Left.Anchor);
                Assert.That(distance, Is.LessThanOrEqualTo(state.Left.Length + 0.01f), $"step {i}");
                fastest = Mathf.Max(fastest, state.Velocity.magnitude);
                if (state.Position.z > anchorZ + 1f)
                {
                    Assert.That(fastest, Is.GreaterThan(tuning.RunSpeed), "A swing should be faster than running.");
                    return;
                }
            }

            Assert.Fail("The player never swung past the anchor.");
        }

        [Test]
        public void ReleasingTheLine_KeepsMomentum()
        {
            PlayerState state = Falling(new Vector3(0f, 20f, 0f), Vector3.zero);
            state = Run(state, new PlayerCommand { Aim = UpAndForward, GrappleLeft = true, Jump = true }, 30);
            PlayerState released = Run(state, default, 1);

            Assert.That(released.Left.Attached, Is.False);
            Assert.That(Vector3.Distance(released.Velocity, state.Velocity), Is.LessThan(tuning.Gravity * DeltaTime + 0.01f));
        }

        [Test]
        public void HoldingJumpOnALine_ReelsThePlayerIn()
        {
            PlayerState state = Falling(new Vector3(0f, 10f, 0f), Vector3.zero);
            var hold = new PlayerCommand { Aim = UpAndForward, GrappleLeft = true };
            float before = Run(state, hold, 1).Left.Length;
            hold.Jump = true;
            PlayerState reeled = Run(state, hold, 50);

            Assert.That(reeled.Left.Length, Is.LessThan(before - 10f));
            Assert.That(reeled.Position.y, Is.GreaterThan(state.Position.y));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SteeringOnALine_WidensOrTightensTheCorner(bool reel)
        {
            float freeTurn = Corner(0f, reel).turn;
            (float awayTurn, float awaySpeed) = Corner(-1f, reel);

            Assert.That(freeTurn, Is.GreaterThan(20f), "The line should pull the player around the corner.");
            Assert.That(awayTurn, Is.LessThan(freeTurn * 0.4f), "Steering away should clearly widen the arc.");
            Assert.That(awaySpeed, Is.GreaterThan(CornerSpeed * 0.9f), "Steering away should keep momentum.");

            // Compared early, before a reeled-in player has passed the anchor.
            Assert.That(Corner(1f, reel, 20).turn, Is.GreaterThan(Corner(0f, reel, 20).turn * 1.5f));
        }

        [TestCase(20f)]
        [TestCase(50f)]
        public void SteeringWithoutALine_TurnsTheFlightAndKeepsItsSpeed(float speed)
        {
            PlayerState state = Falling(new Vector3(0f, 20f, 0f), new Vector3(0f, 12f, speed));
            state = Run(state, new PlayerCommand { Move = Vector2.right }, 17);

            Assert.That(state.Grounded, Is.False);
            Assert.That(Heading(state), Is.GreaterThan(80f));
            Assert.That(FlatSpeed(state), Is.EqualTo(speed).Within(0.1f));
        }

        [Test]
        public void ChangingDirectionOnTheGround_IsQuick()
        {
            PlayerState state = Run(Standing(), new PlayerCommand { Move = Vector2.left }, 50);
            state = Run(state, new PlayerCommand { Move = Vector2.right }, 8);

            Assert.That(state.Velocity.x, Is.GreaterThan(tuning.RunSpeed * 0.9f));
        }

        [Test]
        public void ChangingDirectionInTheAir_IsQuick()
        {
            PlayerState state = Falling(new Vector3(0f, 20f, 0f), new Vector3(-tuning.RunSpeed, 8f, 0f));
            state = Run(state, new PlayerCommand { Move = Vector2.right }, 17);

            Assert.That(state.Grounded, Is.False);
            Assert.That(state.Velocity.x, Is.GreaterThan(tuning.RunSpeed * 0.9f));
        }

        [Test]
        public void SlidingFasterThanRunning_CanStillBeSteered()
        {
            PlayerState state = Standing();
            state.Velocity = Vector3.forward * 30f;
            state = Run(state, new PlayerCommand { Move = Vector2.right }, 17);

            Assert.That(state.Grounded, Is.True);
            Assert.That(Heading(state), Is.GreaterThan(80f));
            Assert.That(FlatSpeed(state), Is.GreaterThan(20f), "Steering should keep most of the momentum.");
        }

        [Test]
        public void MoveResponse_ChangesHowFastTheFlightTurns()
        {
            float TurnWith(float response)
            {
                tuning.MoveResponse = response;
                PlayerState state = Falling(new Vector3(0f, 20f, 0f), new Vector3(0f, 8f, 30f));
                return Heading(Run(state, new PlayerCommand { Move = Vector2.right }, 8));
            }

            Assert.That(TurnWith(1.5f), Is.GreaterThan(TurnWith(1f) * 1.3f));
            Assert.That(TurnWith(0.5f), Is.LessThan(TurnWith(1f) * 0.7f));
        }

        [Test]
        public void SteeringInCircles_NeverAddsSpeed()
        {
            for (float angle = 0f; angle <= 180f; angle += 15f)
            {
                PlayerState state = Falling(new Vector3(0f, 20f, 0f), new Vector3(0f, 12f, 20f));
                for (int i = 0; i < 60; i++)
                {
                    state = Run(state, new PlayerCommand { Move = Vector2.up, Yaw = Heading(state) + angle }, 1);
                }

                Assert.That(FlatSpeed(state), Is.LessThan(20.1f), $"input at {angle} degrees to the flight");
            }
        }

        [Test]
        public void SteeringBackwards_Brakes()
        {
            PlayerState state = Falling(new Vector3(0f, 20f, 0f), new Vector3(0f, 12f, 30f));
            state = Run(state, new PlayerCommand { Move = Vector2.down }, 13);

            Assert.That(FlatSpeed(state), Is.LessThan(10f));
        }

        [TestCase(0f, 30f, false)]
        [TestCase(90f, 50f, false)]
        [TestCase(0f, 12f, true)]
        public void Dash_ShiftsToTheSideOfTheViewAndKeepsTheMomentum(float yaw, float speed, bool ground)
        {
            Vector3 ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            PlayerState start = ground ? Standing() : Falling(new Vector3(0f, 20f, 0f), Vector3.up * 5f);
            start.Velocity += ahead * speed;
            foreach (int side in new[] { -1, 1 })
            {
                var command = new PlayerCommand { Yaw = yaw, Move = Vector2.up };
                PlayerState plain = Run(start, command, 15);
                command.DashLeft = side < 0;
                command.DashRight = side > 0;
                PlayerState dashed = Run(start, command, 15);

                Vector3 shift = Quaternion.Euler(0f, -yaw, 0f) * (dashed.Position - plain.Position);
                Assert.That(shift.x, Is.EqualTo(side * tuning.DashDistance).Within(0.01f));
                Assert.That(new Vector2(shift.y, shift.z).magnitude, Is.LessThan(0.01f));
                Assert.That(Vector3.Distance(dashed.Velocity, plain.Velocity), Is.LessThan(0.01f));
                Assert.That(dashed.Grounded, Is.EqualTo(ground));
            }
        }

        [Test]
        public void HoldingDash_DashesOnce_AndTheNextPressHasToWait()
        {
            var left = new PlayerCommand { DashLeft = true };
            int whole = Mathf.CeilToInt(tuning.DashInterval / DeltaTime) + 1;
            PlayerState held = Run(Standing(), left, whole * 2);
            Assert.That(held.Position.x, Is.EqualTo(-tuning.DashDistance).Within(0.01f), "Holding must not dash again.");

            PlayerState early = Run(Run(Standing(), left, whole / 2), default, 1);
            early = Run(early, left, whole);
            Assert.That(early.Position.x, Is.EqualTo(-tuning.DashDistance).Within(0.01f), "Too early for another dash.");

            Assert.That(PlayerMotor.DashCharge(Run(Standing(), left, 1), tuning), Is.LessThan(0.05f));
            Assert.That(PlayerMotor.DashCharge(held, tuning), Is.EqualTo(1f));
            PlayerState again = Run(Run(held, default, 1), left, whole);
            Assert.That(again.Position.x, Is.EqualTo(-2f * tuning.DashDistance).Within(0.01f));
        }

        [Test]
        public void DashAwayFromAnAnchor_LetsLineOutAndKeepsTheSpeed()
        {
            PlayerState state = Falling(new Vector3(0f, 15f, 0f), Vector3.forward * CornerSpeed);
            state.Right = new GrappleLine { Attached = true, Anchor = new Vector3(20f, 23f, 25f), Length = 100f };
            state.GrappleRightHeld = true;
            var hold = new PlayerCommand { GrappleRight = true };
            PlayerState plain = Run(state, hold, 15);
            hold.DashLeft = true;
            PlayerState dashed = Run(state, hold, 15);

            Assert.That(dashed.Right.Attached, Is.True);
            Assert.That(plain.Position.x - dashed.Position.x, Is.GreaterThan(tuning.DashDistance * 0.7f));
            Assert.That(dashed.Velocity.magnitude, Is.EqualTo(plain.Velocity.magnitude).Within(1.5f));
        }

        [Test]
        public void ADash_EndsInTheSamePlace_WhenAServerCombinesSteps()
        {
            PlayerState start = Falling(new Vector3(0f, 20f, 0f), Vector3.zero);
            var right = new PlayerCommand { DashRight = true };
            PlayerState combined = start;
            for (int i = 0; i < 5; i++)
            {
                combined = PlayerMotor.Step(combined, right, tuning, world, DeltaTime * 2f);
            }

            Assert.That(combined.Position.x, Is.EqualTo(Run(start, right, 10).Position.x).Within(0.001f));
        }

        [Test]
        public void TheSameCommands_GiveExactlyTheSameResult()
        {
            Assert.That(RandomRun(7), Is.EqualTo(RandomRun(7)));
            Assert.That(RandomRun(7), Is.Not.EqualTo(RandomRun(8)));
        }

        /// <summary>
        /// Flies past an anchor on the right while the view follows the flight. Returns how many degrees
        /// the player turned to the right, and the final speed.
        /// </summary>
        private (float turn, float speed) Corner(float steer, bool reel, int steps = 50)
        {
            PlayerState state = Falling(new Vector3(0f, 15f, 0f), Vector3.forward * CornerSpeed);
            state.Left = new GrappleLine { Attached = true, Anchor = new Vector3(20f, 23f, 25f), Length = 100f };
            state.GrappleLeftHeld = true;
            float turn = 0f;
            for (int i = 0; i < steps; i++)
            {
                float heading = Heading(state);
                state = Run(state, new PlayerCommand
                {
                    Move = new Vector2(steer, 0f),
                    Yaw = heading,
                    GrappleLeft = true,
                    Jump = reel,
                }, 1);
                turn += Mathf.DeltaAngle(heading, Heading(state));
            }

            return (turn, state.Velocity.magnitude);
        }

        private static float Heading(in PlayerState state)
        {
            return Mathf.Atan2(state.Velocity.x, state.Velocity.z) * Mathf.Rad2Deg;
        }

        private static float FlatSpeed(in PlayerState state)
        {
            return new Vector2(state.Velocity.x, state.Velocity.z).magnitude;
        }

        private PlayerState RandomRun(int seed)
        {
            var random = new System.Random(seed);
            PlayerState state = Standing();
            for (int i = 0; i < 40; i++)
            {
                state = Run(state, RandomCommand(random), 10);
            }

            return state;
        }

        private PlayerState Standing()
        {
            return Run(PlayerState.At(new Vector3(0f, 0.02f, 0f)), default, 2);
        }

        private static PlayerState Falling(Vector3 position, Vector3 velocity)
        {
            PlayerState state = PlayerState.At(position);
            state.Velocity = velocity;
            return state;
        }

        private PlayerState Run(PlayerState state, in PlayerCommand command, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                state = PlayerMotor.Step(state, command, tuning, world, DeltaTime);
            }

            return state;
        }

        private sealed class FloorAndCeiling : IWorldQuery
        {
            private const float BodyHeight = 1.8f;

            public bool SweepBody(Vector3 feet, Vector3 direction, float distance, out SurfaceHit hit)
            {
                return direction.y > 0f
                    ? Plane(feet + Vector3.up * BodyHeight, direction, distance, out hit)
                    : Plane(feet, direction, distance, out hit);
            }

            public Vector3 PushOut(Vector3 feet)
            {
                return feet;
            }

            public bool Raycast(Vector3 origin, Vector3 direction, float distance, out SurfaceHit hit)
            {
                return Plane(origin, direction, distance, out hit);
            }

            public bool SphereCast(Vector3 origin, float radius, Vector3 direction, float distance, out SurfaceHit hit)
            {
                return Plane(origin, direction, distance, out hit);
            }

            private static bool Plane(Vector3 origin, Vector3 direction, float distance, out SurfaceHit hit)
            {
                hit = default;
                if (Mathf.Abs(direction.y) < 0.0001f)
                {
                    return false;
                }

                float height = direction.y > 0f ? CeilingHeight : 0f;
                hit.Distance = Mathf.Max(0f, (height - origin.y) / direction.y);
                hit.Point = origin + direction * hit.Distance;
                hit.Normal = direction.y > 0f ? Vector3.down : Vector3.up;
                return hit.Distance <= distance;
            }
        }

        private static PlayerCommand RandomCommand(System.Random random)
        {
            float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
            return new PlayerCommand
            {
                Move = new Vector2(Range(-1f, 1f), Range(-1f, 1f)),
                Yaw = Range(0f, 360f),
                Aim = new Vector3(Range(-1f, 1f), Range(0.1f, 1f), Range(-1f, 1f)).normalized,
                Jump = random.Next(2) == 0,
                GrappleLeft = random.Next(2) == 0,
                GrappleRight = random.Next(2) == 0,
                DashLeft = random.Next(4) == 0,
                DashRight = random.Next(4) == 0,
            };
        }
    }
}
