using Game.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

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

        private void Start()
        {
            Player = simulation.AddPlayer(input, spawnPoint.position);
            input.Bind(simulation, Player, followCamera.transform);
            view.Bind(Player);
            followCamera.Bind(simulation, Player, input);
            hud.Bind(simulation, Player, input);
            CaptureMouse(true);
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
