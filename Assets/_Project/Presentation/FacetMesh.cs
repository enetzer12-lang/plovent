using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>Builds simple flat-shaded shapes into one mesh.</summary>
    internal sealed class FacetMesh
    {
        private readonly List<Vector3> vertices = new();

        /// <summary>Rings of points around a line, joined up and closed at both ends.</summary>
        public void Loft(Vector3[] centres, Vector2[] radii, int sides)
        {
            for (int i = 0; i + 1 < centres.Length; i++)
            {
                for (int side = 0; side < sides; side++)
                {
                    Vector3 a = Rim(centres, radii, i, side, sides);
                    Vector3 b = Rim(centres, radii, i, side + 1, sides);
                    Vector3 c = Rim(centres, radii, i + 1, side + 1, sides);
                    Vector3 d = Rim(centres, radii, i + 1, side, sides);
                    Triangle(a, b, c);
                    Triangle(a, c, d);
                }
            }

            int last = centres.Length - 1;
            for (int side = 0; side < sides; side++)
            {
                Triangle(centres[0], Rim(centres, radii, 0, side + 1, sides), Rim(centres, radii, 0, side, sides));
                Triangle(centres[last], Rim(centres, radii, last, side, sides), Rim(centres, radii, last, side + 1, sides));
            }
        }

        public void Tube(Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides = 7)
        {
            Loft(new[] { from, to }, new[] { Vector2.one * fromRadius, Vector2.one * toRadius }, sides);
        }

        public void Ball(Vector3 centre, Vector3 radius, int rings = 6, int sides = 10)
        {
            var centres = new Vector3[rings + 1];
            var radii = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float angle = Mathf.PI * i / rings;
                centres[i] = centre + Vector3.back * (Mathf.Cos(angle) * radius.z);
                radii[i] = new Vector2(radius.x, radius.y) * Mathf.Sin(angle);
            }

            Loft(centres, radii, sides);
        }

        /// <summary>A curved plate over the top of a body that runs along z. Visible from both sides.</summary>
        public void Plate(Vector3 centre, float front, float back, Vector2 frontRadius, Vector2 backRadius, float halfAngle)
        {
            const int steps = 8;
            for (int i = 0; i < steps; i++)
            {
                Vector3 a = Arc(centre, front, frontRadius, halfAngle, i / (float)steps);
                Vector3 b = Arc(centre, front, frontRadius, halfAngle, (i + 1) / (float)steps);
                Vector3 c = Arc(centre, back, backRadius, halfAngle, (i + 1) / (float)steps);
                Vector3 d = Arc(centre, back, backRadius, halfAngle, i / (float)steps);
                BothSides(a, b, c);
                BothSides(a, c, d);
            }
        }

        /// <summary>A flat ring on the ground.</summary>
        public void Ring(float inner, float outer, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Quaternion.Euler(0f, 360f * i / sides, 0f) * Vector3.forward;
                Vector3 b = Quaternion.Euler(0f, 360f * (i + 1) / sides, 0f) * Vector3.forward;
                Triangle(a * inner, a * outer, b * outer);
                Triangle(a * inner, b * outer, b * inner);
            }
        }

        /// <summary>A flat stripe on the ground.</summary>
        public void Floor(Vector3 from, Vector3 to, float halfWidth)
        {
            Vector3 side = Vector3.Cross(Vector3.up, to - from).normalized * halfWidth;
            BothSides(from - side, to - side, to + side);
            BothSides(from - side, to + side, from + side);
        }

        public Mesh Finish(string name)
        {
            var indices = new int[vertices.Count];
            for (int i = 0; i < indices.Length; i++)
            {
                indices[i] = i;
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Vector3 Arc(Vector3 centre, float z, Vector2 radius, float halfAngle, float part)
        {
            float angle = Mathf.Lerp(-halfAngle, halfAngle, part) * Mathf.Deg2Rad;
            return centre + new Vector3(Mathf.Sin(angle) * radius.x, Mathf.Cos(angle) * radius.y, z);
        }

        private static Vector3 Rim(Vector3[] centres, Vector2[] radii, int ring, int side, int sides)
        {
            Vector3 along = centres[Mathf.Min(ring + 1, centres.Length - 1)] - centres[Mathf.Max(ring - 1, 0)];
            Vector3 reference = Mathf.Abs(along.normalized.y) > 0.9f ? Vector3.forward : Vector3.up;
            Quaternion frame = Quaternion.LookRotation(along, reference);
            float angle = 2f * Mathf.PI * side / sides;
            return centres[ring] + frame * new Vector3(Mathf.Cos(angle) * radii[ring].x, Mathf.Sin(angle) * radii[ring].y, 0f);
        }

        private void BothSides(Vector3 a, Vector3 b, Vector3 c)
        {
            Triangle(a, b, c);
            Triangle(a, c, b);
        }

        private void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
        }
    }
}
