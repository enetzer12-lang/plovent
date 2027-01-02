using System;
using Game.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Sandbox.Borgo
{
    /// <summary>The weapon a courier strikes with. Call the methods in this order, once per frame.</summary>
    internal interface ICourierWeapon : IDisposable
    {
        /// <param name="remaining">Time left in the strike, in seconds.</param>
        /// <returns>How far the chest turns with the strike, in degrees.</returns>
        float Step(float remaining, CreatureTuning tuning);

        /// <summary>Bends an arm in body space. The left side comes first.</summary>
        /// <param name="sign">-1 for the left side and 1 for the right.</param>
        void Arm(int sign, Transform shoulder, Quaternion facing, float upperLength, float lowerLength,
            ref Quaternion upper, ref Quaternion lower);

        /// <summary>Puts the weapon into a hand, after its arm has been posed.</summary>
        void Place(int sign, Vector3 hand, Quaternion facing);
    }

    /// <summary>How far a strike has come, from 0 to 1. Slower weapons stretch the way back, not the hit.</summary>
    internal struct StrikePose
    {
        /// <summary>How much the weapon decides where the hands are.</summary>
        public float Reach;

        /// <summary>From stowed to ready.</summary>
        public float Draw;
        public float Sweep;
        public bool Cutting;

        public static StrikePose At(float remaining, CreatureTuning tuning)
        {
            if (remaining <= 0)
            {
                return default;
            }

            float active = (tuning.StrikeTime - remaining) / tuning.StrikeActiveTime;
            float recovery = Mathf.InverseLerp(tuning.StrikeTime - tuning.StrikeActiveTime, 0, remaining);
            return new StrikePose
            {
                Reach = Ease(active / 0.17f) * Ease((1f - recovery) / 0.27f),
                Draw = Ease((active - 0.11f) / 0.34f) * Ease((0.76f - recovery) / 0.62f),
                Sweep = Ease((active - 0.35f) / 0.65f),
                Cutting = active >= 0.45f && active < 1f,
            };
        }

        private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);
    }

    internal static class CourierWeapon
    {
        public const string Blades = "Twin blades", Long = "Long weapon";

        public static ICourierWeapon Create(MeleeWeapon kind, Transform hips, Transform chest, Material material)
        {
            // A new player view may be cloned from one that already carries a weapon.
            foreach (Transform inherited in new[] { hips.Find(Blades), chest.Find(Long) })
            {
                if (inherited != null)
                {
                    inherited.gameObject.SetActive(false);
                    inherited.name = "Old weapon";
                    Object.Destroy(inherited.gameObject);
                }
            }

            return kind == MeleeWeapon.TwinBlades
                ? new CourierBlades(hips, material)
                : new CourierLongWeapon(kind, hips, chest, material);
        }

        public static Transform Part(string name, Transform parent, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        /// <summary>The short trail behind an edge.</summary>
        public static TrailRenderer Glint(Transform parent, Vector3 place, float width, Material material)
        {
            var trail = new GameObject("Edge glint").AddComponent<TrailRenderer>();
            trail.transform.SetParent(parent, false);
            trail.transform.localPosition = place;
            trail.sharedMaterial = material;
            trail.generateLightingData = true;
            trail.startColor = new Color(0.84f, 0.94f, 1f);
            trail.endColor = new Color(0.4f, 0.52f, 0.6f);
            trail.startWidth = width;
            trail.endWidth = 0f;
            trail.time = 0.06f;
            trail.minVertexDistance = 0.025f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.emitting = false;
            return trail;
        }
    }
}
