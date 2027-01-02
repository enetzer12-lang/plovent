using Game.Core;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Game.Presentation
{
    /// <summary>Starts the movement prototype: one local player with an input, a body, a camera and a HUD.</summary>
    public sealed class PrototypeSession : MonoBehaviour
    {
        [SerializeField] private PlayerSimulation simulation;
        [SerializeField] private LocalPlayerInput input;
        [SerializeField] private PlayerView view;
        [SerializeField] private FollowCamera followCamera;
        [SerializeField] private PrototypeHud hud;
        [SerializeField] private Transform spawnPoint;

        public SimulatedPlayer Player { get; private set; }
        public PlayerSimulation Simulation => simulation;
        public LocalPlayerInput Input => input;
        public Transform ViewCamera => followCamera.transform;
        public Vector3 SpawnPoint => spawnPoint.position;

        /// <summary>Off while the network runs the movement, because everyone must use the same numbers.</summary>
        public bool AllowTuning { get; set; } = true;

        public bool MenuOpen { get; private set; }

        public void Resume()
        {
            MenuOpen = false;
            CaptureMouse(true);
        }

        private void Start()
        {
            Player = simulation.AddPlayer(input, spawnPoint.position);
            input.Bind(simulation, Player, followCamera.transform);
            view.Bind(Player, simulation);
            followCamera.Bind(simulation, Player, input);
            hud.Bind(this);
            CaptureMouse(true);
        }

        private void Update()
        {
            if (AllowTuning && !MenuOpen)
            {
                Tune();
            }

            if (InputSystem.actions.FindAction("UI/Cancel").WasPressedThisFrame())
            {
                MenuOpen = !MenuOpen;
                CaptureMouse(!MenuOpen);
            }
        }

        /// <summary>Lets a playtester find the right feel without a new build.</summary>
        private void Tune()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            MovementTuning tuning = simulation.Tuning;
            (float, float) before = (tuning.SteerStrength, tuning.MoveResponse);
            tuning.SteerStrength = Adjust(tuning.SteerStrength, 0f, keyboard.leftBracketKey, keyboard.rightBracketKey);
            tuning.MoveResponse = Adjust(tuning.MoveResponse, 0.1f, keyboard.minusKey, keyboard.equalsKey);
            if (before != (tuning.SteerStrength, tuning.MoveResponse))
            {
                simulation.RefreshTuning();
            }
        }

        /// <summary>Changes a scale by 10% for each key press.</summary>
        private static float Adjust(float value, float min, KeyControl less, KeyControl more)
        {
            int change = (more.wasPressedThisFrame ? 1 : 0) - (less.wasPressedThisFrame ? 1 : 0);
            return change == 0 ? value : Mathf.Clamp(Mathf.Round(value * 10f + change) / 10f, min, 3f);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused && Player != null && enabled)
            {
                CaptureMouse(!MenuOpen);
            }
        }

        private void OnDisable()
        {
            CaptureMouse(false);
        }

        private static void CaptureMouse(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }
    }
}
