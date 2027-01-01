using UnityEngine;

namespace Game.Sandbox.Borgo
{
    internal sealed partial class Street
    {
        private static float River(float z) => 110 + 9 * Mathf.Sin(z / 46);
        private static float Bank(float z) => 19 + 11 * Mathf.Exp(-Mathf.Pow((z + 37) / 25, 2));

        private static float Hill(float x, float z)
        {
            float rise = Mathf.Max(Mathf.Max(0, Mathf.Abs(z) - 165), Mathf.Max(-x - 175, x - 185));
            float floodplain = Mathf.SmoothStep(0, 1, (Mathf.Abs(x - River(z)) - 25) / 40);
            return rise * floodplain * (0.24f + 0.075f * Mathf.Sin(x / 27) + 0.09f * Mathf.Cos(z / 20));
        }

        private void Valley()
        {
            Place(0, 0, 0);
            Color meadow = Pigment(0x9CA854);
            Color channel = Pigment(0x459FA2);
            // The water is a shallow ford below the bridges. Use the same edges for soil,
            // banks and channel so the capsule can run out anywhere along either shore.
            for (int z = -250; z < 250; z += 5)
            {
                void Strip(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
                {
                    solid.Quad(a, b, c, d, color);
                    Vector3 lift = Vector3.up * 0.05f;
                    m.Quad(a - lift, b - lift, c - lift, d - lift, color);
                }
                Vector3 Ground(float x, float t) => new(x, Hill(x, t) + 0.02f, t);
                Vector3 Shore(int side, float t) => Ground(River(t) + side * Bank(t), t);
                Vector3 Ford(int side, float t) => Shore(side, t) - new Vector3(side * 7, 3, 0);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 a = Shore(side, z);
                    Vector3 b = Shore(side, z + 5);
                    Vector3 c = Ford(side, z);
                    Vector3 d = Ford(side, z + 5);
                    void Patch(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Color color)
                    {
                        if (side == 1) Strip(p, q, r, s, color);
                        else Strip(s, r, q, p, color);
                    }
                    Patch(c, d, b, a, Paving);
                    Color city = Mathf.Abs(z) <= 160 ? Paving * 0.68f : meadow;
                    // Transition from the curving shore to a regular hill grid.
                    for (int x = side < 0 ? 65 : 155; Mathf.Abs(x) <= 250; x += side * 5)
                    {
                        Vector3 next = Ground(x, z);
                        Vector3 end = Ground(x, z + 5);
                        Color soil = x >= -170 && x <= 180 ? city : meadow;
                        if (soil == meadow) soil *= 0.94f + 0.08f * Mathf.PerlinNoise(x / 19f, z / 21f);
                        Patch(a, b, end, next, soil);
                        a = next;
                        b = end;
                    }
                    Vector3 edge = c - 0.02f * Vector3.up;
                    Vector3 endEdge = d - 0.02f * Vector3.up;
                    m.Quad(edge, endEdge, endEdge - Vector3.right * side * 0.4f,
                        edge - Vector3.right * side * 0.4f, Water);
                }
                Strip(Ford(-1, z), Ford(-1, z + 5), Ford(1, z + 5), Ford(1, z),
                    channel * m.Range(0.95f, 1.04f));
                for (int i = 0; i < 3; i++)
                    m.Box(River(z) + m.Range(-9, 9), -3.01f, z + m.Range(0, 5),
                        0.14f, 0.02f, m.Range(1, 4), Water);
            }
            Quays();
            Countryside();
        }

        private void Quays()
        {
            foreach (int z in new[] { -80, 0, 95 })
            {
                float x = River(z);
                Place(x, 0, z);
                float half = Mathf.Ceil(Bank(z)) + 2;
                Structure(0, -0.48f, 0, half * 2, 1, 10, Stone);
                for (int side = -1; side <= 1; side += 2)
                {
                    Structure(0, 0.46f, side * 4.8f, half * 2, 0.9f, 0.42f, Paving);
                    m.Box(0, 0.94f, side * 4.8f, half * 2, 0.1f, 0.57f, Cream);
                    Structure(side * 7, -2, 0, 2, 2.3f, 10.5f, Paving);
                    for (int i = -2; i <= 2; i++)
                        m.Box(i * 9, 0.5f, side * 4.8f, 0.8f, 1.2f, 0.8f, Stone);
                }
                Spire(x + 27, z + 10, 27, Rose);
                Spire(x - 27, z - 10, 23, Ochre);
            }

            for (int i = -5; i <= 5; i++)
            {
                float z = 28 * i + 4;
                Block(164 + 6 * Mathf.Sin(i), z, m.Range(10, 20), i % 2 == 0 ? Cream : Rose, 13, -78 + 4 * i);
            }

            for (int z = -145; z <= 145; z += 14)
            {
                float shore = River(z) + Bank(z);
                if (Mathf.Abs(z + 80) < 15 || Mathf.Abs(z) < 15 || Mathf.Abs(z - 95) < 15) continue;
                Place(shore + 5, 0, z);
                Tree(0, 0, m.Range(7, 14));
                if (z < -15 && z > -62) continue;
                Place(River(z) - Bank(z) - 3, 0, z);
                Tree(0, 0, m.Range(9, 17));
            }

            // Landing stages on the wide bend, with lateen sails as visible grapple targets.
            foreach (int z in new[] { -52, -29 })
            {
                float x = River(z) + Bank(z);
                Place(x, 0, z);
                Structure(-9, -0.32f, 0, 22, 0.6f, 4, Wood);
                for (int i = 0; i < 22; i++)
                    m.Box(1.5f - i, -0.01f, 0, 0.93f, 0.06f, 4, Wood * m.Range(0.85f, 1.15f));
                for (int i = 0; i < 4; ++i)
                    for (int side = -1; side <= 1; side += 2)
                        Structure(-8 - 4 * i, -1.2f, side * 1.8f, 0.35f, 3.8f, 0.35f, Wood);
                Place(x - 15, -3, z + 5, 12);
                Structure(0, 0.68f, 0, 3, 1.45f, 10, Wood);
                Structure(0, 8, 0, 0.4f, 16, 0.4f, Wood);
                m.Beam(new(0, 3, -5), new(0, 15, 3), 0.26f, Wood);
                m.Quad(new(0, 3, -5), new(0, 15, 3), new(0, 3, 5), new(0, 3, -5), Cream);
            }
        }

        private void Countryside()
        {
            Place(0, 0, 0);
            // Vineyard rows follow the slope, with dirt lanes between the parcels.
            for (int x = -165; x < 55; x += 40)
                for (int z = -235; z <= -185; z += 25)
                    for (int i = 0; i < 7; i++)
                        for (int j = 0; j < 4; j++)
                        {
                            float a = x + i * 5;
                            float b = z + j * 5;
                            Vector3 Vine(float u, float v) => new(u, Hill(u, v) + 0.12f, v);
                            m.Quad(Vine(a, b), Vine(a, b + 5), Vine(a + 3, b + 5), Vine(a + 3, b),
                                i % 2 == 0 ? Leaves : Pigment(0xC39E49));
                        }
            // Farm lanes have grappling trees so a missed swing need not mean a long walk.
            for (int x = -165; x <= 75; x += 40)
                for (int z = -235; z <= -185; z += 25)
                {
                    Place(x, Hill(x, z) - 0.4f, z);
                    Tree(0, 0, m.Range(15, 24));
                }

            for (int x = -240; x <= 240; x += 15)
                for (int z = -240; z <= 240; z += 15)
                {
                    if (x >= -180 && x <= 190 && z <= 170 && (z >= -170 || x < 145)) continue;
                    if (Mathf.Abs(x - River(z)) < 35 || Mathf.Abs(z) < 10 || m.Range(0, 1) < 0.24f) continue;
                    float u = x + m.Range(-5, 5);
                    float v = z + m.Range(-5, 5);
                    Place(u, Hill(u, v) - 0.6f, v);
                    float h = m.Range(14, 32);
                    Structure(0, h * 0.38f, 0, 1.12f, h * 0.76f, 1.12f, Wood);
                    Color green = Cypress * m.Range(0.78f, 1.55f);
                    for (int layer = 0; layer < 3; layer++)
                        m.Ring(Vector3.up * h * (0.27f + 0.19f * layer),
                            (0.19f - 0.03f * layer) * h, 0, h * 0.35f, green * (1 + layer * 0.18f), 8);
                }
            Place(0, 0, 0);
            for (int i = 0; i < 36; i++)
            {
                float angle = i * Mathf.PI / 18;
                Vector3 p = new(405 * Mathf.Cos(angle), -44, 405 * Mathf.Sin(angle));
                float h = m.Range(60, 129);
                m.Ring(p, 128, 48, h * 0.78f, Cypress, 14);
                m.Ring(p + Vector3.up * (h * 0.78f), 48, 0, h * 0.22f, Cypress, 14);
            }
        }
    }
}
