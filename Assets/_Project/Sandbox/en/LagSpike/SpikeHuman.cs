using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using Game.Presentation;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Sandbox.LagSpike
{
    /// <summary>Lets a person play the spike with the prototype's controls and camera, and draws every player.</summary>
    [DefaultExecutionOrder(60)]
    public sealed class SpikeHuman : MonoBehaviour
    {
        private sealed class Lines
        {
            public LineRenderer Left;
            public LineRenderer Right;
        }

        private readonly Dictionary<SpikePlayer, Lines> drawn = new();

        private PlayerSimulation simulation;
        private SimulatedPlayer shown;
        private LocalPlayerInput input;
        private SpikeInput captured;
        private uint capturedTick;
        private GUIStyle label;

        public static SpikeHuman Active { get; private set; }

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

            // It only holds the player for the camera and the input. The network runs the steps.
            var host = new GameObject("Shown player");
            simulation = host.AddComponent<PlayerSimulation>();
            simulation.enabled = false;
            input = host.AddComponent<LocalPlayerInput>();
        }

        private void LateUpdate()
        {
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
            state.Position = player.transform.position;
            if (shown == null)
            {
                shown = simulation.AddPlayer(input, state.Position);
                simulation.Present(shown, state);
                FollowCamera follow = Camera.main.gameObject.AddComponent<FollowCamera>();
                input.Bind(simulation, shown, follow.transform);
                follow.Bind(simulation, shown, input);
                simulation.gameObject.AddComponent<PrototypeHud>().Bind(simulation, shown, input);
                CaptureMouse(true);
            }

            simulation.Present(shown, state);
        }

        private void Draw(SpikePlayer player)
        {
            if (!drawn.TryGetValue(player, out Lines lines))
            {
                var material = new Material(player.GetComponentInChildren<Renderer>().sharedMaterial)
                {
                    color = player.CanWriteState ? new Color(1f, 0.7f, 0.2f) : Color.HSVToRGB(player.Ghost.OwnerNetworkId.Value * 0.13f % 1f, 0.7f, 0.9f),
                };
                player.GetComponentInChildren<Renderer>().material = material;

                // The capsule's middle is its origin, but a state's position is at the feet.
                Mesh mesh = player.GetComponentInChildren<MeshFilter>().mesh;
                Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] = Vector3.Scale(vertices[i], new Vector3(0.8f, 0.9f, 0.8f)) + Vector3.up * 0.9f;
                }

                mesh.vertices = vertices;
                mesh.RecalculateBounds();
                lines = new Lines { Left = Line(player.transform, material), Right = Line(player.transform, material) };
                drawn.Add(player, lines);
            }

            PlayerState state = player.State;
            Place(lines.Left, player.transform.position, state.Left);
            Place(lines.Right, player.transform.position, state.Right);
        }

        private static LineRenderer Line(Transform parent, Material material)
        {
            var line = new GameObject("Line").AddComponent<LineRenderer>();
            line.transform.SetParent(parent);
            line.sharedMaterial = material;
            line.widthMultiplier = 0.06f;
            line.positionCount = 2;
            return line;
        }

        private static void Place(LineRenderer line, Vector3 feet, in GrappleLine state)
        {
            line.enabled = state.Attached;
            line.SetPosition(0, feet + Vector3.up * 1.2f);
            line.SetPosition(1, state.Anchor);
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
