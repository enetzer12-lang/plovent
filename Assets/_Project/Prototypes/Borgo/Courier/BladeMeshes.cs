using System.Collections.Generic;
using UnityEngine;

namespace Game.Sandbox.Borgo
{
    /// <summary>Flat facets in the courier's vertex colours. The mouth of the sheath is at zero, tip along +Z.</summary>
    internal sealed class BladeMeshes
    {
        private static readonly Color Brass = new(0.86f, 0.45f, 0.105f);
        private static readonly Color Leather = new(0.155f, 0.047f, 0.021f);
        private static readonly Color Binding = new(0.059f, 0.018f, 0.011f);
        private static readonly Color Steel1 = new(0.85f, 0.92f, 1f);
        private static readonly Color Steel2 = new(0.35f, 0.4f, 0.44f);
        private readonly List<Vector3> vertices = new();
        private readonly List<Color> colours = new();
        private readonly List<int> triangles = new();

        public Mesh Steel()
        {
            // The ridge, recessed fuller and bright cutting bevel taper together at the curved point.
            float[] heights = { -1, -0.35f, 0.2f, 0.3f, 0.54f, 0.65f, 1 };
            float[] widths = { 0, 0.005f, 0.006f, 0.003f, 0.003f, 0.006f, 0.002f };
            Color[] bands = { Color.white, new(0.49f, 0.6f, 0.69f), Color.white, new(0.095f, 0.14f, 0.18f),
                new(0.35f, 0.4f, 0.44f), new(0.85f, 0.92f, 1f) };
            float[] distance = { 0, 0.34f, 0.48f, 0.56f, 0.60f, 0.62f };
            float[] curve = { 0, 0, 0.003f, 0.011f, 0.022f, 0.032f };
            float[] scale = { 1, 0.94f, 0.83f, 0.58f, 0.27f, 0.01f };
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 Point(int i, int j) => new(side * widths[j] * scale[i],
                    curve[i] + heights[j] * 0.021f * scale[i], distance[i]);

                for (int i = 0; i + 1 < distance.Length; i++)
                {
                    for (int j = 0; j < bands.Length; j++)
                        Quad(Point(i, j), Point(i, j + 1), Point(i + 1, j + 1), Point(i + 1, j), bands[j]);
                }
            }
            return Finish("Honed steel");
        }

        public Mesh Hilt()
        {
            Band(Leather, -0.135f, -0.01f, 0.017f, 0.021f);
            for (int i = 0; i < 6; i++)
            {
                float z = -0.124f + 0.019f * i;
                Band(Binding, z, z + 0.004f, 0.018f, 0.022f, slant: 0.009f);
            }
            Taper(Brass, new(0, 0, -0.16f), new(0, 0, -0.14f), Vector2.zero, new(0.023f, 0.027f));
            Band(Brass, -0.14f, -0.124f, 0.023f, 0.027f);
            // Turn the section through a right angle to form the swept guard.
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 waist = new(0, sign * 0.041f, -0.012f);
                Vector3 end = new(0, sign * 0.066f, -0.014f);
                Taper(Brass, new(0, 0, -0.012f), waist, new(0.025f, 0.018f), new(0.012f, 0.008f), across: true);
                Taper(Brass, waist, end, new(0.012f, 0.008f), new(0.017f, 0.014f), across: true);
                Taper(Brass, end, end + Vector3.up * (sign * 0.007f), new(0.017f, 0.014f), Vector2.zero, across: true);
            }
            return Finish("Wrapped hilt");
        }

        public Mesh Sheath()
        {
            Band(Leather, 0, 0.35f, 0.018f, 0.032f);
            Band(Brass, 0, 0.027f, 0.021f, 0.035f);
            foreach (float start in new[] { 0.065f, 0.265f })
            {
                Band(Binding, start, start + 0.031f, 0.022f, 0.036f);
                Band(Brass, start + 0.004f, start + 0.008f, 0.023f, 0.037f);
            }

            Vector3 bend = new(0, 0.009f, 0.55f);
            Vector3 tip = new(0, 0.034f, 0.646f);
            Taper(Leather, new(0, 0, 0.35f), bend, new(0.018f, 0.032f), new(0.014f, 0.024f));
            Taper(Brass, bend, tip, new(0.015f, 0.026f), new(0.006f, 0.007f));
            Taper(Brass, tip, tip + Vector3.forward * 0.009f, new(0.006f, 0.007f), Vector2.zero);
            return Finish("Leather scabbard");
        }

        /// <summary>The origin is the middle between the two hands, and the tip points along +Z.</summary>
        public Mesh Lance()
        {
            Band(Leather, -0.72f, 1f, 0.016f, 0.016f);
            Taper(Brass, new(0, 0, -0.78f), new(0, 0, -0.72f), Vector2.zero, new(0.02f, 0.02f));
            Wrap(-0.34f, 12);
            Wrap(0.13f, 12);
            Band(Brass, 0.96f, 1.02f, 0.022f, 0.022f);
            Taper(Steel1, new(0, 0, 1.02f), new(0, 0, 1.1f), new(0.014f, 0.016f), new(0.012f, 0.05f));
            Taper(Steel2, new(0, 0, 1.1f), new(0, 0, 1.24f), new(0.012f, 0.05f), new(0.008f, 0.03f));
            Taper(Steel1, new(0, 0, 1.24f), new(0, 0, 1.42f), new(0.008f, 0.03f), Vector2.zero);
            return Finish("Lance");
        }

        /// <inheritdoc cref="Lance"/>
        public Mesh Maul()
        {
            Band(Leather, -0.3f, 0.72f, 0.018f, 0.02f);
            Taper(Brass, new(0, 0, -0.35f), new(0, 0, -0.3f), Vector2.zero, new(0.024f, 0.026f));
            Wrap(-0.24f, 20);
            Band(Brass, 0.5f, 0.56f, 0.025f, 0.027f);
            Taper(Steel2, new(0, 0, 0.72f), new(0, 0, 0.76f), new(0.03f, 0.03f), Vector2.zero);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                // The head lies across the haft, in the plane of the swing.
                Vector3 At(float y) => new(0, sign * y, 0.64f);
                var block = new Vector2(0.066f, 0.066f);
                var face = new Vector2(0.078f, 0.078f);
                Taper(Steel2, At(0), At(0.1f), block, block, across: true);
                Taper(Brass, At(0.1f), At(0.125f), face, face, across: true);
                Taper(Steel1, At(0.125f), At(0.175f), face, block, across: true);
                Taper(Steel1, At(0.175f), At(0.18f), block, Vector2.zero, across: true);
            }

            return Finish("Maul");
        }

        private void Wrap(float from, int turns)
        {
            for (int i = 0; i < turns; i++)
            {
                float z = from + 0.019f * i;
                Band(Binding, z, z + 0.008f, 0.02f, 0.022f, slant: 0.006f);
            }
        }

        private void Band(Color colour, float from, float to, float width, float height, float slant = 0)
        {
            var size = new Vector2(width, height);
            Taper(colour, Vector3.forward * from, Vector3.forward * to, size, size, slant);
        }

        private void Taper(Color colour, Vector3 from, Vector3 to, Vector2 start, Vector2 end, float slant = 0, bool across = false)
        {
            Vector3 Rim(Vector2 size, int i)
            {
                float angle = i * Mathf.PI / 4;
                float x = size.x * Mathf.Cos(angle);
                float y = size.y * Mathf.Sin(angle);
                return across ? new Vector3(x, 0, y) : new Vector3(x, y, slant * Mathf.Sin(angle));
            }

            for (int i = 0; i < 8; i++)
                Quad(from + Rim(start, i), from + Rim(start, i + 1), to + Rim(end, i + 1), to + Rim(end, i), colour);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int i = 0; i < 4; i++) colours.Add(colour);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        private Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            vertices.Clear();
            colours.Clear();
            triangles.Clear();
            return mesh;
        }
    }
}
