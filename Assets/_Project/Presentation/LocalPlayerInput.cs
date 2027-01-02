using Game.Core;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Game.Presentation
{
    /// <summary>Turns one local player's devices into commands, and holds where that player looks.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class LocalPlayerInput : MonoBehaviour, ICommandSource
    {
        private const float AimDistance = 200f;

        [SerializeField] private float mouseDegreesPerPixel = 0.1f;
        [SerializeField] private float stickDegreesPerSecond = 200f;
        [SerializeField] private float minPitch = -75f;
        [SerializeField] private float maxPitch = 80f;

        private InputAction move;
        private InputAction look;
        private InputAction jump;
        private InputAction dashLeft;
        private InputAction dashRight;
        private InputAction grappleRight;
        private InputAction respawn;
        private InputAction strike;
        private InputAction fire;

        // A tap can start and end between two simulation steps, so remember it until the next one.
        private bool jumpTapped;
        private bool dashLeftTapped;
        private bool dashRightTapped;
        private bool rightTapped;
        private bool respawnTapped;
        private bool strikeTapped;
        private bool fireTapped;

        private OpposingKeys sideways;
        private OpposingKeys forwards;

        private PlayerSimulation simulation;
        private SimulatedPlayer player;
        private Transform view;

        public float MouseDegreesPerPixel => mouseDegreesPerPixel;

        /// <summary>What the player chose in the menu. It applies the next time they start afresh.</summary>
        public Loadout Loadout { get; set; }

        /// <summary>Heading of the view in degrees.</summary>
        public float Yaw { get; private set; }

        /// <summary>Downward tilt of the view in degrees.</summary>
        public float Pitch { get; private set; } = 5f;

        /// <summary>Connects the input to its player and to the camera that player looks through.</summary>
        public void Bind(PlayerSimulation ownSimulation, SimulatedPlayer ownPlayer, Transform ownView)
        {
            simulation = ownSimulation;
            player = ownPlayer;
            view = ownView;
        }

        /// <summary>Direction from the player's chest to whatever a line would hold on to under the crosshair.</summary>
        public Vector3 Aim()
        {
            return Aim(false);
        }

        /// <summary>
        /// Weak points and other players have no collider. Without them the crosshair would measure to the wall
        /// behind, and a dart, which starts beside the camera, would fly past them.
        /// </summary>
        private Vector3 Aim(bool atTargets)
        {
            if (player == null)
            {
                return Vector3.forward;
            }

            Vector3 chest = PlayerMotor.Chest(player.Current, simulation.Tuning);

            // Start level with the player, so walls between camera and player are never the target.
            float ahead = Mathf.Max(0f, Vector3.Dot(chest - view.position, view.forward));
            Vector3 origin = view.position + view.forward * ahead;
            float distance = simulation.World.Raycast(origin, view.forward, AimDistance, out SurfaceHit hit)
                ? hit.Distance
                : AimDistance;
            if (atTargets && simulation.Creatures != null)
            {
                simulation.Creatures.TryFindEmberAhead(origin, view.forward, ref distance, out _, out _);
                foreach (SimulatedPlayer other in simulation.Players)
                {
                    if (other != player)
                    {
                        PlayerCombat.IsAhead(origin, view.forward, other.Current.Position, simulation.Creatures.Tuning,
                            simulation.Tuning, ref distance);
                    }
                }
            }

            return (origin + view.forward * distance - chest).normalized;
        }

        public PlayerCommand NextCommand()
        {
            bool fires = fireTapped || fire.IsPressed();
            var command = new PlayerCommand
            {
                Move = ReadMove(),
                Yaw = Yaw,
                Aim = Aim(),
                Jump = jumpTapped || jump.IsPressed(),
                DashLeft = dashLeftTapped || dashLeft.IsPressed(),
                DashRight = dashRightTapped || dashRight.IsPressed(),
                GrappleRight = rightTapped || grappleRight.IsPressed(),
                Respawn = respawnTapped,
                Strike = strikeTapped || strike.IsPressed(),
                Fire = fires,
                FireAim = fires ? Aim(true) : default,
                Loadout = Loadout,
                HasLoadout = true,
            };
            jumpTapped = rightTapped = respawnTapped = strikeTapped = fireTapped = false;
            dashLeftTapped = dashRightTapped = false;
            return command;
        }

        /// <summary>
        /// Reads the move action. Quick changes between two opposite keys overlap for a moment, which the
        /// action reports as no input, so then the newest key decides.
        /// </summary>
        private Vector2 ReadMove()
        {
            bool left = false, right = false, up = false, down = false;
            foreach (InputControl control in move.controls)
            {
                if (control is not ButtonControl { isPressed: true })
                {
                    continue;
                }

                switch (move.bindings[move.GetBindingIndexForControl(control)].name)
                {
                    case "left": left = true; break;
                    case "right": right = true; break;
                    case "up": up = true; break;
                    case "down": down = true; break;
                }
            }

            Vector2 value = move.ReadValue<Vector2>();
            value.x = sideways.Resolve(left, right, value.x);
            value.y = forwards.Resolve(down, up, value.y);
            return Vector2.ClampMagnitude(value, 1f);
        }

        private void Awake()
        {
            InputActionMap map = InputSystem.actions.FindActionMap("Player", throwIfNotFound: true);
            move = map.FindAction("Move", throwIfNotFound: true);
            look = map.FindAction("Look", throwIfNotFound: true);
            jump = map.FindAction("Jump", throwIfNotFound: true);
            dashLeft = map.FindAction("DashLeft", throwIfNotFound: true);
            dashRight = map.FindAction("DashRight", throwIfNotFound: true);
            grappleRight = map.FindAction("GrappleRight", throwIfNotFound: true);
            respawn = map.FindAction("Respawn", throwIfNotFound: true);
            strike = map.FindAction("Attack", throwIfNotFound: true);
            fire = map.FindAction("Fire", throwIfNotFound: true);
        }

        private void Update()
        {
            jumpTapped |= jump.WasPressedThisFrame();
            dashLeftTapped |= dashLeft.WasPressedThisFrame();
            dashRightTapped |= dashRight.WasPressedThisFrame();
            rightTapped |= grappleRight.WasPressedThisFrame();
            respawnTapped |= respawn.WasPressedThisFrame();
            strikeTapped |= strike.WasPressedThisFrame();
            fireTapped |= fire.WasPressedThisFrame();
            ReadMove();

            // A mouse reports how far it moved; a stick reports how fast to turn.
            bool pointer = look.activeControl?.device is Pointer;
            Vector2 turn = look.ReadValue<Vector2>() * (pointer ? mouseDegreesPerPixel : stickDegreesPerSecond * Time.deltaTime);
            Yaw = Mathf.Repeat(Yaw + turn.x, 360f);
            Pitch = Mathf.Clamp(Pitch - turn.y, minPitch, maxPitch);
        }
    }
}
