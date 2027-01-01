using UnityEngine;

namespace Game.Sandbox.Borgo
{
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class BorgoStudy : MonoBehaviour
    {
        private Mesh geometry;
        private Mesh collision;

        private void OnEnable()
        {
            var street = new Street();
            geometry = street.Build(out collision);
            GetComponent<MeshCollider>().sharedMesh = collision;
            GetComponent<MeshFilter>().sharedMesh = geometry;
        }

        private void OnDisable()
        {
            GetComponent<MeshCollider>().sharedMesh = null;
            GetComponent<MeshFilter>().sharedMesh = null;
            if (Application.IsPlaying(gameObject))
            {
                Destroy(geometry);
                Destroy(collision);
            }
            else
            {
                DestroyImmediate(geometry);
                DestroyImmediate(collision);
            }
        }
    }

    internal sealed partial class Street
    {
        private static Color Pigment(int rgb) =>
            ((Color)new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255)).linear;

        private static readonly Color Stone = Pigment(0xEAD3AB);
        private static readonly Color Paving = Pigment(0xBFA993);
        private static readonly Color Ochre = Pigment(0xECA556);
        private static readonly Color Rose = Pigment(0xD17858);
        private static readonly Color Cream = Pigment(0xFFDFAB);
        private static readonly Color Clay = Pigment(0xC45732);
        private static readonly Color Sage = Pigment(0x36716A);
        private static readonly Color Cypress = Pigment(0x355439);
        private static readonly Color Leaves = Pigment(0x729039);
        private static readonly Color Wood = Pigment(0x76412B);
        private static readonly Color Iron = Pigment(0x302930);
        private static readonly Color Glass = Pigment(0x253739);
        private static readonly Color Flowers = Pigment(0xEC3440);
        private static readonly Color Water = Pigment(0x52BCC0);
        private readonly Masonry m = new();

        // Physics uses the same local frames as the art. Skip shutters, individual tiles and clotheslines.
        private readonly Masonry solid = new();

        private void Place(float x, float y, float z, float yaw = 0)
        {
            solid.Frame = m.Frame = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, yaw, 0), Vector3.one);
        }

        private void Arch(float x, float spring, float radius, float thickness, Color trim)
        {
            m.Box(x, spring / 2, -0.04f, radius * 2, spring, 0.12f, Wood);
            for (int side = -1; side <= 1; side += 2)
                m.Box(x + side * (radius + thickness / 2), spring / 2, -0.11f,
                    thickness, spring, 0.25f, trim);

            Vector3 center = new(x, spring, -0.11f);
            Vector3 start = Vector3.right;
            for (int i = 1; i <= 15; i++)
            {
                float a = i * Mathf.PI / 15;
                Vector3 end = new(Mathf.Cos(a), Mathf.Sin(a), 0);
                m.Quad(center, center + end * radius, center + start * radius, center, Wood);
                float outer = radius + thickness * (i == 8 ? 1.35f : 1);
                Vector3 front = center + Vector3.back * 0.13f;
                m.Quad(front + start * radius, front + end * radius, front + end * outer,
                    front + start * outer, trim * m.Range(0.75f, 1.1f));
                start = end;
            }
            m.Box(x, spring / 2, -0.11f, 0.045f, spring, 0.05f, Iron);
            m.Box(x, spring, -0.13f, radius * 2, 0.09f, 0.08f, Iron);
            for (int side = -1; side <= 1; side += 2)
                m.Box(x + 0.13f * side, 1.14f, -0.15f, 0.09f, 0.17f, 0.12f, Ochre);
            for (int i = -3; i <= 3; i++)
                m.Box(x + i * radius / 4, spring / 2, -0.105f, 0.015f, spring, 0.02f, Iron);
        }

        private void Planter(float x, float y, float z)
        {
            m.Box(x, y, z, 1.18f, 0.24f, 0.32f, Clay);
            m.Box(x, y + 0.11f, z, 1.26f, 0.07f, 0.38f, Rose);
            for (int i = 0; i < 14; i++)
            {
                Vector3 p = new(x + m.Range(-0.55f, 0.55f), y + m.Range(0, 0.26f), z - m.Range(0, 0.25f));
                m.Ring(p, 0.13f, 0.03f, 0.22f, Leaves * m.Range(0.5f, 1.1f), 5);
                m.Ring(p + Vector3.up * 0.16f, 0.08f, 0.01f, 0.1f, Flowers, 5);
            }
        }

        private void Window(float x, float sill, bool balcony, Color paint)
        {
            float h = balcony ? 2.35f : 1.75f;
            float y = sill + h / 2;
            m.Box(x, y, -0.06f, 1.42f, h + 0.26f, 0.15f, Stone);
            m.Box(x, y, -0.14f, 1.14f, h, 0.03f, Glass);
            m.Box(x, y, -0.17f, 0.05f, h, 0.04f, Wood);
            m.Box(x, y + 0.25f, -0.17f, 1.14f, 0.055f, 0.04f, Wood);
            m.Box(x, sill + h + 0.13f, -0.1f, 1.62f, 0.14f, 0.24f, Stone);
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = x + side * 0.98f;
                m.Box(sx, y, -0.12f, 0.5f, h, 0.11f, paint);
                for (int i = 1; i < 12; i++)
                    m.Box(sx, sill + h * i / 12, -0.18f, 0.4f, 0.06f, 0.05f, paint * 0.57f);
            }
            m.Box(x, sill - 0.09f, -0.18f, 1.69f, 0.18f, 0.43f, Stone);
            if (!balcony)
            {
                if (m.Range(0, 1) < 0.35f) Planter(x, sill + 0.12f, -0.34f);
                return;
            }
            m.Box(x, sill - 0.14f, -0.56f, 2.76f, 0.23f, 1.16f, Stone);
            solid.Box(x, sill - 0.14f, -0.56f, 2.76f, 0.23f, 1.16f, Stone);
            for (int i = -7; i <= 7; i++)
                m.Box(x + i * 0.18f, sill + 0.46f, -1.04f, 0.036f, 0.96f, 0.036f, Iron);
            m.Box(x, sill + 0.95f, -1.04f, 2.62f, 0.075f, 0.08f, Iron);
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(x + side * 1.26f, sill + 0.95f, -0.5f, 0.07f, 0.07f, 1.1f, Iron);
                m.Box(x + side * 0.87f, sill - 0.39f, -0.37f, 0.23f, 0.31f, 0.77f, Stone);
            }
            Planter(x, sill + 0.88f, -1.14f);
        }

        private void Roof(float w, float h, float depth, bool detailed)
        {
            float ridge = h + depth * 0.21f;
            // One closed gable per building. Carry the wall up to the eave so reeling up
            // a facade never traps the capsule on the underside of the decorative trim.
            float eave = h + 0.19f;
            float half = w / 2 + 0.33f;
            Vector3 along = Vector3.right * (2 * half);
            Vector3 front = new(-half, eave, -0.34f);
            Vector3 back = new(-half, eave, depth + 0.34f);
            Vector3 peakLeft = new(-half, ridge + 0.08f, depth / 2);
            Vector3 frontBase = new(-half, -0.2f, front.z);
            Vector3 backBase = new(-half, -0.2f, back.z);
            solid.Quad(frontBase, front, front + along, frontBase + along, Stone);
            solid.Quad(backBase, backBase + along, back + along, back, Stone);
            solid.Quad(frontBase, backBase, back, front, Stone);
            solid.Quad(frontBase + along, front + along, back + along, backBase + along, Stone);
            solid.Quad(front, back, peakLeft, peakLeft, Stone);
            solid.Quad(front + along, peakLeft + along, back + along, back + along, Stone);
            solid.Quad(front, peakLeft, peakLeft + along, front + along, Clay);
            solid.Quad(back, back + along, peakLeft + along, peakLeft, Clay);
            solid.Quad(frontBase, frontBase + along, backBase + along, backBase, Stone);
            m.Box(0, h - 0.16f, depth / 2, w + 0.48f, 0.32f, depth + 0.48f, Stone);
            m.Box(0, h + 0.04f, depth / 2, w + 0.8f, 0.14f, depth + 0.8f, Wood);
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = depth / 2 + side * (depth / 2 + 0.52f);
                Vector3 a = new(-w / 2 - 0.45f, h + 0.12f, edge);
                Vector3 b = new(a.x, ridge, depth / 2);
                Vector3 across = Vector3.right * (w + 0.9f);
                m.Quad(a, b, b + across, a + across, Clay);
                Vector3 peak = new(side * w / 2, ridge, depth / 2);
                m.Quad(peak, new(peak.x, h, 0), new(peak.x, h, depth), peak, Rose);
                if (!detailed) continue;
                for (float x = 0; x < w + 0.9f; x += 0.28f)
                {
                    Vector3 offset = Vector3.right * x;
                    m.Beam(a + offset, b + offset, 0.113f, Clay * m.Range(0.72f, 1.45f));
                }
                for (int i = 1; i < 10; ++i)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / 10f);
                    m.Beam(p, p + across, 0.045f, Clay * 0.64f);
                }
            }
            m.Box(0, ridge, depth / 2, w + 1, 0.2f, 0.22f, Clay);
            if (!detailed && m.Range(0, 1) < 0.47f) return;
            float flue = w * m.Range(-0.36f, 0.36f);
            float height = m.Range(0.7f, 1.5f);
            solid.Box(flue, ridge, depth * 0.39f, 0.76f, height * 2 + 0.26f, 0.76f, Stone);
            m.Box(flue, ridge, depth * 0.39f, 0.72f, height * 2, 0.72f, Stone);
            m.Box(flue, ridge + height, depth * 0.39f, 0.94f, 0.19f, 0.94f, Clay);
        }

        private void MarketStall()
        {
            // Keep the display inside the awning so the central route stays open.
            solid.Box(0, 0.56f, -1.52f, 3.76f, 1.12f, 0.8f, Wood);
            solid.Beam(new(-2.39f, 2.53f, -2.12f), new(2.39f, 2.53f, -2.12f), 0.15f, Wood);
            Vector3 edge = new(-2.42f, 2.53f, -2.14f);
            Vector3 rail = new(-2.42f, 3.39f, -0.12f);
            Vector3 width = Vector3.right * 4.84f;
            solid.Quad(edge, rail, rail + width, edge + width, Cream);
            m.Box(0, 0.47f, -1.52f, 3.76f, 0.9f, 0.76f, Wood);
            for (int j = 0; j < 5; j++)
                m.Box(0, 0.13f + 0.17f * j, -1.94f, 3.79f, 0.15f, 0.09f, Wood * 1.7f);
            for (int i = -2; i <= 2; i++)
            {
                float x = i * 0.76f;
                m.Box(x, 0.98f, -1.52f, 0.73f, 0.14f, 0.81f, Ochre);
                m.Box(x, 1.07f, -1.93f, 0.72f, 0.13f, 0.04f, Wood);
                Color fruit = i == 0 ? Flowers : (i < 0 ? Leaves : Ochre);
                for (int j = 0; j < 16; j++)
                {
                    Vector3 p = new(x - 0.26f + j % 4 * 0.17f, 1.03f, -1.78f + j / 4 * 0.17f);
                    m.Ring(p, 0.05f, 0.094f, 0.1f, fruit, 6);
                    m.Ring(p + Vector3.up * 0.1f, 0.094f, 0.03f, 0.08f, fruit, 6);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new(side * 2.72f, 0, -1.98f);
                m.Ring(p, 0.27f, 0.43f, 0.62f, Clay);
                m.Ring(p + Vector3.up * 0.62f, 0.47f, 0.47f, 0.12f, Rose);
                m.Ring(p + Vector3.up * 0.74f, 0.47f, 0, 0, Wood);
                for (int j = 0; j < 13; ++j)
                {
                    Vector3 dir = Quaternion.Euler(0, j * 137, 0) * Vector3.right;
                    Vector3 start = p + dir * 0.3f + Vector3.up * 0.68f;
                    m.Ring(start, 0.13f, 0, m.Range(0.29f, 0.64f), Leaves, 6);
                    m.Ring(start + Vector3.up * 0.38f, 0.1f, 0, 0.13f, Flowers, 6);
                }
            }
        }

        private void House(float x, float z, float angle, int floors, Color plaster, bool awning = false)
        {
            Place(x, 0, z, angle);
            float h = 3.4f * floors + 0.55f;
            m.Box(0, h / 2, 4, 10, h, 8, plaster);
            m.Box(0, 0.35f, 4, 10.09f, 0.7f, 8.1f, Paving);
            m.Box(0, 3.5f, 4, 10.24f, 0.17f, 8.24f, Stone);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < h / 0.55f - 1; i++)
                    m.Box(side * 4.71f, i * 0.55f + 0.29f, -0.04f, i % 2 == 0 ? 0.65f : 0.84f,
                        0.52f, 0.12f, Stone * m.Range(0.7f, 1));
                Arch(side * 3.1f, 1.91f, 0.86f, 0.24f, Stone);
            }
            Arch(0, 1.85f, 1.16f, 0.23f, Stone);
            Color paint = plaster == Rose ? Cypress : Sage;
            for (int floor = 1; floor < floors; floor++)
                for (int col = -1; col <= 1; col++)
                {
                    bool balcony = floor == 1 && col == 0 || (floor > 1 && m.Range(0, 1) < 0.16f);
                    Window(col * 3.12f, floor * 3.4f + (balcony ? 0.28f : 0.83f), balcony, paint);
                }
            if (awning)
            {
                MarketStall();
                for (int i = -5; i <= 5; i++)
                {
                    Vector3 a = new(i * 0.44f - 0.22f, 3.38f, -0.12f);
                    Vector3 b = a + new Vector3(0, -0.86f, -2.03f);
                    Vector3 r = Vector3.right * 0.44f;
                    Color fabric = i % 2 == 0 ? Cream : Clay;
                    m.Quad(a, a + r, b + r, b, fabric);
                    m.Box(b.x + 0.22f, b.y - 0.1f, b.z, 0.44f, 0.21f, 0.045f, fabric);
                }
                for (int side = -1; side <= 1; side += 2)
                    m.Box(side * 2.31f, 1.25f, -2.1f, 0.09f, 2.5f, 0.09f, Wood);
            }
            Roof(10, h, 8, true);
            if (awning) return;
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 1.88f;
                m.Box(sx, 3.23f, -0.52f, 0.07f, 0.08f, 1.04f, Iron);
                m.Beam(new(sx, 2.81f, 0), new(sx, 3.23f, -0.68f), 0.05f, Iron);
                m.Box(sx, 3.12f, -0.87f, 0.06f, 0.32f, 0.06f, Iron);
                m.Ring(new(sx, 2.86f, -0.87f), 0.28f, 0.09f, 0.18f, Iron, 6);
                m.Ring(new(sx, 2.45f, -0.87f), 0.14f, 0.21f, 0.41f, Cream * 2, 6);
                m.Ring(new(sx, 2.33f, -0.87f), 0.04f, 0.19f, 0.13f, Iron, 6);
            }
        }

        private void Campanile()
        {
            Place(3, 0, 36);
            solid.Box(0, 11, 0, 5.14f, 22, 5.14f, Rose);
            solid.Box(0, 26.2f, 0, 5.84f, 1.2f, 5.84f, Stone);
            solid.Box(0, 24, 0, 1.6f, 2.5f, 1.6f, Wood);
            m.Box(0, 11, 0, 5, 22, 5, Rose);
            for (int i = 0; i < 4; i++)
            {
                Place(3, 0, 36, i * 90);
                solid.Box(2.15f, 24, -2.15f, 0.79f, 4.4f, 0.79f, Cream);
                m.Box(2.29f, 11, -2.29f, 0.54f, 22, 0.54f, Stone);
                m.Box(2.15f, 24, -2.15f, 0.79f, 4.4f, 0.79f, Cream);
                m.Box(0, 25.91f, -2.21f, 4.6f, 0.85f, 0.62f, Cream);
                for (int level = 0; level < 3; level++)
                    m.Box(0, 8 + level * 3, -2.52f, 0.58f, 1.75f, 0.12f, Glass);
                Vector3 dial = new(0, 18.7f, -2.6f);
                Vector3 prev = Vector3.up;
                for (int tick = 1; tick <= 24; tick++)
                {
                    Vector3 dir = Quaternion.Euler(0, 0, tick * 15) * Vector3.up;
                    m.Quad(dial, dial + dir * 1.5f, dial + prev * 1.5f, dial, Cream);
                    m.Beam(dial + dir * 1.5f, dial + prev * 1.5f, 0.13f, Wood);
                    if (tick % 2 == 0)
                        m.Beam(dial + dir * 1.15f, dial + dir * 1.39f, 0.08f, Iron);
                    prev = dir;
                }
                m.Beam(dial, dial + new Vector3(-0.64f, 0.47f, -0.03f), 0.13f, Iron);
                m.Beam(dial, dial + new Vector3(0.5f, 1.06f, -0.03f), 0.09f, Iron);
                Vector3 apex = new(0, 31, 0);
                solid.Quad(new(-3, 26.8f, -3), apex, apex, new(3, 26.8f, -3), Clay);
                m.Quad(new(-3, 26.8f, -3), apex, apex, new(3, 26.8f, -3), Clay);
            }
            foreach (float height in new[] { 15.7f, 21.7f, 26.5f })
                m.Box(0, height, 0, 5.84f, 0.54f, 5.84f, Stone);
            m.Ring(new(0, 23, 0), 1.38f, 0.64f, 1.8f, Wood);
            m.Box(0, 24.8f, 0, 0.25f, 3, 0.25f, Iron);
            m.Box(0, 31.5f, 0, 0.13f, 1.7f, 0.13f, Iron);
        }

        private void Tree(float x, float z, float h)
        {
            Vector3 p = new(x, 0, z);
            solid.Box(x, h * 0.38f, z, 0.44f, h * 0.76f, 0.44f, Wood);
            m.Ring(p, 0.21f, 0.12f, h / 3, Wood);
            m.Ring(p + Vector3.up * h * 0.16f, 0.21f, h * 0.106f, h * 0.2f, Cypress);
            m.Ring(p + Vector3.up * h * 0.36f, h * 0.106f, h * 0.068f, h * 0.42f, Cypress);
            m.Ring(p + Vector3.up * h * 0.78f, h * 0.068f, 0.02f, h * 0.22f, Cypress);
            for (int i = 0; i < 64; i++)
            {
                float t = m.Range(0.21f, 0.84f);
                float width = h * 0.092f * Mathf.Min(1, (1 - t) * 2.3f);
                Vector3 offset = Quaternion.Euler(0, i * 137, 0) * Vector3.right * width;
                m.Ring(p + offset + Vector3.up * (h * t), width * 0.37f, 0, h * 0.14f,
                    Cypress * m.Range(0.8f, 1.42f), 5);
            }
        }

        private void Fountain()
        {
            Place(-2, 0, 14);
            solid.Ring(Vector3.zero, 2.38f, 2.38f, 0.86f, Stone, 16);
            solid.Ring(new(0, 0.86f, 0), 2.38f, 0, 0, Stone, 16);
            solid.Ring(new(0, 0.86f, 0), 0.56f, 1.24f, 1.53f, Stone);
            solid.Ring(new(0, 2.39f, 0), 1.24f, 0, 0, Stone);
            m.Ring(Vector3.zero, 2.68f, 2.51f, 0.22f, Paving, 16);
            m.Ring(new(0, 0.22f, 0), 2.24f, 2.38f, 0.65f, Stone, 16);
            m.Ring(new(0, 0.87f, 0), 2.38f, 2.13f, 0, Cream, 16);
            m.Ring(new(0, 0.87f, 0), 2.13f, 2.13f, -0.13f, Paving, 16);
            m.Ring(new(0, 0.76f, 0), 2.14f, 0, 0, Water, 16);
            m.Ring(new(0, 0.72f, 0), 0.62f, 0.23f, 1.37f, Stone);
            m.Ring(new(0, 1.88f, 0), 0.27f, 1.24f, 0.51f, Stone);
            m.Ring(new(0, 2.39f, 0), 1.24f, 0, 0, Water);
            m.Ring(new(0, 2.39f, 0), 0.22f, 0.06f, 0.79f, Stone);
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0, 45 * i, 0) * Vector3.right;
                m.Beam(dir * 1.24f + Vector3.up * 2.4f, dir * 1.36f + Vector3.up * 0.76f, 0.043f, Water);
            }
        }

        private void Laundry(float z, float y, float span)
        {
            Vector3 Line(float t) => new(t * span, y + 1.4f * t * t, z + 1.7f * t);
            for (int i = -10; i < 10; i++)
            {
                Vector3 a = Line(i / 10f);
                Vector3 b = Line((i + 1) / 10f);
                m.Beam(a, b, 0.026f, Iron);
                if (i % 3 == 0 || i == 0 || i == -1) continue;
                Color cloth = i % 4 == 1 ? Sage : (i % 4 == -2 ? Rose : Cream);
                float drop = m.Range(0.72f, 1.42f);
                for (int fold = 0; fold < 5; fold++)
                {
                    Vector3 pleat = Vector3.Lerp(a, b, 0.07f + fold * 0.17f);
                    Vector3 end = pleat + (b - a) * 0.17f;
                    Vector3 hem = new(0.12f, -drop, 0.24f);
                    Vector3 crease = Vector3.forward * 0.08f;
                    m.Quad(pleat, end, end + hem + crease * (fold % 2), pleat + hem + crease * (1 - fold % 2), cloth);
                }
            }
        }

        private void Block(float x, float z, float height, Color plaster, float width, float angle)
        {
            Quaternion rotation = Quaternion.Euler(0, angle, 0);
            Vector3 centre = new(x, 0, z);
            Vector3 front = centre - rotation * Vector3.forward * 4;
            Place(front.x, 0, front.z, angle);
            m.Box(0, height / 2, 4, width, height, 8, plaster);
            m.Box(0, 0.45f, 4, width + 0.16f, 0.9f, 8.16f, Paving);
            m.Box(0, 3.4f, 4, width + 0.25f, 0.2f, 8.25f, Stone);
            Roof(width, height, 8, false);
            for (int side = 0; side < 4; side++)
            {
                float yaw = angle + side * 90;
                float half = side % 2 == 0 ? 4 : width / 2;
                Vector3 face = centre + Quaternion.Euler(0, yaw, 0) * Vector3.back * half;
                Place(face.x, 0, face.z, yaw);
                m.Box(0, 1.42f, -0.055f, 1.76f, 2.84f, 0.11f, Wood);
                m.Box(0, 2.91f, -0.13f, 2.08f, 0.15f, 0.29f, Stone);
                if (side == 0 || side == 2)
                {
                    for (int stripe = -4; stripe <= 4; stripe++)
                    {
                        Vector3 p = new(stripe * 0.46f - 0.23f, 3.34f, -0.1f);
                        Vector3 q = p + new Vector3(0, -0.67f, -1.32f);
                        Vector3 w = Vector3.right * 0.46f;
                        Color fabric = stripe % 2 == 0 ? Cream : plaster == Rose ? Sage : Clay;
                        m.Quad(p, p + w, q + w, q, fabric);
                        m.Quad(q, q + w, q + w + Vector3.down * 0.17f, q + Vector3.down * 0.17f, fabric);
                    }
                }
                // Flat facade details save five hidden faces per window across the valley.
                for (float y = height - 2; y > 4.3f; y -= 3.3f)
                    for (int col = -1; col <= 1; col++)
                    {
                        float u = col * (side % 2 == 0 ? width / 3.4f : 2.55f);
                        void Panel(float left, float bottom, float w, float h, Color paint)
                        {
                            Vector3 a = new(left, bottom, -0.06f);
                            Vector3 b = a + Vector3.up * h;
                            Vector3 r = Vector3.right * w;
                            m.Quad(a, b, b + r, a + r, paint);
                        }
                        Panel(u - 0.55f, y - 0.8f, 1.1f, 1.6f, Glass);
                        Panel(u - 0.72f, y - 0.95f, 1.44f, 0.15f, Stone);
                        Panel(u - 0.99f, y - 0.8f, 0.42f, 1.6f, Sage);
                        Panel(u + 0.57f, y - 0.8f, 0.42f, 1.6f, Sage);
                    }
            }
        }

        public Mesh Build(out Mesh collision)
        {
            for (int row = -32; row < 76; ++row)
                for (int i = -15; i <= 15; ++i)
                    m.Box((i + (row & 1) * 0.5f) * 0.84f, 0, row * 0.46f, 0.827f, 0.056f, 0.448f,
                        Paving * m.Range(0.72f, 1.15f));
            House(-6, -3, -90, 3, Rose, true);
            House(6, -3, 90, 4, Ochre);
            House(-10, 7, -90, 4, Cream);
            House(10, 7, 90, 3, Rose, true);
            House(-10, 17, -90, 3, Ochre, true);
            House(10, 17, 90, 4, Cream);
            House(-8, 25, 0, 3, Rose);
            House(6, 27, 0, 3, Ochre);
            Campanile();
            Fountain();
            Place(0, 0, 0);
            Laundry(12, 6.5f, 10);
            Tree(-7, 4, 8.8f);
            Tree(7, 2.9f, 6.1f);
            Tree(-6.8f, 21, 9.1f);
            Tree(-4.7f, 22.3f, 7.3f);
            Tree(8.2f, 20.9f, 10.3f);
            // Preserve the original launch roof facing the clock.
            House(0, -11, 180, 3, Cream);
            Valley();
            Neighbourhoods();
            collision = solid.Finish();
            return m.Finish();
        }
    }
}
