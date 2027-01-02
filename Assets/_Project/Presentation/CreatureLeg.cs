using UnityEngine;

namespace Game.Presentation
{
    /// <summary>One leg with a knee. It is drawn from the distance walked, so its foot never slides.</summary>
    internal sealed class CreatureLeg
    {
        /// <summary>Length of both meshes, and of both halves of a lanternback's leg.</summary>
        public const float MeshLength = 4.4f;

        private const float StancePart = 0.7f;
        private const float StepHeight = 1.3f;

        private readonly Transform root;
        private readonly Transform trunk;
        private readonly Vector3 hip;
        private readonly float offset;
        private readonly float strideLength;
        private readonly float size;
        private readonly Transform upper;
        private readonly Transform lower;
        private readonly Transform foot;

        /// <param name="hip">From the trunk.</param>
        /// <param name="offset">Part of a stride that this leg is ahead.</param>
        /// <param name="size">1 is the leg of a lanternback.</param>
        public CreatureLeg(Transform root, Transform trunk, CreatureMeshes meshes, Vector3 hip, float offset, float strideLength,
            float size = 1f, float thickness = 1f)
        {
            this.root = root;
            this.trunk = trunk;
            this.hip = hip;
            this.offset = offset;
            this.strideLength = strideLength;
            this.size = size;
            upper = CreatureView.Part("Thigh", root, meshes.UpperLeg, meshes.Hide, Vector3.zero);
            lower = CreatureView.Part("Shin", root, meshes.LowerLeg, meshes.Slate, Vector3.zero);
            foot = CreatureView.Part("Foot", root, meshes.Foot, meshes.Bone, Vector3.zero);
            upper.localScale = lower.localScale = new Vector3(thickness, thickness, size);
            foot.localScale = Vector3.one * thickness;
        }

        public bool IsFront => hip.z > 0f;

        /// <param name="moving">0 while it stands, 1 while it walks.</param>
        /// <param name="lift">Takes the foot off the ground.</param>
        public void Pose(float stride, float moving, Vector3 lift)
        {
            float phase = Mathf.Repeat(stride / strideLength + offset, 1f);
            float reach = StancePart * strideLength * 0.5f;
            bool planted = phase < StancePart;
            float swing = planted ? 0f : (phase - StancePart) / (1f - StancePart);

            // A planted foot moves backwards exactly as fast as the body moves forwards.
            float along = planted ? Mathf.Lerp(reach, -reach, phase / StancePart) : Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, swing));
            float raised = Mathf.Sin(swing * Mathf.PI) * StepHeight * size * moving;
            Vector3 place = new Vector3(hip.x * 1.25f, 0.35f + raised, hip.z + along * Mathf.Lerp(0.35f, 1f, moving)) + lift;
            Vector3 from = root.InverseTransformPoint(trunk.TransformPoint(hip));
            if (from.y < 0.5f)
            {
                // Sinking away after death takes the feet along.
                place.y += from.y - 0.5f;
            }

            float half = MeshLength * size;
            Vector3 way = place - from;
            float length = Mathf.Clamp(way.magnitude, 0.5f * size, 2f * half - 0.05f * size);
            Vector3 direction = way.normalized;
            place = from + direction * length;
            float bend = Mathf.Sqrt(Mathf.Max(0f, half * half - length * length * 0.25f));
            Vector3 outward = new(Mathf.Sign(hip.x) * 0.35f, 0.3f, IsFront ? 1f : -1f);
            Vector3 knee = from + direction * (length * 0.5f) + Vector3.ProjectOnPlane(outward, direction).normalized * bend;
            CreatureView.Point(upper, from, knee);
            CreatureView.Point(lower, knee, place);
            foot.localPosition = place;
        }
    }
}
