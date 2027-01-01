using Game.Core;
using UnityEngine;

namespace Game.Sandbox.Borgo
{
    /// <summary>One pair per courier. Follows the combat clock, including pauses and early cancellation.</summary>
    internal sealed class CourierBlades
    {
        private const float Grip = 0.075f;
        private readonly Mesh hilt, steel, sheath;
        private readonly Transform belt;
        private readonly Sword left, right;
        private float draw, reach, sweep;
        private bool cutting;

        public CourierBlades(Transform hips, Material material)
        {
            // A new player view may be cloned from one already wearing a pair.
            const string name = "Twin blades";
            Transform inherited = hips.Find(name);
            if (inherited != null)
            {
                inherited.gameObject.SetActive(false);
                Object.Destroy(inherited.gameObject);
            }
            belt = new GameObject(name).transform;
            belt.SetParent(hips, false);
            var meshes = new BladeMeshes();
            hilt = meshes.Hilt();
            steel = meshes.Steel();
            sheath = meshes.Sheath();
            left = new Sword(this, material, -1);
            right = new Sword(this, material, 1);
        }

        public void Dispose()
        {
            Object.Destroy(hilt);
            Object.Destroy(steel);
            Object.Destroy(sheath);
            if (belt != null) Object.Destroy(belt.gameObject);
        }

        public float Step(float remaining, CreatureTuning tuning)
        {
            if (remaining <= 0)
            {
                reach = draw = 0;
                cutting = false;
                return 0;
            }
            float elapsed = tuning.StrikeTime - remaining;
            float active = elapsed / tuning.StrikeActiveTime;
            float recovery = Mathf.InverseLerp(tuning.StrikeTime - tuning.StrikeActiveTime, 0, remaining);
            reach = Ease(active / 0.17f) * Ease((1f - recovery) / 0.27f);
            draw = Ease((active - 0.11f) / 0.34f) * Ease((0.76f - recovery) / 0.62f);
            sweep = Ease((active - 0.35f) / 0.65f);
            cutting = active >= 0.45f && active < 1f;
            return draw * Mathf.Lerp(-24f, 29f, sweep);
        }

        private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);

        // Work in body space, alongside the existing two-bone arm solver. The right cut passes
        // above the left, so the wrists separate as the steel crosses in front of the chest.
        public void Arm(int sign, Transform shoulder, Quaternion facing, float upperLength, float lowerLength,
            ref Quaternion upper, ref Quaternion lower)
        {
            if (reach <= 0f) return;
            Sword sword = sign < 0 ? left : right;
            Vector3 atHip = Quaternion.Inverse(facing) * (sword.Socket - shoulder.position);
            float yaw = sign * Mathf.Lerp(67f, -47f, sweep);
            Vector3 outwards = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 extended = outwards * 0.49f + Vector3.up * (sign * 0.145f - 0.065f);
            Vector3 target = Vector3.Slerp(atHip, extended, draw);
            Limb.Solve(target, new Vector3(sign, -0.65f, -0.7f), upperLength, lowerLength, -1,
                out Quaternion strikingUpper, out Quaternion strikingLower);
            upper = Quaternion.Slerp(upper, strikingUpper, reach);
            lower = Quaternion.Slerp(lower, strikingLower, reach);
        }

        public void Place(int sign, Vector3 hand, Quaternion facing)
        {
            Sword sword = sign < 0 ? left : right;
            if (draw <= 0)
            {
                sword.Stow();
                return;
            }
            float yaw = sign * Mathf.Lerp(104f, -70f, sweep);
            float pitch = Mathf.Lerp(-29f, 16f, sweep) - sign * 9f;
            Quaternion cut = facing * Quaternion.Euler(pitch, yaw, sign * 35f);
            sword.Place(hand, cut, draw, cutting);
        }

        private sealed class Sword
        {
            private readonly Transform socket, guard, blade;
            private readonly TrailRenderer trail;
            public Vector3 Socket => socket.position - socket.forward * Grip;

            public Sword(CourierBlades pair, Material material, int sign)
            {
                string side = sign < 0 ? "Left " : "Right ";
                socket = Part(side + "sheath", pair.belt, pair.sheath, material);
                socket.localPosition = new Vector3(sign * 0.212f, 0.045f, 0.01f);
                socket.localRotation = Quaternion.LookRotation(new Vector3(sign * 0.18f, -0.75f, -1f), Vector3.up);
                guard = Part(side + "hilt", pair.belt, pair.hilt, material);
                blade = Part("Blade", guard, pair.steel, material);
                trail = new GameObject("Edge glint").AddComponent<TrailRenderer>();
                trail.transform.SetParent(blade, false);
                trail.transform.localPosition = new Vector3(0, 0.022f, 0.59f);
                trail.sharedMaterial = material;
                trail.generateLightingData = true;
                trail.startColor = new Color(0.84f, 0.94f, 1f);
                trail.endColor = new Color(0.4f, 0.52f, 0.6f);
                trail.startWidth = 0.029f;
                trail.endWidth = 0f;
                trail.time = 0.06f;
                trail.minVertexDistance = 0.025f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.emitting = false;
                Stow();
            }

            private static Transform Part(string name, Transform parent, Mesh mesh, Material material)
            {
                var part = new GameObject(name);
                part.transform.SetParent(parent, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = material;
                return part.transform;
            }

            public void Stow()
            {
                if (!blade.gameObject.activeSelf) return;
                trail.emitting = false;
                trail.Clear();
                blade.gameObject.SetActive(false);
                guard.SetLocalPositionAndRotation(socket.localPosition, socket.localRotation);
            }

            public void Place(Vector3 hand, Quaternion cut, float draw, bool cutting)
            {
                Quaternion turn = Quaternion.Slerp(socket.rotation, cut, draw);
                Vector3 centre = Vector3.Lerp(Socket, hand, Mathf.Min(draw * 3f, 1f));
                guard.SetPositionAndRotation(centre + turn * (Vector3.forward * Grip), turn);
                if (!blade.gameObject.activeSelf) blade.gameObject.SetActive(true);
                blade.localScale = new Vector3(1, 1, draw);
                if (cutting && !trail.emitting) trail.Clear();
                trail.emitting = cutting;
            }
        }
    }
}
