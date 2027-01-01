using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Autoplay
{
    /// <summary>
    /// Routes through GrapplePrototype.unity. The ranges describe how movement should feel: change
    /// them when that is agreed, never just to make a run pass.
    /// </summary>
    public static class GrappleRoutes
    {
        private static readonly Vector3 StreetStart = new(0f, 0.1f, -72f);
        private static readonly Vector3 GapStart = new(0f, 0.1f, 190f);

        public static IEnumerable<(string name, Func<AutoplayDriver, IEnumerator> play)> All()
        {
            yield return ("run-and-jump", RunAndJump);
            yield return ("response", Response);
            yield return ("body-turn", BodyTurn);
            yield return ("tuning-keys", TuningKeys);
            yield return ("street", Street);
            yield return ("gap", Gap);
            yield return ("launch", Launch);
            yield return ("framing", Framing);
        }

        private static IEnumerator RunAndJump(AutoplayDriver driver)
        {
            yield return driver.Begin("run-and-jump", StreetStart);
            driver.Forward = true;
            yield return driver.Wait(1f);
            driver.Check("run speed", driver.Speed, 11.8f, 12.2f, "m/s");

            driver.Measure();
            float ground = driver.Position.y;
            driver.Jump = true;
            yield return driver.Wait(0.1f);
            driver.Jump = false;
            yield return driver.Until(() => driver.State.Grounded, 3f);
            driver.Check("jump height", driver.Highest - ground, 2f, 3.5f, "m");
            driver.Check("time in the air", driver.Seconds, 0.6f, 1.3f, "s");
            driver.Check("speed after landing", driver.Speed, 11f, 12.3f, "m/s");
        }

        /// <summary>Alternates A and D the way fast fingers do: the new key goes down before the old one is up.</summary>
        private static IEnumerator Response(AutoplayDriver driver)
        {
            yield return driver.Begin("response", StreetStart);
            driver.StrafeLeft = true;
            yield return driver.Wait(0.4f);
            driver.Measure();
            driver.StrafeRight = true;
            yield return driver.Until(() => driver.State.Velocity.x > 10f, 1f);
            driver.Check("reversal on the ground, both keys held", driver.Seconds, 0.05f, 0.2f, "s");

            driver.StrafeLeft = false;
            yield return driver.Wait(0.3f);
            driver.Jump = true;
            yield return driver.Wait(0.1f);
            driver.Jump = false;
            driver.Measure();
            driver.StrafeLeft = true;
            yield return driver.Until(() => driver.State.Velocity.x < -10f, 1f);
            driver.Check("reversal in the air, both keys held", driver.Seconds, 0.1f, 0.4f, "s");
            driver.Check("still in the air", driver.State.Grounded ? 0f : 1f, 1f, 1f, "");
        }

        /// <summary>The drawn body has to show a change of direction at once, wherever the player is.</summary>
        private static IEnumerator BodyTurn(AutoplayDriver driver)
        {
            yield return driver.Begin("body-turn", StreetStart);
            yield return TurnBody(driver, "on the ground", 60f);

            driver.Jump = true;
            yield return driver.Wait(0.1f);
            driver.Jump = false;
            yield return TurnBody(driver, "in the air", 60f);
            driver.Check("still in the air", driver.State.Grounded ? 0f : 1f, 1f, 1f, "");

            yield return driver.Begin("body-turn", StreetStart);
            yield return AttachBoth(driver);
            driver.Jump = true;
            yield return driver.Wait(0.3f);
            yield return TurnBody(driver, "on a line", 30f);
            driver.Check("still on a line", driver.State.AnyLineAttached && !driver.State.Grounded ? 1f : 0f, 1f, 1f, "");
        }

        /// <summary>Holds A, changes to D, and measures how long the body takes to face that side.</summary>
        private static IEnumerator TurnBody(AutoplayDriver driver, string where, float degrees)
        {
            driver.StrafeLeft = true;
            yield return driver.Wait(0.25f);
            driver.Check($"faces left {where}", driver.BodyHeading, -120f, -degrees, "degrees");
            driver.Measure();
            driver.StrafeLeft = false;
            driver.StrafeRight = true;
            yield return driver.Until(() => driver.BodyHeading > degrees, 0.4f);
            driver.Check($"turn to the right {where}", driver.Seconds, 0.01f, 0.15f, "s");
            driver.StrafeRight = false;
        }

        /// <summary>The keys that change the feel while playing. It puts the values back for the next route.</summary>
        private static IEnumerator TuningKeys(AutoplayDriver driver)
        {
            yield return driver.Begin("tuning-keys", StreetStart);
            float steering = driver.Tuning.SteerStrength;
            float response = driver.Tuning.MoveResponse;
            yield return driver.Tap(Key.RightBracket);
            yield return driver.Tap(Key.Equals);
            driver.Check("] adds line steering", (driver.Tuning.SteerStrength - steering) * 100f, 9.9f, 10.1f, "%");
            driver.Check("= adds response", (driver.Tuning.MoveResponse - response) * 100f, 9.9f, 10.1f, "%");
            yield return driver.Screenshot("raised");
            yield return driver.Tap(Key.LeftBracket);
            yield return driver.Tap(Key.Minus);
            driver.Check("[ removes it again", (driver.Tuning.SteerStrength - steering) * 100f, -0.1f, 0.1f, "%");
            driver.Check("- removes it again", (driver.Tuning.MoveResponse - response) * 100f, -0.1f, 0.1f, "%");
        }

        /// <summary>Four swings under the orange beams above the street.</summary>
        private static IEnumerator Street(AutoplayDriver driver)
        {
            yield return driver.Begin("street", StreetStart);
            driver.Forward = true;
            yield return driver.Until(() => driver.Position.z > -50f, 4f);
            for (int i = 0; i < 4; i++)
            {
                yield return driver.Swing(new Vector3(0f, 22f + i * 3f, 8.5f + i * 50f), leftHand: i % 2 == 0);
                if (i == 1)
                {
                    yield return driver.Screenshot("after-second-swing");
                }
            }

            yield return driver.Until(() => driver.Position.z > 190f, 6f);
            driver.Check("distance", driver.Position.z, 190f, 300f, "m");
            driver.Check("time", driver.Seconds, 5f, 14f, "s");
            // MovementTuning.MaxSpeed is 55; the extra 0.1 only allows for rounding.
            driver.Check("top speed", driver.TopSpeed, 30f, 55.1f, "m/s");
        }

        /// <summary>Crosses the 90 m gap without a floor, from pillar to pillar.</summary>
        private static IEnumerator Gap(AutoplayDriver driver)
        {
            yield return driver.Begin("gap", GapStart);
            driver.Forward = true;
            yield return driver.Until(() => driver.Position.z > 206f, 4f);
            driver.Jump = true;
            yield return driver.Wait(0.1f);
            driver.Jump = false;
            yield return driver.Swing(new Vector3(15f, 32f, 231f), leftHand: false);
            yield return driver.Screenshot("first-pillar");
            yield return driver.Swing(new Vector3(-15f, 32f, 249f), leftHand: true);
            yield return driver.Swing(new Vector3(15f, 32f, 291f), leftHand: false);
            yield return driver.Until(() => driver.State.Grounded, 5f);
            driver.Check("landing point", driver.Position.z, 300f, 440f, "m");
            driver.Check("time", driver.Seconds, 3f, 10f, "s");
            driver.Check("lowest point", driver.Lowest, -20f, 1f, "m");
        }

        /// <summary>Both lines at once, reeled in: the strongest take-off in the game.</summary>
        private static IEnumerator Launch(AutoplayDriver driver)
        {
            yield return driver.Begin("launch", StreetStart);
            yield return AttachBoth(driver);
            driver.Check("lines attached", (driver.State.Left.Attached ? 1 : 0) + (driver.State.Right.Attached ? 1 : 0), 2f, 2f, "");

            driver.Measure();
            driver.Jump = true;
            yield return driver.Wait(0.5f);
            yield return driver.Screenshot("both-lines");
            driver.Left = driver.Right = driver.Jump = false;
            yield return driver.Until(() => driver.State.Velocity.y < 0f, 3f);
            driver.Check("top speed", driver.TopSpeed, 25f, 50f, "m/s");
            driver.Check("height", driver.Highest, 8f, 30f, "m");
        }

        private static IEnumerator AttachBoth(AutoplayDriver driver)
        {
            driver.Look(-25f, -25f);
            yield return driver.Wait(0.4f);
            driver.Left = true;
            yield return driver.Wait(0.06f);
            driver.Look(25f, -25f);
            yield return driver.Wait(0.4f);
            driver.Right = true;
            yield return driver.Wait(0.06f);
            driver.Look(0f, -5f);
            yield return driver.Wait(0.3f);
        }

        /// <summary>Weaves left and right in fast flight. The body may turn, but must stay in place on the screen.</summary>
        private static IEnumerator Framing(AutoplayDriver driver)
        {
            yield return driver.Begin("framing", StreetStart);
            yield return AttachBoth(driver);
            driver.Jump = true;
            yield return driver.Wait(0.5f);
            driver.Left = driver.Right = driver.Jump = false;
            driver.Forward = true;
            yield return driver.Wait(0.2f);
            driver.Measure();
            for (int i = 0; i < 4; i++)
            {
                driver.StrafeLeft = i % 2 == 0;
                driver.StrafeRight = !driver.StrafeLeft;
                yield return driver.Wait(0.25f);
                if (i == 1)
                {
                    yield return driver.Screenshot("weaving");
                }
            }

            driver.Check("speed", driver.TopSpeed, 25f, 55.1f, "m/s");
            driver.Check("still in the air", driver.State.Grounded ? 0f : 1f, 1f, 1f, "");
            driver.Check("sideways movement on the screen", driver.ScreenSway, 0f, 4f, "%");
        }
    }
}
