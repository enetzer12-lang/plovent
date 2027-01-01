using UnityEngine;

namespace Game.Sandbox.Borgo
{
    /// <summary>Bends a two-bone arm or leg so that its end reaches a point. Bones hang down their local -Y.</summary>
    internal static class Limb
    {
        /// <param name="toTarget">From the shoulder or hip to where the wrist or ankle should be.</param>
        /// <param name="bendTowards">Where the knee or elbow points.</param>
        /// <param name="front">1 if that joint is on the bone's front (knee), -1 if on its back (elbow).</param>
        public static void Solve(Vector3 toTarget, Vector3 bendTowards, float upperLength, float lowerLength, int front,
            out Quaternion upper, out Quaternion lower)
        {
            float reach = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.02f,
                (upperLength + lowerLength) * 0.9995f);
            Vector3 along = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : Vector3.down;
            Vector3 aside = Vector3.ProjectOnPlane(bendTowards, along).normalized;
            float cos = (upperLength * upperLength + reach * reach - lowerLength * lowerLength) / (2f * upperLength * reach);
            cos = Mathf.Clamp(cos, -1f, 1f);
            Vector3 joint = (along * cos + aside * Mathf.Sqrt(1f - cos * cos)) * upperLength;
            upper = Hang(joint, aside * front);
            lower = Hang(along * reach - joint, aside * front);
        }

        /// <summary>Rotation of a bone that hangs along a direction, with its front as close as possible to another.</summary>
        public static Quaternion Hang(Vector3 along, Vector3 front)
        {
            Vector3 up = -along.normalized;
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(front, up), up);
        }
    }
}
