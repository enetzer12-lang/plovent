using UnityEngine;

namespace Game.Core
{
    public struct SurfaceHit
    {
        public Vector3 Point;
        public Vector3 Normal;
        public float Distance;
    }

    /// <summary>What movement needs to know about the world. Tests replace it with simple shapes.</summary>
    public interface IWorldQuery
    {
        /// <summary>Moves a player-sized capsule, given by its feet position, and reports the first hit.</summary>
        bool SweepBody(Vector3 feet, Vector3 direction, float distance, out SurfaceHit hit);

        /// <summary>
        /// Returns a feet position with a small gap to every surface. Sweeps ignore anything they
        /// start inside, so without this a tiny overlap would let the player pass through a wall.
        /// </summary>
        Vector3 PushOut(Vector3 feet);

        bool Raycast(Vector3 origin, Vector3 direction, float distance, out SurfaceHit hit);

        bool SphereCast(Vector3 origin, float radius, Vector3 direction, float distance, out SurfaceHit hit);
    }
}
