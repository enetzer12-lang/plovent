using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using Game.Presentation;
using Game.Sandbox.Borgo;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Sandbox.LagSpike
{
    /// <summary>Lets a person play the spike with the prototype's controls and camera, and draws every player.</summary>
    [DefaultExecutionOrder(0)]
    public sealed class SpikeHuman : MonoBehaviour
    {
        private readonly Dictionary<SpikePlayer, SimulatedPlayer> drawn = new();
        private readonly Dictionary<SpikePlayer, PlayerView> views = new();

        private PlayerView template;
        private PlayerSimulation simulation;
        private SimulatedPlayer shown;
        private LocalPlayerInput input;
        private SpikeInput captured;
        private uint capturedTick;
        private GUIStyle label;

        public static SpikeHuman Active { get; private set; }

        /// <summary>Draws like for a person, but a bot plays. For measuring what the screen shows.</summary>
        public bool Autopilot { get; set; }

        public IReadOnlyDictionary<SpikePlayer, PlayerView> Views => views;

        /// <summary>A tap between two ticks must survive until the next tick, so presses add up within one.</summary>
        public SpikeInput NextInput(uint tick)
        {
            if (shown == null)
            {
                return default;
            }

            PlayerCommand command = input.NextCommand();
            bool same = tick == capturedTick;
            captured = new SpikeInput
            {
                Move = command.Move,
                Yaw = command.Yaw,
                Aim = command.Aim,
                Jump = command.Jump || (same && captured.Jump),
                GrappleLeft = command.GrappleLeft || (same && captured.GrappleLeft),
                GrappleRight = command.GrappleRight || (same && captured.GrappleRight),
                Respawn = command.Respawn || (same && captured.Respawn),
            };
            capturedTick = tick;
            return captured;
        }

        private void Awake()
        {
            Active = this;
            template = FindAnyObjectByType<PlayerView>();
            template.gameObject.SetActive(false);

            // It only holds the player for the camera and the input. The network runs the steps.
            var host = new GameObject("Shown player");
            simulation = host.AddComponent<PlayerSimulation>();
            simulation.enabled = false;
            input = host.AddComponent<LocalPlayerInput>();
        }

        private void LateUpdate()
        {
            RemoveGone();
            foreach (SpikePlayer player in SpikePlayer.All)
            {
                Draw(player);
                if (player.CanWriteState)
                {
                    Show(player);
                }
            }
        }

        private void Update()
        {
            if (InputSystem.actions.FindAction("UI/Cancel").WasPressedThisFrame())
            {
                CaptureMouse(false);
            }
            else if (InputSystem.actions.FindAction("UI/Click").WasPressedThisFrame())
            {
                CaptureMouse(true);
            }
        }

        private void OnDestroy()
        {
            Active = null;
            CaptureMouse(false);
        }

        private void Show(SpikePlayer player)
        {
            PlayerState state = player.State;
            state.Position = player.DrawnPosition;
            if (shown == null)
            {
                shown = simulation.AddPlayer(input, state.Position);
                simulation.Present(shown, state);
                FollowCamera follow = FindAnyObjectByType<FollowCamera>();
                input.Bind(simulation, shown, follow.transform);
                follow.Bind(simulation, shown, input);
                simulation.gameObject.AddComponent<PrototypeHud>().Bind(simulation, shown, input);
                CaptureMouse(true);
            }

            simulation.Present(shown, state);
        }

        /// <summary>Gives every player their own copy of the scene's courier.</summary>
        private void Draw(SpikePlayer player)
        {
            PlayerState state = player.State;
            state.Position = player.DrawnPosition;
            if (!drawn.TryGetValue(player, out SimulatedPlayer copy))
            {
                player.GetComponent<Renderer>().enabled = false;
                copy = simulation.AddPlayer(input, state.Position);
                PlayerView view = Instantiate(template, state.Position, Quaternion.identity);
                view.gameObject.SetActive(true);
                view.Bind(copy);
                view.GetComponentInChildren<CourierMotion>().Bind(copy);
                views.Add(player, view);
                drawn.Add(player, copy);
            }

            simulation.Present(copy, state);
        }

        private void RemoveGone()
        {
            foreach (SpikePlayer player in new List<SpikePlayer>(views.Keys))
            {
                if (!SpikePlayer.All.Contains(player))
                {
                    Destroy(views[player].gameObject);
                    views.Remove(player);
                    drawn.Remove(player);
                }
            }
        }

        private void OnGUI()
        {
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            string text = shown == null
                ? "Connecting..."
                : $"ping {Netcode.LocalConnection.RTT:0} ms\n{SpikePlayer.All.Count} players\n"
                    + $"corrections over 1 cm: {SpikeStats.Corrections.FindAll(value => value > 0.01f).Count}";
            GUI.Label(new Rect(Screen.width - 420, 16, 400, 90), text, label);
        }

        private static void CaptureMouse(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }
    }
}
