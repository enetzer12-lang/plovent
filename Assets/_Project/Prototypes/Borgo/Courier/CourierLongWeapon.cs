using Game.Core;
using UnityEngine;

namespace Game.Sandbox.Borgo
{
    /// <summary>A lance or a maul: carried across the back, and used with both hands.</summary>
    internal sealed class CourierLongWeapon : ICourierWeapon
    {
        private readonly bool thrusts;
        private readonly Mesh mesh;
        private readonly Transform hips, weapon;
        private readonly TrailRenderer trail;
        private readonly Vector3 stowedPlace;
        private readonly Quaternion stowedTurn;
        private StrikePose pose;
        private Vector3 leftHand;

        public CourierLongWeapon(MeleeWeapon kind, Transform hips, Transform chest, Material material)
        {
            this.hips = hips;
            thrusts = kind == MeleeWeapon.Lance;
            var meshes = new BladeMeshes();
            mesh = thrusts ? meshes.Lance() : meshes.Maul();
            weapon = CourierWeapon.Part(CourierWeapon.Long, chest, mesh, material);
            trail = CourierWeapon.Glint(weapon, Vector3.forward * (thrusts ? 1.38f : 0.64f), thrusts ? 0.04f : 0.12f, material);

            // Diagonally over the right shoulder, with its middle behind the chest.
            var along = new Vector3(0.5f, 0.86f, 0f);
            stowedTurn = Quaternion.LookRotation(along, Vector3.back);
            stowedPlace = new Vector3(0f, 0.1f, -0.19f) - along * (thrusts ? 0.3f : 0.2f);
            weapon.SetLocalPositionAndRotation(stowedPlace, stowedTurn);
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            if (weapon != null) Object.Destroy(weapon.gameObject);
        }

        public float Step(float remaining, CreatureTuning tuning)
        {
            pose = StrikePose.At(remaining, tuning);
            return pose.Draw * (thrusts ? Mathf.Lerp(26f, -26f, pose.Sweep) : Mathf.Lerp(20f, -14f, pose.Sweep));
        }

        /// <summary>The middle between the hands, seen from the hips.</summary>
        private Vector3 Middle => thrusts
            ? Vector3.Lerp(new Vector3(0.14f, 0.27f, 0.06f), new Vector3(0.05f, 0.38f, 0.36f), pose.Sweep)
            : Vector3.Slerp(new Vector3(0.1f, 0.68f, 0.12f), new Vector3(0f, 0.16f, 0.42f), pose.Sweep);

        private Quaternion Turn => thrusts
            ? Quaternion.Euler(-3f, Mathf.Lerp(-20f, -6f, pose.Sweep), 0f)
            : Quaternion.Euler(Mathf.Lerp(-130f, 38f, pose.Sweep), Mathf.Lerp(14f, 0f, pose.Sweep), 0f);

        // The left hand holds the weapon further up than the right one.
        public void Arm(int sign, Transform shoulder, Quaternion facing, float upperLength, float lowerLength,
            ref Quaternion upper, ref Quaternion lower)
        {
            if (pose.Reach <= 0f) return;
            Vector3 grip = Middle + Turn * Vector3.forward * (-sign * (thrusts ? 0.21f : 0.12f));
            Vector3 target = grip + Quaternion.Inverse(facing) * (hips.position - shoulder.position);
            Limb.Solve(target, new Vector3(sign, -0.65f, -0.5f), upperLength, lowerLength, -1,
                out Quaternion strikingUpper, out Quaternion strikingLower);
            upper = Quaternion.Slerp(upper, strikingUpper, pose.Reach);
            lower = Quaternion.Slerp(lower, strikingLower, pose.Reach);
        }

        public void Place(int sign, Vector3 hand, Quaternion facing)
        {
            if (sign < 0)
            {
                leftHand = hand;
                return;
            }

            // From the hands, so that they never slide off when an arm is too short for its grip.
            Transform back = weapon.parent;
            weapon.SetPositionAndRotation(
                Vector3.Lerp(back.TransformPoint(stowedPlace), (leftHand + hand) * 0.5f, pose.Draw),
                Quaternion.Slerp(back.rotation * stowedTurn, facing * Turn, pose.Draw));
            if (pose.Cutting && !trail.emitting) trail.Clear();
            trail.emitting = pose.Cutting;
        }
    }
}
