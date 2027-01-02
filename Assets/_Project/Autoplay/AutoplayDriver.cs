using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.Core;
using Game.Gameplay;
using Game.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Game.Autoplay
{
    /// <summary>
    /// Plays through a simulated keyboard and mouse, so a route exercises the same input, camera and
    /// movement code as a person. It may read game state to decide what to press, but never writes it,
    /// except for placing the player at the start of a route.
    /// </summary>
    public sealed class AutoplayDriver
    {
        private readonly PlayerSimulation simulation;
        private readonly SimulatedPlayer player;
        private readonly LocalPlayerInput input;
        private readonly Transform view;
        private readonly Camera viewCamera;
        private readonly Transform body;
        private readonly AutoplayReport report;
        private readonly string folder;
        private readonly Keyboard keyboard;
        private readonly Mouse mouse;
        private readonly StringBuilder samples = new("route,time,x,y,z,speed,grounded,left,right\n");

        private string route;
        private float started;
        private Vector3? lookAt;
        private float yaw;
        private float pitch;

        public AutoplayDriver(PrototypeSession session, AutoplayReport report, string folder)
        {
            simulation = session.Simulation;
            player = session.Player;
            input = session.Input;
            view = session.ViewCamera;
            viewCamera = view.GetComponent<Camera>();
            body = UnityEngine.Object.FindAnyObjectByType<PlayerView>().transform;
            this.report = report;
            this.folder = folder;

            // The real mouse and keyboard must not disturb the run.
            foreach (InputDevice device in new List<InputDevice>(InputSystem.devices))
            {
                InputSystem.DisableDevice(device);
            }

            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        // What the simulated hands are holding.
        public bool Forward { get; set; }
        public bool Jump { get; set; }

        /// <summary>Holds the grapple line.</summary>
        public bool Line { get; set; }
        public bool StrafeLeft { get; set; }
        public bool StrafeRight { get; set; }
        public bool DashLeft { get; set; }
        public bool DashRight { get; set; }
        public bool Strike { get; set; }
        public bool Fire { get; set; }

        private Key tapped = Key.None;

        public MovementTuning Tuning => simulation.Tuning;
        public IWorldQuery World => simulation.World;
        public PlayerState State => player.Current;
        public Vector3 Position => player.Current.Position;
        public float Speed => player.Current.Velocity.magnitude;
        public float Seconds => Time.time - started;
        public float TopSpeed { get; private set; }
        public float Highest { get; private set; }
        public float Lowest { get; private set; }

        /// <summary>Where the drawn body faces, in degrees to the right of the view.</summary>
        public float BodyHeading => Mathf.DeltaAngle(view.eulerAngles.y,
            Mathf.Atan2(body.forward.x, body.forward.z) * Mathf.Rad2Deg);

        /// <summary>How far the middle of the body moved across the screen, in percent of its width.</summary>
        public float ScreenSway => (screenRight - screenLeft) * 100f;

        private float screenLeft;
        private float screenRight;

        /// <summary>Starts a route: releases everything and places the player.</summary>
        /// <param name="loadout">Not what somebody chose on this computer, so that results can be compared.</param>
        public IEnumerator Begin(string name, Vector3 position, Loadout loadout = default)
        {
            input.Loadout = loadout;
            route = name;
            report.routes.Add(name);
            Forward = Jump = Line = StrafeLeft = StrafeRight = Strike = Fire = false;
            DashLeft = DashRight = false;
            Look(0f, 5f);
            yield return Wait(0.1f);
            simulation.Place(player, position);
            yield return Wait(0.6f);
            Measure();
        }

        /// <summary>Restarts the clock and the speed and height records.</summary>
        public void Measure()
        {
            started = Time.time;
            TopSpeed = 0f;
            Highest = Lowest = Position.y;
            screenLeft = screenRight = BodyOnScreen();
        }

        public void Look(float toYaw, float toPitch)
        {
            lookAt = null;
            yaw = toYaw;
            pitch = toPitch;
        }

        /// <summary>Keeps turning the view towards a point.</summary>
        public void LookAt(Vector3 point)
        {
            lookAt = point;
        }

        /// <summary>Presses and releases one key.</summary>
        public IEnumerator Tap(Key key)
        {
            tapped = key;
            yield return Wait(0.06f);
            tapped = Key.None;
            yield return Wait(0.06f);
        }

        public IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return null;
            }
        }

        /// <summary>Waits for a condition. Running out of time is normal; the route's checks judge the result.</summary>
        public IEnumerator Until(Func<bool> condition, float timeout)
        {
            float end = Time.time + timeout;
            while (Time.time < end && !condition())
            {
                yield return null;
            }
        }

        /// <summary>Aims at a point, attaches, swings below it and lets go once past it.</summary>
        public IEnumerator Swing(Vector3 anchor, float timeout = 3f)
        {
            lookAt = anchor;
            yield return Until(() => WouldAttachNear(anchor), 1.5f);
            Line = true;
            yield return Wait(0.1f);
            Look(0f, 0f);

            // Reel in until the line is short enough to swing clear of the ground.
            float end = Time.time + timeout;
            while (Time.time < end && Position.z < anchor.z + 2f)
            {
                GrappleLine line = State.Right;
                Jump = line.Attached && line.Length > anchor.y * 0.6f;
                yield return null;
            }

            Jump = false;
            Line = false;
        }

        public void Check(string name, float value, float min, float max, string unit)
        {
            report.checks.Add(new AutoplayCheck
            {
                route = route,
                name = name,
                value = value,
                min = min,
                max = max,
                unit = unit,
                passed = value >= min && value <= max,
            });
        }

        public IEnumerator Screenshot(string name)
        {
            string file = $"{route}-{name}.png";
            report.screenshots.Add(file);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, file));
            yield return null;
        }

        /// <summary>Called once per frame, before the game reads its input.</summary>
        public void Update()
        {
            TopSpeed = Mathf.Max(TopSpeed, Speed);
            Highest = Mathf.Max(Highest, Position.y);
            Lowest = Mathf.Min(Lowest, Position.y);
            screenLeft = Mathf.Min(screenLeft, BodyOnScreen());
            screenRight = Mathf.Max(screenRight, BodyOnScreen());
            samples.AppendLine(FormattableString.Invariant(
                $"{route},{Seconds:0.00},{Position.x:0.00},{Position.y:0.00},{Position.z:0.00},{Speed:0.00},{State.Grounded},{State.Left.Attached},{State.Right.Attached}"));

            var keys = new KeyboardState();
            keys.Set(Key.W, Forward);
            keys.Set(Key.Space, Jump);
            keys.Set(Key.A, StrafeLeft);
            keys.Set(Key.D, StrafeRight);
            keys.Set(Key.Q, DashLeft);
            keys.Set(Key.E, DashRight);
            keys.Set(Key.F, Strike);
            if (tapped != Key.None)
            {
                keys.Set(tapped, true);
            }

            InputSystem.QueueStateEvent(keyboard, keys);

            InputSystem.QueueStateEvent(mouse, new MouseState { delta = Turn() }
                .WithButton(MouseButton.Left, Fire)
                .WithButton(MouseButton.Right, Line));
        }

        public void SaveSamples()
        {
            File.WriteAllText(Path.Combine(folder, "samples.csv"), samples.ToString());
        }

        private float BodyOnScreen()
        {
            return viewCamera.WorldToViewportPoint(body.TransformPoint(Vector3.up * (simulation.Tuning.Height * 0.5f))).x;
        }

        private bool WouldAttachNear(Vector3 anchor)
        {
            return PlayerMotor.TryFindAnchor(State, input.Aim(), simulation.Tuning, simulation.World, out Vector3 found)
                && Vector3.Distance(found, anchor) < 5f;
        }

        /// <summary>Mouse movement that turns the view part of the way to where it should look.</summary>
        private Vector2 Turn()
        {
            const float partPerFrame = 0.4f;
            if (lookAt.HasValue)
            {
                Vector3 angles = Quaternion.LookRotation(lookAt.Value - view.position).eulerAngles;
                yaw = angles.y;
                pitch = Mathf.DeltaAngle(0f, angles.x);
            }

            return new Vector2(Mathf.DeltaAngle(input.Yaw, yaw), input.Pitch - pitch) * (partPerFrame / input.MouseDegreesPerPixel);
        }
    }
}
