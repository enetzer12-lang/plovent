using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>The materials and meshes that creatures share. Kinds other than the lanternback add their own.</summary>
    public sealed class CreatureMeshes
    {
        private readonly List<Mesh> kept = new();

        public CreatureMeshes(Material hide, Material slate, Material bone, Material glow)
        {
            Hide = hide;
            Slate = slate;
            Bone = bone;
            Glow = glow;

            var trunk = new FacetMesh();
            trunk.Ball(Vector3.zero, new Vector3(1.75f, 1.85f, 3.35f), 9, 12);
            trunk.Ball(new Vector3(0f, -0.5f, 1.9f), new Vector3(1.9f, 1.3f, 1.2f));
            trunk.Ball(new Vector3(0f, -0.4f, -1.9f), new Vector3(1.9f, 1.3f, 1.2f));
            Trunk = Keep(trunk, "Trunk");

            // Overlapping slates, each one flaring over the next like a roof.
            var shell = new FacetMesh();
            for (int i = 0; i < 6; i++)
            {
                float front = 2.9f - i * 1f;
                float width = 1.75f * Mathf.Sqrt(Mathf.Max(0.1f, 1f - Mathf.Pow((front - 0.3f) / 3.6f, 2f)));
                shell.Plate(Vector3.zero, front, front - 1.35f, new Vector2(width + 0.05f, width + 0.1f),
                    new Vector2(width + 0.4f, width + 0.38f), 82f);
            }

            Shell = Keep(shell, "Shell");

            // Ribs that hold the embers.
            var cradles = new FacetMesh();
            for (int i = 0; i < CreatureShape.Embers.Length; i++)
            {
                Vector3 centre = CreatureShape.Embers[i] - CreatureShape.BodyCentre;
                Vector3 outward = i == 1 ? Vector3.up : new Vector3(0f, i == 0 ? -0.35f : 0.15f, Mathf.Sign(centre.z)).normalized;
                Vector3 across = i == 1 ? Vector3.forward : Vector3.up;
                for (int rib = 0; rib < 4; rib++)
                {
                    Vector3 side = Quaternion.AngleAxis(45f + rib * 90f, outward) * across;
                    Vector3 root = centre - outward * 0.75f + side * 0.75f;
                    Vector3 middle = centre + side * 1f;
                    cradles.Tube(root, middle, 0.17f, 0.13f, 5);
                    cradles.Tube(middle, centre + outward * 0.75f + side * 0.55f, 0.13f, 0.03f, 5);
                }
            }

            Cradles = Keep(cradles, "Cradles");

            Vector3 head = CreatureShape.Head - CreatureShape.NeckBase;
            var neck = new FacetMesh();
            neck.Loft(new[] { new Vector3(0f, -0.5f, -0.7f), new Vector3(0f, 0.5f, 0.9f), new Vector3(0f, 1.5f, 1.7f), head },
                new[] { Vector2.one * 0.95f, Vector2.one * 0.62f, Vector2.one * 0.48f, Vector2.one * 0.5f }, 9);
            neck.Loft(new[] { head + Vector3.back * 0.5f, head + Vector3.forward * 0.2f, head + new Vector3(0f, -0.25f, 1.1f), head + new Vector3(0f, -0.5f, 1.9f) },
                new[] { new Vector2(0.4f, 0.4f), new Vector2(0.68f, 0.56f), new Vector2(0.5f, 0.36f), new Vector2(0.14f, 0.12f) }, 8);
            Neck = Keep(neck, "Neck");

            // A fan of swept-back blades instead of horns or ears.
            var crest = new FacetMesh();
            for (int i = -2; i <= 2; i++)
            {
                Vector3 root = head + new Vector3(i * 0.2f, 0.3f, -0.1f);
                Vector3 tip = head + new Vector3(i * 0.62f, 1.5f - Mathf.Abs(i) * 0.25f, -1.3f);
                crest.Tube(root, tip, 0.16f, 0.02f, 4);
            }

            Crest = Keep(crest, "Crest");

            var tail = new FacetMesh();
            tail.Loft(new[] { new Vector3(0f, -0.2f, 0.6f), new Vector3(0f, -0.9f, -1.3f), new Vector3(0f, -1.3f, -2.8f), new Vector3(0f, -1.1f, -4f) },
                new[] { Vector2.one * 0.75f, Vector2.one * 0.42f, Vector2.one * 0.22f, Vector2.one * 0.04f }, 7);
            Tail = Keep(tail, "Tail");

            var upper = new FacetMesh();
            upper.Loft(new[] { Vector3.zero, Vector3.forward * 1.1f, Vector3.forward * 4.4f },
                new[] { Vector2.one * 0.6f, Vector2.one * 0.66f, Vector2.one * 0.3f }, 7);
            upper.Ball(Vector3.forward * 4.4f, Vector3.one * 0.42f, 4, 7);
            UpperLeg = Keep(upper, "Upper leg");

            var lower = new FacetMesh();
            lower.Loft(new[] { Vector3.zero, Vector3.forward * 0.8f, Vector3.forward * 4.4f },
                new[] { Vector2.one * 0.3f, Vector2.one * 0.38f, Vector2.one * 0.24f }, 6);
            LowerLeg = Keep(lower, "Lower leg");

            var foot = new FacetMesh();
            foot.Tube(Vector3.up * 0.3f, Vector3.down * 0.35f, 0.36f, 0.75f, 8);
            for (int i = -1; i <= 1; i++)
            {
                Vector3 toe = Quaternion.Euler(0f, i * 38f, 0f) * Vector3.forward;
                foot.Tube(toe * 0.4f + Vector3.down * 0.05f, toe * 1.25f + Vector3.down * 0.32f, 0.24f, 0.05f, 5);
            }

            Foot = Keep(foot, "Foot");

            var ember = new FacetMesh();
            ember.Ball(Vector3.zero, Vector3.one * CreatureShape.EmberRadius, 6, 9);
            Ember = Keep(ember, "Ember");

            var ring = new FacetMesh();
            ring.Ring(0.97f, 1f, 64);
            WarningRing = Keep(ring, "Stomp warning");

            var wave = new FacetMesh();
            wave.Ring(0.86f, 1f, 64);
            ShockWave = Keep(wave, "Shock wave");

            var bolt = new FacetMesh();
            bolt.Ball(Vector3.zero, new Vector3(0.6f, 0.6f, 1.2f), 5, 7);
            Bolt = Keep(bolt, "Bolt");

            var shard = new FacetMesh();
            shard.Loft(new[] { Vector3.back * 0.3f, Vector3.zero, Vector3.forward * 0.5f },
                new[] { Vector2.one * 0.02f, Vector2.one * 0.16f, Vector2.one * 0.01f }, 4);
            Shard = Keep(shard, "Shard");

            Kilnhorn = new KilnhornMeshes(this);
            Wickstrider = new WickstriderMeshes(this);
            Gloamdrift = new GloamdriftMeshes(this);
        }

        public Material Hide { get; }
        public Material Slate { get; }
        public Material Bone { get; }
        public Material Glow { get; }

        public Mesh Trunk { get; }
        public Mesh Shell { get; }
        public Mesh Cradles { get; }
        public Mesh Neck { get; }
        public Mesh Crest { get; }
        public Mesh Tail { get; }
        public Mesh UpperLeg { get; }
        public Mesh LowerLeg { get; }
        public Mesh Foot { get; }
        public Mesh Ember { get; }
        public Mesh WarningRing { get; }
        public Mesh ShockWave { get; }
        public Mesh Bolt { get; }
        public Mesh Shard { get; }

        public KilnhornMeshes Kilnhorn { get; }
        public WickstriderMeshes Wickstrider { get; }
        public GloamdriftMeshes Gloamdrift { get; }

        public void Destroy()
        {
            foreach (Mesh mesh in kept)
            {
                Object.Destroy(mesh);
            }
        }

        /// <summary>Finishes a mesh, and destroys it together with all others.</summary>
        internal Mesh Keep(FacetMesh shape, string name)
        {
            Mesh mesh = shape.Finish(name);
            kept.Add(mesh);
            return mesh;
        }
    }
}
