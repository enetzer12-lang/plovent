#if UNITY_EDITOR
using System.Collections;
using Game.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Sandbox.Borgo.Tests
{
    /// <summary>What the drawn body has to show of the simulated movement.</summary>
    public sealed class CourierMotionTests
    {
        private static readonly Vector3 Tower = new(6, 31, -131);
        private readonly CourierStage stage = new();

        [UnitySetUp]
        public IEnumerator Load() => stage.Load();

        [UnityTearDown]
        public IEnumerator Unload() => stage.Unload();

        [UnityTest]
        public IEnumerator HoldingStrikeDrawsBothBladesOnceThenSheathesThem()
        {
            yield return stage.Begin(CourierStage.Square, (_, _) => new PlayerCommand { Strike = true });
            Transform belt = stage.Skin.rootBone.Find("Twin blades");
            Transform left = belt.Find("Left hilt/Blade");
            Transform right = belt.Find("Right hilt/Blade");
            Assert.That(left.gameObject.activeSelf || right.gameObject.activeSelf, Is.False);

            int draws = 0;
            bool drawn = false;
            float widest = 0, narrowest = float.MaxValue;
            for (int frame = 0; frame < 60; frame++)
            {
                yield return null;
                Assert.That(left.gameObject.activeSelf, Is.EqualTo(right.gameObject.activeSelf));
                if (!drawn && left.gameObject.activeSelf) draws++;
                drawn = left.gameObject.activeSelf;
                if (!drawn || left.localScale.z < 1f) continue;
                float gap = Vector3.Distance(left.position, right.position);
                widest = Mathf.Max(widest, gap);
                narrowest = Mathf.Min(narrowest, gap);
            }

            Assert.That(draws, Is.EqualTo(1));
            Assert.That(widest - narrowest, Is.GreaterThan(0.6f), "The hands should sweep together.");
            Assert.That(drawn, Is.False);
            foreach (string side in new[] { "Left", "Right" })
            {
                Transform guard = belt.Find(side + " hilt");
                Transform sheath = belt.Find(side + " sheath");
                Assert.That(Vector3.Distance(guard.position, sheath.position), Is.LessThan(0.001f));
                Assert.That(Quaternion.Angle(guard.rotation, sheath.rotation), Is.LessThan(0.1f));
            }
        }

        [UnityTest]
        public IEnumerator ShootingAndSlashingInTheAirKeepsTheLineAttached()
        {
            yield return stage.Begin(CourierStage.Square, (t, s) => CourierStage.AimAt(Tower, s, new PlayerCommand
            {
                Yaw = 180, Move = Vector2.up, Jump = t > 0.3f, GrappleRight = t > 0.2f,
                Fire = t > 0.6f, FireAim = Vector3.up, Strike = t > 0.72f
            }));
            // Check the shot before the strike, which can refill the launcher on contact.
            for (int frame = 0; frame < 41; frame++) yield return null;
            Assert.That(stage.Player.Current.DartsUsed, Is.EqualTo(1));
            Assert.That(stage.Player.Current.Right.Attached && !stage.Player.Current.Grounded, Is.True);
            for (int frame = 41; frame < 54; frame++) yield return null;
            PlayerState state = stage.Player.Current;
            Assert.That(state.Right.Attached && !state.Grounded, Is.True);
            Assert.That(state.DartsUsed, Is.EqualTo(state.StrikeSpent ? 0 : 1));
            Assert.That(stage.Skin.rootBone.Find("Twin blades/Right hilt/Blade").gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator ALongWeaponIsSwungWithBothHandsAndGoesBack([Values(MeleeWeapon.Lance, MeleeWeapon.Maul)] MeleeWeapon kind)
        {
            yield return stage.Begin(CourierStage.Square, (t, _) => new PlayerCommand
                { Strike = t > 0.1f, HasLoadout = true, Loadout = new Loadout { Melee = kind } });
            for (int frame = 0; frame < 3; frame++) yield return null;
            Transform weapon = Find("Long weapon");
            Assert.That(weapon, Is.Not.Null, "The courier does not carry it");
            Assert.That(Find("Twin blades"), Is.Null, "The blades are still there");

            Vector3 stowed = weapon.localPosition;
            Transform left = stage.Bone("left cable guide"), right = stage.Bone("right cable guide");
            float furthest = 0, closest = float.MaxValue;
            for (int frame = 0; frame < 90; frame++)
            {
                yield return null;
                furthest = Mathf.Max(furthest, Vector3.Distance(weapon.localPosition, stowed));
                float fromHaft = Mathf.Max(FromHaft(left.position), FromHaft(right.position));
                closest = Mathf.Min(closest, fromHaft);
            }

            Assert.That(furthest, Is.GreaterThan(0.4f), "It stays on the back");
            Assert.That(closest, Is.LessThan(0.2f), "The hands never hold it");
            Assert.That(Vector3.Distance(weapon.localPosition, stowed), Is.LessThan(0.001f), "It never goes back");

            float FromHaft(Vector3 hand) => Vector3.Cross(hand - weapon.position, weapon.forward).magnitude;
            Transform Find(string part) => System.Array.Find(stage.View.GetComponentsInChildren<Transform>(), found => found.name == part);
        }

        [UnityTest]
        public IEnumerator PlantedFeetStandStillInARun()
        {
            yield return stage.Begin(CourierStage.Square, (_, _) => new PlayerCommand { Move = Vector2.right });
            int planted = 0, inFlight = 0;
            for (int frame = 0; frame < 90; frame++)
            {
                yield return null;
                float slip = stage.Slip(minFramesDown: 3);
                if (frame < 40) continue;
                if (slip < 0)
                {
                    inFlight++;
                    continue;
                }
                planted++;
                Assert.That(slip, Is.LessThan(1.5f), $"The planted foot slides in frame {frame}");
            }
            Assert.That(planted, Is.GreaterThan(5), "No foot ever stays on the ground");
            Assert.That(inFlight, Is.GreaterThan(5), "A sprint has moments with both feet off the ground");
        }

        [UnityTest]
        public IEnumerator BothFeetRestOnTheGroundWhenStanding()
        {
            yield return stage.Begin(new Vector3(-16, 16, 46), (_, _) => default, settleFrames: 90);
            foreach (string name in new[] { "left boot", "right boot" })
            {
                Vector3 ankle = stage.Bone(name).position;
                Assert.That(stage.Session.Simulation.World.Raycast(ankle, Vector3.down, 1f, out SurfaceHit ground), Is.True);
                Assert.That(ground.Distance, Is.InRange(0.05f, 0.16f), name);
            }
        }

        [UnityTest]
        public IEnumerator AJumpDrivesOneKneeUpAndALandingBendsBoth()
        {
            yield return stage.Begin(CourierStage.Square, (t, _) => new PlayerCommand
                { Move = Vector2.right, Jump = t is > 0.6f and < 0.7f });
            float widest = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                yield return null;
                if (stage.Player.Current.Grounded) continue;
                widest = Mathf.Max(widest, Mathf.Abs(stage.Bone("left shin").position.y - stage.Bone("right shin").position.y));
            }
            Assert.That(widest, Is.GreaterThan(0.15f), "Both knees stay level in a running jump");

            yield return stage.Begin(CourierStage.Square + Vector3.up * 25, (_, _) => default, settleFrames: 0);
            for (int frame = 0; frame < 200 && !stage.Player.Current.Grounded; frame++) yield return null;
            Assert.That(stage.Player.Current.Grounded, Is.True);
            float lowest = float.MaxValue;
            for (int frame = 0; frame < 20; frame++)
            {
                yield return null;
                lowest = Mathf.Min(lowest, stage.Skin.rootBone.position.y - stage.Player.Current.Position.y);
            }
            Assert.That(lowest, Is.LessThan(0.75f), "A fall of 25 m does not bend the knees");
            for (int frame = 0; frame < 90; frame++) yield return null;
            Assert.That(stage.Skin.rootBone.position.y - stage.Player.Current.Position.y, Is.GreaterThan(0.88f), "Never stands up again");
        }

        [UnityTest]
        public IEnumerator TheBodyHangsFromTheLineAndTheHandPointsAlongIt()
        {
            yield return stage.Begin(CourierStage.Square, (t, s) => CourierStage.AimAt(Tower, s, new PlayerCommand
                { Yaw = 180, Move = Vector2.up, Jump = t > 0.3f, GrappleRight = t > 0.2f }));
            for (int frame = 0; frame < 54; frame++) yield return null;
            PlayerState state = stage.Player.Current;
            Assert.That(state.Right.Attached && !state.Grounded, Is.True);
            Transform shoulder = stage.Bone("right shoulder");
            Vector3 line = state.Right.Anchor - shoulder.position;
            Vector3 arm = stage.Bone("right cable guide").position - shoulder.position;
            Assert.That(Vector3.Angle(arm, line), Is.LessThan(25f), "The arm does not point along its line");
            Assert.That(Vector3.Angle(stage.Skin.rootBone.up, line), Is.LessThan(35f), "The body does not hang from its line");
            Assert.That(Vector3.Angle(stage.Skin.rootBone.up, Vector3.up), Is.GreaterThan(20f), "The body stays upright");
        }

        [UnityTest]
        public IEnumerator NoJointJumpsWhenTheMovementChanges()
        {
            // Everything in a row: run, reverse, jump, reel, let go, fall and land.
            yield return stage.Begin(CourierStage.Square, (t, s) => CourierStage.AimAt(Tower, s, new PlayerCommand
            {
                Yaw = 180,
                Move = t < 0.4f ? Vector2.down : t < 2f ? Vector2.up : default,
                Jump = t is > 0.9f and < 1.7f,
                GrappleRight = t is > 1f and < 1.7f,
            }));
            Transform[] bones = stage.Skin.bones;
            var last = new Quaternion[bones.Length];
            bool landed = false;
            for (int frame = 0; frame < 260; frame++)
            {
                yield return null;
                landed |= frame > 120 && stage.Player.Current.Grounded;
                for (int i = 0; i < bones.Length; i++)
                {
                    Quaternion now = bones[i].localRotation;
                    Assert.That(float.IsNaN(now.x + now.y + now.z + now.w), Is.False, $"{bones[i].name} is broken in frame {frame}");
                    if (frame > 0 && !bones[i].name.StartsWith("Scarf"))
                        Assert.That(Quaternion.Angle(now, last[i]), Is.LessThan(50f), $"{bones[i].name} jumps in frame {frame}");
                    last[i] = now;
                }
            }
            Assert.That(landed, Is.True, "The route never came back to the ground");
        }
    }
}
#endif
