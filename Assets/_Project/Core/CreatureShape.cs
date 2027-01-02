using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// The measurements of a lanternback, in metres from the ground below its middle; z is forward. Players
    /// pass between the legs, which have no collider. <see cref="CreatureBody"/> has the bodies of every kind.
    /// </summary>
    public static class CreatureShape
    {
        public const float BodyHeight = 7.5f;
        public const float BodyRadius = 1.9f;

        /// <summary>From the middle to the front or back end, including the round cap.</summary>
        public const float BodyHalfLength = 3.4f;

        public const float NeckRadius = 0.55f;
        public const float EmberRadius = 0.75f;

        // What each weak point powers: bolts, the pulse and the snap to the back.
        public const int ThroatEmber = 0;
        public const int BackEmber = 1;
        public const int TailEmber = 2;

        public static readonly Vector3 BodyCentre = new(0f, BodyHeight, 0f);
        public static readonly Vector3 NeckBase = new(0f, 8.3f, 2.6f);
        public static readonly Vector3 Head = new(0f, 10.6f, 5.2f);

        /// <summary>The weak points: below the throat, on the back and above the tail.</summary>
        public static readonly Vector3[] Embers =
        {
            new(0f, 6.5f, 3.65f),
            new(0f, 9.85f, -0.5f),
            new(0f, 7.9f, -3.8f),
        };

        /// <summary>Distance from a point to the surface of a lanternback. Negative is inside.</summary>
        public static float DistanceToSurface(Vector3 local) => CreatureBody.Of(CreatureKind.Lanternback).DistanceToSurface(local);

        public static float DistanceToSegment(Vector3 point, Vector3 from, Vector3 to)
        {
            Vector3 along = to - from;
            float length = along.sqrMagnitude;
            float part = length > 0f ? Mathf.Clamp01(Vector3.Dot(point - from, along) / length) : 0f;
            return Vector3.Distance(point, from + along * part);
        }
    }
}
