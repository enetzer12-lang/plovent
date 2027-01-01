using UnityEngine;

namespace Game.Sandbox.Borgo
{
    /// <summary>
    /// The path of a foot while walking or running. The length of a stride comes from the real speed, so a
    /// foot on the ground moves back exactly as fast as the body moves forward and never slides.
    /// </summary>
    internal readonly struct Stride
    {
        /// <summary>Longest way the body can travel over a planted foot before the leg is too short.</summary>
        private const float MaxContact = 0.84f;

        /// <summary>Full strides, left and right, per second.</summary>
        public readonly float Frequency;

        /// <summary>Part of the stride in which one foot is on the ground. Below 0.5 both feet leave it: a run.</summary>
        public readonly float GroundTime;

        /// <summary>Distance the body travels over one planted foot.</summary>
        public readonly float Contact;

        private readonly float sprint;

        /// <param name="effort">0 for a stroll, 1 for a sprint: how high the feet and knees come up.</param>
        public Stride(float speed, float effort)
        {
            Frequency = 0.85f + 0.125f * speed;
            float length = speed / Frequency;
            GroundTime = Mathf.Min(0.62f, MaxContact / Mathf.Max(length, 0.01f));
            Contact = length * GroundTime;
            sprint = effort;
        }

        /// <param name="phase">0 to 1. The foot lands at 0.</param>
        /// <param name="along">Position of the ball of the foot in the direction of travel, from below the hip.</param>
        /// <param name="lift">Height of the foot above its place on the ground.</param>
        /// <param name="pitch">Degrees the toes point down. The foot turns around its ball, so the heel rises.</param>
        public void Foot(float phase, out float along, out float lift, out float pitch)
        {
            float pushOff = Mathf.Lerp(28f, 48f, sprint);
            const float lead = 0.06f;
            if (phase < GroundTime)
            {
                float ground = phase / GroundTime;
                along = lead + Contact * (0.5f - ground);
                lift = 0f;
                pitch = pushOff * Mathf.SmoothStep(0f, 1f, (ground - 0.35f) / 0.65f);
                return;
            }

            float t = (phase - GroundTime) / (1f - GroundTime);

            // Leave and meet the ground moving backwards, so the foot does not stop or kick at either end.
            float back = Mathf.Min((1f - GroundTime) / GroundTime, 1.35f) * Contact;
            float t2 = t * t;
            float t3 = t2 * t;
            along = lead + Contact * (0.5f - (2f * t3 - 3f * t2 + 1f)) - back * (2f * t3 - 3f * t2 + t);
            lift = Mathf.Lerp(0.07f, 0.44f, sprint) * 5.38f * t * (1f - t) * Mathf.Sqrt(1f - t);
            float trail = Mathf.Lerp(38f, 78f, sprint);
            pitch = t < 0.25f
                ? Mathf.Lerp(pushOff, trail, Mathf.SmoothStep(0f, 1f, t / 0.25f))
                : t < 0.85f
                    ? Mathf.Lerp(trail, -10f, Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.6f))
                    : Mathf.Lerp(-10f, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.85f) / 0.15f));
        }
    }
}
