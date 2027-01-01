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
        [SerializeField, Tooltip("On a line, how far the body turns from the flight towards the input, in degrees.")]
        private float maxLineTurn = 80f;
        [SerializeField, Tooltip("Height of the point the body turns and leans around.")] private float centreHeight = 0.9f;
        [SerializeField, Tooltip("How long a fired line takes to reach its anchor. Visual only.")] private float shotTime = 0.07f;

        private SimulatedPlayer player;
        private float leftShot;
        private float rightShot;

        public void Bind(SimulatedPlayer ownPlayer)
        {
            player = ownPlayer;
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
            DrawLine(leftLine, leftHand, state.Left, ref leftShot);
            DrawLine(rightLine, rightHand, state.Right, ref rightShot);
        }

        private void Turn(in PlayerState state)
        {
            Vector3 heading = Heading(state);
            if (heading.magnitude < 0.5f)
            {
                heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            }

            float lean = state.Grounded ? 0f : maxLean * Mathf.Clamp01(state.Velocity.magnitude / 30f);
            Quaternion target = Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(lean, 0f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }

        /// <summary>Faces the input at once, instead of waiting for the movement to follow it.</summary>
        private Vector3 Heading(in PlayerState state)
        {
            Vector3 flight = Vector3.ProjectOnPlane(state.Velocity, Vector3.up);
            if (state.MoveInput.sqrMagnitude < 0.01f)
            {
                return flight;
            }

            Vector3 input = state.MoveInput.normalized;
            if (state.Grounded || !state.AnyLineAttached || flight.magnitude < 0.5f)
            {
                return input;
            }

            // A line decides most of the flight, so keep showing that too. Input against it only brakes.
            return Vector3.Dot(input, flight.normalized) < -0.9f
                ? flight
                : Vector3.RotateTowards(flight.normalized, input, maxLineTurn * Mathf.Deg2Rad, 0f);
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
}
