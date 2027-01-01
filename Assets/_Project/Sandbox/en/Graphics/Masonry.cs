using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Sandbox.Borgo
{
    // Batch the study's opaque geometry into one transient mesh, including all the tiles and paving.
    internal sealed class Masonry
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Color> colors = new();
        private readonly List<int> indices = new();
        private readonly System.Random random = new(761);
        public Matrix4x4 Frame = Matrix4x4.identity;

        public float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int start = vertices.Count;
            // Fans close a sector by repeating one corner. Emit just its non-degenerate triangle.
            if (a == b) b = c;
            if (b == c) c = d;
            bool triangle = a == d || c == d;
            vertices.Add(Frame.MultiplyPoint3x4(a));
            vertices.Add(Frame.MultiplyPoint3x4(b));
            vertices.Add(Frame.MultiplyPoint3x4(c));
            if (!triangle) vertices.Add(Frame.MultiplyPoint3x4(d));
            for (int i = start; i < vertices.Count; ++i) colors.Add(color);
            indices.Add(start);
            indices.Add(start + 1);
            indices.Add(start + 2);
            if (triangle) return;
            indices.Add(start);
            indices.Add(start + 2);
            indices.Add(start + 3);
        }

        public void Box(float x, float y, float z, float w, float h, float depth, Color color)
        {
            Vector3 p = new(x - w / 2, y - h / 2, z - depth / 2);
            Vector3 r = new(w, 0, 0);
            Vector3 u = new(0, h, 0);
            Vector3 f = new(0, 0, depth);
            Quad(p, p + u, p + u + r, p + r, color);
            Quad(p, p + f, p + f + u, p + u, color);
            Quad(p, p + r, p + r + f, p + f, color);
            p += r + u + f;
            Quad(p, p - r, p - r - u, p - u, color);
            Quad(p, p - u, p - u - f, p - f, color);
            Quad(p, p - f, p - f - r, p - r, color);
        }

        public void Beam(Vector3 from, Vector3 to, float width, Color color)
        {
            Matrix4x4 saved = Frame;
            Frame *= Matrix4x4.TRS((from + to) / 2, Quaternion.FromToRotation(Vector3.forward, to - from), Vector3.one);
            Box(0, 0, 0, width, width, (to - from).magnitude, color);
            Frame = saved;
        }

        // Stacked tapered rings for cypress crowns, pots, the fountain and the bell.
        public void Ring(Vector3 p, float lower, float upper, float height, Color color, int sides = 10)
        {
            Vector3 last = Vector3.right;
            for (int i = 1; i <= sides; i++)
            {
                float angle = i * 2 * Mathf.PI / sides;
                Vector3 next = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 top = p + Vector3.up * height;
                Quad(p + last * lower, top + last * upper, top + next * upper, p + next * lower,
                    color * Range(0.92f, 1.08f));
                last = next;
            }
        }

        public Mesh Finish()
        {
            Mesh mesh = new() { name = "Borgo", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
