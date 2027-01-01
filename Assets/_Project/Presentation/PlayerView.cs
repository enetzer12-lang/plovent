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
            // On the ground, face the input at once instead of waiting for the speed to follow.
            bool steered = state.Grounded && state.MoveInput.sqrMagnitude > 0.01f;
            Vector3 heading = steered
                ? state.MoveInput.normalized
                : Vector3.ProjectOnPlane(state.Velocity, Vector3.up);
            if (heading.magnitude < 0.5f)
            {
                heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            }

            float lean = state.Grounded ? 0f : maxLean * Mathf.Clamp01(state.Velocity.magnitude / 30f);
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
}
