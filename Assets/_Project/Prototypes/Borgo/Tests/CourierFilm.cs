#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Game.Core;
using Game.Gameplay;
using Game.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Sandbox.Borgo.Tests
{
    /// <summary>
    /// Films the courier from the side and from behind while scripted commands move them through the real city.
    /// Not a check: run it by name to look at the poses. COURIER_TAKES=run,jump films only those, and
    /// COURIER_SMOOTH=1 makes enough pictures for a video. Output goes to .dev/courier-film/.
    /// </summary>
    public sealed class CourierFilm
    {
        private const int Width = 360;
        private const int Height = 400;

        private static IEnumerable<(string name, Vector3 start, float seconds, Func<float, PlayerState, PlayerCommand>)> Takes()
        {
            Vector3 square = CourierStage.Square;
            var clock = new Vector3(3, 19, 36);
            yield return ("idle", square, 2f, (_, _) => default);
            yield return ("strike", square, 0.8f, (t, _) => new PlayerCommand { Strike = t > 0.15f });
            foreach (MeleeWeapon weapon in new[] { MeleeWeapon.Lance, MeleeWeapon.Maul })
            {
                yield return ($"strike-{weapon}".ToLowerInvariant(), square, 1.4f, (t, _) => new PlayerCommand
                    { Strike = t > 0.15f, HasLoadout = true, Loadout = new Loadout { Melee = weapon } });
            }

            yield return ("run", square, 2f, (t, _) => new PlayerCommand { Move = t is > 0.3f and < 1.4f ? Vector2.right : default });
            yield return ("turn", square, 1.6f, (t, _) => new PlayerCommand
                { Move = t < 0.5f ? Vector2.right : t < 1f ? Vector2.up : Vector2.left });
            yield return ("jump", square, 2f, (t, _) => new PlayerCommand
                { Move = t > 0.2f ? Vector2.right : default, Jump = t is > 0.6f and < 0.7f });
            yield return ("hop", square, 1.8f, (t, _) => new PlayerCommand { Jump = t is > 0.3f and < 0.4f });
            yield return ("dash", square, 1.6f, (t, _) => new PlayerCommand { Move = Vector2.up, DashLeft = t is > 0.5f and < 0.6f });
            yield return ("air-dash", square, 1.6f, (t, _) => new PlayerCommand
                { Move = Vector2.up, Jump = t is > 0.3f and < 0.4f, DashRight = t is > 0.6f and < 0.7f });
            yield return ("roofs", new Vector3(-16, 16, 46), 2f, (t, _) => new PlayerCommand { Move = t > 0.5f ? Vector2.right : default });
            yield return ("reel", new Vector3(0, 12.6f, -15), 3.2f, (t, s) => CourierStage.AimAt(clock, s, new PlayerCommand
                { Move = Vector2.up, Jump = t is > 0.4f and < 1.2f, GrappleLeft = t is > 0.4f and < 1.3f }));
            yield return ("swing", new Vector3(0, 12.6f, -15), 3.6f, (t, s) => CourierStage.AimAt(clock + Vector3.up * 3, s, new PlayerCommand
                { Move = t < 0.7f ? Vector2.up : default, Jump = t is > 0.4f and < 0.5f, GrappleRight = t is > 0.55f and < 2.6f }));
            yield return ("both", new Vector3(6, 0.1f, -90), 3.4f, (t, s) => CourierStage.AimAt(
                t < 0.35f ? new Vector3(6, 31, -131) : new Vector3(4, 30, -131), s, new PlayerCommand
                { Yaw = 180, Move = t > 1f ? Vector2.up : default, Jump = t is > 0.5f and < 1.4f, GrappleRight = t is > 0.2f and < 1.5f, GrappleLeft = t is > 0.4f and < 1.5f }));
            yield return ("past", new Vector3(0, 12.6f, -15), 3.2f, (t, s) => CourierStage.AimAt(
                s.Position + (t < 1.5f ? new Vector3(-7, 3, 10) : new Vector3(7, 5, 10)), s, new PlayerCommand
                { Move = Vector2.up, Jump = t is > 0.4f and < 0.5f, GrappleLeft = t is > 0.55f and < 1.6f, GrappleRight = t is > 1.7f and < 2.7f }));
            yield return ("wall", square, 4f, (t, s) => CourierStage.AimAt(new Vector3(6, 31, -131), s, new PlayerCommand
                { Yaw = 180, Move = t < 1 ? Vector2.up : default, Jump = t > 0.3f, GrappleRight = t is > 0.2f and < 3.7f }));
            yield return ("fall", new Vector3(6, 34, -90), 3f, (t, _) => new PlayerCommand { Move = t < 0.4f ? Vector2.right : default });
            yield return ("slide", new Vector3(6, 3, -100), 2.4f, (_, _) => default);
        }

        [UnityTest, Explicit("Only makes pictures"), Timeout(600000)]
        public IEnumerator Film()
        {
            var stage = new CourierStage();
            yield return stage.Load();
            SkinnedMeshRenderer skin = stage.Skin;
            Camera camera = stage.Session.ViewCamera.GetComponent<Camera>();
            camera.GetComponent<FollowCamera>().enabled = false;
            camera.enabled = false;
            camera.fieldOfView = 32;

            string folder = Path.GetFullPath(".dev/courier-film");
            Directory.CreateDirectory(folder);
            var target = new RenderTexture(Width, Height, 24);
            var sheet = new Texture2D(Width * 2, Height, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            var csv = new StringBuilder("take,frame,time,vx,vy,vz,grounded,slip,turn,bone\n");
            int every = Environment.GetEnvironmentVariable("COURIER_SMOOTH") == "1" ? 2 : 6;
            string only = Environment.GetEnvironmentVariable("COURIER_TAKES");
            foreach (var (name, start, seconds, play) in Takes())
            {
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), name) < 0) continue;
                yield return stage.Begin(start, play, name == "fall" ? 0 : 40);
                if (name == "slide")
                {
                    PlayerState fast = stage.Player.Current;
                    fast.Velocity = new Vector3(0, 0, 30);
                    typeof(SimulatedPlayer).GetProperty("Current").SetValue(stage.Player, fast);
                }
                string takeFolder = Path.Combine(folder, name);
                if (Directory.Exists(takeFolder)) Directory.Delete(takeFolder, true);
                Directory.CreateDirectory(takeFolder);
                var last = new Quaternion[skin.bones.Length];
                Vector3 side = Vector3.right;
                for (int frame = 0; frame < seconds * 60; frame++)
                {
                    yield return null;
                    PlayerState state = stage.Player.Current;

                    float slip = stage.Slip(minFramesDown: 2);
                    float turn = 0;
                    string bone = "";
                    for (int i = 0; i < last.Length; i++)
                    {
                        Quaternion now = skin.bones[i].localRotation;
                        float angle = frame == 0 ? 0 : Quaternion.Angle(now, last[i]);
                        if (angle > turn && i is not (3 or 4)) (turn, bone) = (angle, skin.bones[i].name);
                        last[i] = now;
                    }
                    csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "{0},{1},{2:0.000},{3:0.00},{4:0.00},{5:0.00},{6},{7:0.00},{8:0.0},{9}", name, frame, frame / 60f,
                        state.Velocity.x, state.Velocity.y, state.Velocity.z, state.Grounded ? 1 : 0, slip, turn, bone));

                    if (frame % every != 0) continue;
                    Vector3 travel = Vector3.ProjectOnPlane(state.Velocity, Vector3.up);
                    if (travel.magnitude > 3 && name != "turn") side = Vector3.Cross(Vector3.up, travel.normalized);
                    else if (frame == 0) side = name == "turn" ? Vector3.back : stage.View.transform.right;
                    Vector3 centre = stage.View.transform.position + Vector3.up * 1.05f;
                    Vector3 behind = Vector3.Cross(side, Vector3.up);
                    // Leave room for the tips when both arms are extended.
                    bool strikes = name.StartsWith("strike");
                    float distance = strikes ? 6.2f : 4.8f;
                    Vector3 profile = strikes ? side * 4.4f + behind * 3.6f : side * 5.2f;
                    Shoot(camera, target, sheet, 0, centre, profile + Vector3.up * 0.3f);
                    Shoot(camera, target, sheet, Width, centre, -behind * distance - side * 1.6f + Vector3.up * 1.1f);
                    File.WriteAllBytes(Path.Combine(takeFolder, $"{frame / every:000}.jpg"), sheet.EncodeToJPG(88));
                }
            }

            File.WriteAllText(Path.Combine(folder, "samples.csv"), csv.ToString());
            yield return stage.Unload();
        }

        private static void Shoot(Camera camera, RenderTexture target, Texture2D sheet, int x, Vector3 centre, Vector3 offset)
        {
            camera.transform.SetPositionAndRotation(centre + offset, Quaternion.LookRotation(-offset));
            camera.Render();
            RenderTexture.active = target;
            sheet.ReadPixels(new Rect(0, 0, Width, Height), x, 0);
            RenderTexture.active = null;
        }
    }
}
#endif
