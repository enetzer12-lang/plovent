using Game.Core;
using Game.Gameplay;
using Game.Presentation;
using UnityEngine;

namespace Game.Sandbox.Borgo
{
    // Pose the wrists before PlayerView draws its lines. Movement and collision stay with the simulation.
    [DefaultExecutionOrder(40)]
    public sealed class CourierMotion : MonoBehaviour
    {
        [System.Serializable]
        private class Side
        {
            public Transform thigh, shin, boot;
            public Transform shoulder, elbow;
            [System.NonSerialized] public float reach;
        }

        [SerializeField] private PrototypeSession session;
        private SimulatedPlayer bound;
        [SerializeField] private Transform hips, chest, head, scarf, tip;
        [SerializeField] private Side left, right;
        [SerializeField] private float stridesPerSecond = 2.65f;
        [SerializeField] private float bounce = 0.052f;

        private float phase, run, flight, landing, speed;
        private bool wasAirborne;

        private void LateUpdate()
        {
            SimulatedPlayer player = bound ?? (session ? session.Player : null);
            if (player == null) return;
            Pose(player.Current, Time.deltaTime, Time.time);
        }

        /// <summary>Lag spike only: follows one of several players instead of the session's own.</summary>
        public void Bind(SimulatedPlayer player) => bound = player;

        private void Pose(PlayerState state, float dt, float time)
        {
            float blend = 1f - Mathf.Exp(-16f * dt);
            float forward = Vector3.ProjectOnPlane(state.Velocity, Vector3.up).magnitude;
            float pace = Mathf.Clamp01(forward / 10f);
            run = Mathf.Lerp(run, state.Grounded ? pace : 0f, blend);
            flight = Mathf.Lerp(flight, state.Grounded ? 0f : 1f, blend);
            speed = Mathf.Lerp(speed, Mathf.Clamp01(state.Velocity.magnitude / 24f), blend);
            phase += Mathf.PI * 2f * stridesPerSecond * dt * Mathf.Sqrt(run);
            float swing = Mathf.Sin(phase);
            float breath = Mathf.Sin(time * 2.9f) * (1f - run);
            landing = Mathf.MoveTowards(landing, 0, dt * 5f);
            if (wasAirborne && state.Grounded) landing = 1;
            wasAirborne = !state.Grounded;

            float drop = run * (0.035f + bounce * swing * swing) + landing * 0.105f;
            hips.localPosition = new Vector3(0.018f * swing * run, 0.948f - drop + 0.004f * breath, 0);
            chest.localRotation = Quaternion.Euler(3 + run * 14 + landing * 12 + breath, -swing * run * 13, 2 * run * swing);
            head.localRotation = Quaternion.Euler(-2 - run * 12 - 17 * speed * flight, swing * run * 9, -run * swing);
            scarf.localRotation = Quaternion.Euler(8 + speed * 68 + 5 * Mathf.Sin(time * 7), 0, -9 + 6 * swing);
            tip.localRotation = Quaternion.Euler(14 * Mathf.Sin(time * 10 - 1) - 5, 0, 8 * Mathf.Sin(time * 6));

            AnimateSide(left, -1, state.Left, swing, blend);
            AnimateSide(right, 1, state.Right, -swing, blend);
        }

        private void AnimateSide(Side side, int sign, GrappleLine line, float swing, float blend)
        {
            // Lift the trailing heel on the forward half of the cycle. Solve the knee
            // from the hip-to-ankle distance so the planted leg stays near the ground.
            float recovery = Mathf.Max(0, -sign * Mathf.Cos(phase)) * run;
            float stride = 0.43f * run * swing;
            float down = hips.localPosition.y - 0.095f - recovery * 0.38f;
            float length = Mathf.Min(0.865f, Mathf.Sqrt(stride * stride + down * down));
            float bend = Mathf.Acos(Mathf.Clamp(length / 0.865f, 0, 1)) * Mathf.Rad2Deg;
            float thigh = -Mathf.Atan2(stride, down) * Mathf.Rad2Deg - bend;
            float knee = 2 * bend;
            thigh = Mathf.Lerp(thigh, sign < 0 ? -50 : 12, flight);
            knee = Mathf.Lerp(knee, sign < 0 ? 72 : 48, flight);
            side.thigh.localRotation = Quaternion.Euler(thigh, 0, sign * (2 + 6 * flight));
            side.shin.localRotation = Quaternion.Euler(knee, 0, 0);
            float toe = 46 * recovery + 35 * flight;
            side.boot.localRotation = Quaternion.Euler(toe - thigh - knee, sign * 6, 0);

            float arm = 9 + run * (18 + swing * 52) + landing * 14;
            var rest = Quaternion.Euler(arm + flight * 27, 0, sign * (9 + flight * 40));
            side.reach = Mathf.Lerp(side.reach, line.Attached ? 1 : 0, blend);
            if (line.Attached)
            {
                Vector3 direction = chest.InverseTransformDirection(line.Anchor - side.shoulder.position).normalized;
                // Keep each arm on its own side even when swinging past the anchor.
                direction.x = sign * Mathf.Max(sign * direction.x, 0.08f);
                var aim = Quaternion.FromToRotation(Vector3.down, direction.normalized);
                rest = Quaternion.Slerp(rest, aim, side.reach);
            }
            side.shoulder.localRotation = Quaternion.Slerp(side.shoulder.localRotation, rest, blend);
            float flex = Mathf.Lerp(16 + run * 65 + flight * 14, 6, side.reach);
            side.elbow.localRotation = Quaternion.Euler(-flex, 0, 0);
        }
    }
}
