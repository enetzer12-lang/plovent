using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>Draws one simulated player: the body and both grapple lines.</summary>
    [DefaultExecutionOrder(50)]
    public sealed class PlayerView : MonoBehaviour
    {
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform rightHand;
        [SerializeField] private LineRenderer leftLine;
        [SerializeField] private LineRenderer rightLine;
        [SerializeField] private float turnSpeed = 25f;
        [SerializeField, Tooltip("Largest forward lean at high speed, in degrees.")] private float maxLean = 35f;
        [SerializeField, Tooltip("Height of the point the body turns and leans around.")] private float centreHeight = 0.9f;
        [SerializeField, Tooltip("How long a fired line takes to reach its anchor. Visual only.")] private float shotTime = 0.07f;

        private SimulatedPlayer player;
        private PlayerSimulation simulation;
        private MovementTuning defaultTuning;
        private IBodyPose pose;
        private DartAim dartAim;
        private DashJet jet;
        private float leftShot;
        private float rightShot;

        /// <param name="ownSimulation">Lets a jointed body find the ground under its feet. Optional.</param>
        public void Bind(SimulatedPlayer ownPlayer, PlayerSimulation ownSimulation = null)
        {
            player = ownPlayer;
            simulation = ownSimulation;
            pose = GetComponentInChildren<IBodyPose>();
        }

        private void LateUpdate()
        {
            if (player == null)
            {
                return;
            }

            PlayerState state = player.Current;
            Turn(state);

            // Lean around the middle of the body. Around the feet, the whole body would swing sideways.
            Vector3 centre = Vector3.up * centreHeight;
            transform.position = player.DrawnPosition(PlayerSimulation.DrawBlend) + centre - transform.rotation * centre;
            if (pose != null)
            {
                MovementTuning tuning = simulation != null ? simulation.TuningOf(state) : defaultTuning ??= new MovementTuning();
                pose.Pose(player, tuning, simulation != null ? simulation.World : null, PlayerSimulation.DrawBlend, Time.deltaTime);
            }

            DrawDash(state);
            DrawLine(leftLine, leftHand, state.Left, ref leftShot);
            DrawLine(rightLine, rightHand, state.Right, ref rightShot);
        }

        private void OnDisable()
        {
            jet?.Destroy();
            jet = null;
        }

        private void DrawDash(in PlayerState state)
        {
            MovementTuning tuning = simulation != null ? simulation.Tuning : defaultTuning ??= new MovementTuning();
            jet ??= new DashJet(leftLine.sharedMaterial);
            jet.Draw(player.DrawnPosition(PlayerSimulation.DrawBlend), state, PlayerMotor.DashLeft(state, tuning));
        }

        private void Turn(in PlayerState state)
        {
            // Face the input at once, instead of waiting for the movement to follow it.
            Vector3 heading = state.MoveInput.sqrMagnitude > 0.01f
                ? state.MoveInput.normalized
                : Vector3.ProjectOnPlane(state.Velocity, Vector3.up);
            if (dartAim.Step(state, Time.deltaTime))
            {
                // For a moment after a shot, face where it went, or the arm would point through the body.
                heading = Vector3.ProjectOnPlane(state.FireAim, Vector3.up).normalized;
            }

            if (heading.magnitude < 0.5f)
            {
                heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            }

            // A jointed body leans by itself, from the hips.
            float lean = pose != null || state.Grounded ? 0f : maxLean * Mathf.Clamp01(state.Velocity.magnitude / 30f);
            Quaternion target = Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(lean, 0f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }

        private void DrawLine(LineRenderer line, Transform hand, in GrappleLine state, ref float shot)
        {
            line.enabled = state.Attached;
            shot = state.Attached ? Mathf.Clamp01(shot + Time.deltaTime / shotTime) : 0f;
            if (state.Attached)
            {
                line.SetPosition(0, hand.position);
                line.SetPosition(1, Vector3.Lerp(hand.position, state.Anchor, shot));
            }
        }
    }

    /// <summary>Knows from one frame to the next whether the player has just fired a dart.</summary>
    public struct DartAim
    {
        private const float Duration = 0.35f;

        private int used;
        private float left;

        /// <returns>True while the body should still point where the last dart went.</returns>
        public bool Step(in PlayerState state, float deltaTime)
        {
            left = state.DartsUsed > used ? Duration : Mathf.Max(0f, left - deltaTime);
            used = state.DartsUsed;
            return left > 0f;
        }
    }
}
