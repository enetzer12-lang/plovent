using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>Answers movement queries from the colliders of one physics scene. Triggers are ignored.</summary>
    public sealed class PhysicsWorldQuery : IWorldQuery
    {
        private const int MaxPushes = 4;

        private static readonly Collider[] Overlaps = new Collider[16];

        private readonly PhysicsScene scene;
        private readonly int layers;
        private readonly CapsuleCollider body;
        private readonly float radius;
        private readonly Vector3 lowerCentre;
        private readonly Vector3 upperCentre;

        /// <param name="body">Measures overlaps. It is set up here, never moves and blocks nothing.</param>
        public PhysicsWorldQuery(PhysicsScene scene, MovementTuning tuning, CapsuleCollider body,
            int layers = Physics.DefaultRaycastLayers)
        {
            this.scene = scene;
            this.body = body;
            this.layers = layers;
            radius = tuning.Radius;
            lowerCentre = Vector3.up * tuning.Radius;
            upperCentre = Vector3.up * (tuning.Height - tuning.Radius);

            // Slightly larger than the real body, so pushing it out leaves half a skin of space.
            body.isTrigger = true;
            body.radius = tuning.Radius + PlayerMotor.Skin * 0.5f;
            body.height = tuning.Height + PlayerMotor.Skin;
            body.center = Vector3.up * (tuning.Height * 0.5f);
        }

        public Vector3 PushOut(Vector3 feet)
        {
            for (int i = 0; i < MaxPushes; i++)
            {
                int count = scene.OverlapCapsule(feet + lowerCentre, feet + upperCentre, body.radius, Overlaps, layers,
                    QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int j = 0; j < count; j++)
                {
                    Transform other = Overlaps[j].transform;
                    if (Physics.ComputePenetration(body, feet, Quaternion.identity, Overlaps[j], other.position,
                        other.rotation, out Vector3 direction, out float depth))
                    {
                        feet += direction * depth;
                        moved = true;
                    }
                }

                if (!moved)
                {
                    break;
                }
            }

            return feet;
        }

        public bool SweepBody(Vector3 feet, Vector3 direction, float distance, out SurfaceHit hit)
        {
            bool found = scene.CapsuleCast(feet + lowerCentre, feet + upperCentre, radius, direction, out RaycastHit raw,
                distance, layers, QueryTriggerInteraction.Ignore);
            hit = Convert(raw);
            return found;
        }

        public bool Raycast(Vector3 origin, Vector3 direction, float distance, out SurfaceHit hit)
        {
            bool found = scene.Raycast(origin, direction, out RaycastHit raw, distance, layers, QueryTriggerInteraction.Ignore);
            hit = Convert(raw);
            return found;
        }

        public bool SphereCast(Vector3 origin, float castRadius, Vector3 direction, float distance, out SurfaceHit hit)
        {
            bool found = scene.SphereCast(origin, castRadius, direction, out RaycastHit raw, distance, layers,
                QueryTriggerInteraction.Ignore);
            hit = Convert(raw);
            return found;
        }

        private static SurfaceHit Convert(in RaycastHit raw)
        {
            return new SurfaceHit { Point = raw.point, Normal = raw.normal, Distance = raw.distance };
        }
    }
}
