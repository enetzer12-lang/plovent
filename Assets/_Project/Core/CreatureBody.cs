using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// The body of one kind of creature, in metres from the ground below its middle; z is forward. Colliders,
    /// combat and visuals all use these numbers. Legs, arms and tethers have no collider.
    /// </summary>
    public sealed class CreatureBody
    {
        // The Kilnhorn has a single weak point, and the Wickstrider has two knees and a crown.
        public const int Core = 0;
        public const int LeftKnee = 0;
        public const int RightKnee = 1;
        public const int Crown = 2;

        /// <summary>A solid part: a capsule around a line.</summary>
        public readonly struct Limb
        {
            public Limb(Vector3 from, Vector3 to, float radius)
            {
                From = from;
                To = to;
                Radius = radius;
            }

            public Vector3 From { get; }
            public Vector3 To { get; }
            public float Radius { get; }
        }

        private static readonly CreatureBody Lanternback = new(
            CreatureShape.BodyCentre, CreatureShape.Head, CreatureShape.Head.y, CreatureShape.BodyHalfLength, CreatureShape.Embers,
            new Limb(CreatureShape.BodyCentre + Vector3.back * (CreatureShape.BodyHalfLength - CreatureShape.BodyRadius),
                CreatureShape.BodyCentre + Vector3.forward * (CreatureShape.BodyHalfLength - CreatureShape.BodyRadius), CreatureShape.BodyRadius),
            new Limb(CreatureShape.NeckBase, CreatureShape.Head, CreatureShape.NeckRadius));

        private static readonly CreatureBody Kilnhorn = new(
            new Vector3(0f, 3.2f, 0f), new Vector3(0f, 2.6f, 4.4f), 6f, 3.6f,
            new[] { new Vector3(0f, 5.45f, -0.6f) },
            new Limb(new Vector3(0f, 3.2f, -1.6f), new Vector3(0f, 3.2f, 1.6f), 2f),
            new Limb(new Vector3(0f, 2.7f, 2.6f), new Vector3(0f, 2.4f, 4.2f), 1f));

        private static readonly CreatureBody Wickstrider = new(
            new Vector3(0f, 17.5f, 0f), new Vector3(0f, 19.4f, 1.2f), 21f, 2.2f,
            new[] { new Vector3(-1.8f, 8.5f, 0.8f), new Vector3(1.8f, 8.5f, 0.8f), new Vector3(0f, 19.4f, 1.25f) },
            new Limb(new Vector3(0f, 16f, 0f), new Vector3(0f, 19.6f, 0f), 1.1f));

        private static readonly CreatureBody Gloamdrift = new(
            new Vector3(0f, 16.5f, 0f), new Vector3(0f, 16.5f, 0f), 19f, 2.8f,
            new[] { new Vector3(-2.3f, 11.6f, 1.3f), new Vector3(2.3f, 11.6f, 1.3f), new Vector3(0f, 10.6f, -2.5f) },
            new Limb(new Vector3(0f, 16.5f, -0.6f), new Vector3(0f, 16.5f, 0.6f), 2.2f));

        private static readonly CreatureBody[] Bodies = { Lanternback, Kilnhorn, Wickstrider, Gloamdrift };

        private readonly Limb[] limbs;
        private readonly Vector3[] embers;

        private CreatureBody(Vector3 centre, Vector3 muzzle, float top, float reach, Vector3[] embers, params Limb[] limbs)
        {
            Centre = centre;
            Muzzle = muzzle;
            Top = top;
            Reach = reach;
            this.embers = embers;
            this.limbs = limbs;
        }

        public Vector3 Centre { get; }

        /// <summary>Where bolts come from.</summary>
        public Vector3 Muzzle { get; }

        /// <summary>Height of the highest part.</summary>
        public float Top { get; }

        /// <summary>From the centre to the furthest part of the trunk.</summary>
        public float Reach { get; }

        /// <summary>The weak points, at most three.</summary>
        public IReadOnlyList<Vector3> Embers => embers;
        public IReadOnlyList<Limb> Limbs => limbs;

        public static CreatureBody Of(CreatureKind kind) => Bodies[(int)kind];

        /// <summary>Distance from a point to the surface that lines can hold on to. Negative is inside.</summary>
        public float DistanceToSurface(Vector3 local)
        {
            float nearest = float.PositiveInfinity;
            foreach (Limb limb in limbs)
            {
                nearest = Mathf.Min(nearest, CreatureShape.DistanceToSegment(local, limb.From, limb.To) - limb.Radius);
            }

            return nearest;
        }
    }
}
