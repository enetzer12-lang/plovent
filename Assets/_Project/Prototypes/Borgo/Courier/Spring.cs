using UnityEngine;

namespace Game.Sandbox.Borgo
{
    /// <summary>A value that follows a target with weight. Stable at any frame rate.</summary>
    internal struct Spring
    {
        public float Value;
        public float Velocity;

        /// <param name="frequency">How quickly it follows, in cycles per second.</param>
        /// <param name="damping">1 arrives without overshoot; lower values swing past the target first.</param>
        public float Step(float target, float frequency, float damping, float dt)
        {
            float omega = 2f * Mathf.PI * frequency;
            float stiffness = dt * omega * omega;
            float drag = 1f + 2f * dt * damping * omega;
            float scale = 1f / (drag + dt * stiffness);
            float next = (drag * Value + dt * Velocity + dt * stiffness * target) * scale;
            Velocity = (Velocity + stiffness * (target - Value)) * scale;
            return Value = next;
        }

        public void Snap(float target) => this = new Spring { Value = target };
    }

    internal struct Spring3
    {
        public Vector3 Value;
        public Vector3 Velocity;

        public Vector3 Step(Vector3 target, float frequency, float damping, float dt)
        {
            float omega = 2f * Mathf.PI * frequency;
            float stiffness = dt * omega * omega;
            float drag = 1f + 2f * dt * damping * omega;
            float scale = 1f / (drag + dt * stiffness);
            Vector3 next = (drag * Value + dt * Velocity + dt * stiffness * target) * scale;
            Velocity = (Velocity + stiffness * (target - Value)) * scale;
            return Value = next;
        }

        public void Snap(Vector3 target) => this = new Spring3 { Value = target };
    }
}
