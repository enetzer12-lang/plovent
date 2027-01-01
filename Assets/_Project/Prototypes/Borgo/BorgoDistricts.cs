using UnityEngine;

namespace Game.Sandbox.Borgo
{
    internal sealed partial class Street
    {
        // Each band follows a different bend. Keep the ridge just north of the clock level
        // through the centre so a running jump still works between the original roofs.
        private static float Bend(float x, float z)
        {
            float blend = Mathf.SmoothStep(0, 1, (Mathf.Abs(x) - 18) / 36);
            return blend * (8 * Mathf.Sin(x / 36 + z / 74) + 4 * Mathf.Sin(x / 23 - z / 58));
        }

        private static Vector3 Lane(float x, float z) => new(x, 0, z + Bend(x, z));

        // Paving and its verge are paint on flat ground. A collider here would trip the motor.
        private void Road(float z, float width)
        {
            Place(0, 0, 0);
            for (int x = -170; x < 80; x += 5)
            {
                Vector3 a = Lane(x, z);
                Vector3 b = Lane(x + 5, z);
                if (b.x > River(b.z) - Bank(b.z) - 3) break;
                Vector3 edge = Vector3.forward * (width / 2);
                m.Quad(a - edge, a + edge, b + edge, b - edge, Paving * 0.88f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = a + edge * side;
                    Vector3 q = b + edge * side;
                    m.Quad(p, p + Vector3.forward * 0.28f, q + Vector3.forward * 0.28f, q, Stone);
                }
            }
        }

        private static float Avenue(float z) => -49 + 10 * Mathf.Sin(z / 38);

        private static bool Reserved(Vector3 p, int row)
        {
            if (Mathf.Abs(p.x - Avenue(row)) <= 14) return true;
            if (row >= -25 && row <= 55 && Mathf.Abs(p.x) <= (row == 46 ? 40 : 28)) return true;
            if (p.x > -118 && p.x < -40 && p.z > 78) return true; // cathedral
            if (p.x < -73 && p.x > -133 && p.z < -47 && p.z > -113) return true; // garden
            if (row == -134 && Mathf.Abs(p.x - 6) < 13) return true; // south tower
            if (p.x > -25 && p.x < 38 && p.z < -55 && p.z > -125) return true; // parade ground
            if (p.x < -110 && p.z > 30 && p.z < 82) return true; // ruins
            if (p.x + 13 >= River(p.z) - Bank(p.z)) return true;
            return p.x > 60 && (Mathf.Abs(p.z + 90) < 13 || Mathf.Abs(p.z + 10) < 13 || Mathf.Abs(p.z - 85) < 13);
        }

        private void Neighbourhoods()
        {
            Color[] walls = { Ochre, Cream, Rose, Stone, Pigment(0xE8AF83), Pigment(0xF0CB95) };
            // Approximate shares of the built-up valley floor, before plazas and side streets.
            // Two open fringes (120 m), residential (105 m), market (60 m), ridge (15 m).
            var plots = new System.Random(118);
            float Pick(float a, float b) => Mathf.Lerp(a, b, (float)plots.NextDouble());
            void Row(int z, int gapMin, int gapMax, float offset)
            {
                float x = -150 + offset;
                while (x <= 74)
                {
                    Vector3 p = Lane(x, z);
                    float angle = -Mathf.Atan2(Bend(x + 2, z) - Bend(x - 2, z), 4) * Mathf.Rad2Deg;
                    // Narrow plots use consistent frontages so wide houses cannot pinch the alleys.
                    float width = gapMax <= 10 ? Pick(10, 10.4f) : Pick(9, 13);
                    float height = Pick(9, 23);
                    if (!Reserved(p, z))
                    {
                        Block(x, p.z, height, walls[plots.Next(walls.Length)], width, angle);
                    }
                    x += 11 + Pick(gapMin, gapMax);
                }
            }

            Row(-134, 25, 40, 8);
            Row(-94, 25, 40, 1);
            Row(-62, 12, 25, 14);
            Row(-36, 12, 25, 3);
            Row(-12, 5, 10, 7);
            Row(6, 5, 10, 2);
            Row(24, 5, 10, 8);
            Row(46, 3, 5, 0);
            Row(63, 5, 10, 9);
            Row(84, 12, 25, 3);
            Row(110, 12, 25, 13);
            Row(143, 25, 40, 4);

            for (int col = -2; col <= 2; col++)
                Block(col * 13, 46, col == 0 ? 13 : 14, walls[col + 2], 9, 0);
            Walkway(13, 26, 46, 15.74f);
            Walkway(-26, -13, 46, 15.74f);

            foreach (int z in new[] { -114, -78, -49, -24, -3, 15, 35, 55, 74, 97, 126 })
                Road(z, z == -114 || z == 126 ? 14 : z == -78 || z == -49 ? 10 : 4);

            for (int z = -160; z < 160; z += 5)
            {
                Vector3 Centre(int t) => new(Avenue(t), 0.005f, t);
                Vector3 a = Centre(z);
                Vector3 b = Centre(z + 5);
                Vector3 side = Vector3.right * 6;
                m.Quad(a - side, b - side, b + side, a + side, Stone * 0.81f);
            }

            Promenades();
            Square(6, -90, 26);
            Square(-80, 99, 21);
            Garden();
            Basilica();
            Ruins();
            Ramparts();
        }

        private void Promenades()
        {
            // Plant the sides of the longer roads. Keep the central avenue and plaza exits open.
            foreach (int z in new[] { -114, -49, 74, 126 })
            {
                for (int x = -156; x <= 60; x += 18)
                {
                    Vector3 centre = Lane(x, z);
                    if (Mathf.Abs(x - Avenue(centre.z)) < 12
                        || (z > 0 && x > -121 && x < -52)
                        || (z == -114 && Mathf.Abs(x - 6) < 33)) continue;
                    float angle = -Mathf.Atan2(Bend(x + 2, z) - Bend(x - 2, z), 4) * Mathf.Rad2Deg;
                    Place(x, 0, centre.z, angle);
                    float verge = z == 74 ? 3.5f : z == -49 ? 6.1f : 8.3f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        m.Box(0, -0.05f, side * verge, 12, 0.17f, 2.2f, Leaves);
                        Tree(0, side * verge, m.Range(7, 14));
                        for (int i = -2; i <= 2; i += 4)
                            m.Ring(new(i, 0, side * verge), 0.94f, 0.65f, 0.85f, Cypress, 7);
                    }
                }
            }
            // Frame the church without intruding on the circular court.
            for (int i = -1; i <= 1; i += 2)
            {
                Place(-80 + i * 24, 0, 99);
                for (int j = -1; j <= 1; j++)
                    Tree(0, j * 9, 13 + j * 2);
            }
        }

        private void Square(float x, float z, float radius)
        {
            Place(x, 0.011f, z);
            m.Ring(Vector3.zero, radius, 0, 0, Paving, 40);
            foreach (float r in new[] { radius - 1, radius - 2, radius * 0.44f, radius * 0.39f })
                m.Ring(Vector3.up * 0.003f, r, r - 0.45f, 0, Cream, 40);
            for (int i = 0; i < 8; i++)
            {
                Place(x, 0.016f, z, 45 * i);
                float length = radius * 0.35f;
                m.Quad(Vector3.zero, new(-1.3f, 0, 2), new(0, 0, length), new(1.3f, 0, 2),
                    (i & 1) == 0 ? Clay : Stone);
            }
        }

        private void Walkway(float left, float right, float z, float y)
        {
            Place((left + right) / 2, y, z);
            float span = right - left;
            Structure(0, -0.2f, 0, span, 0.4f, 2.6f, Wood);
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(0, 0.8f, side * 1.2f, span, 0.12f, 0.12f, Wood);
                for (int i = -6; i <= 6; i++)
                    m.Box(i, 0.4f, side * 1.2f, 0.09f, 0.8f, 0.09f, Iron);
            }
        }

        private void Structure(float x, float y, float z, float w, float h, float d, Color color)
        {
            m.Box(x, y, z, w, h, d, color);
            solid.Box(x, y, z, w, h, d, color);
        }

        private void Spire(float x, float z, float height, Color plaster)
        {
            Place(x, 0, z);
            Structure(0, height / 2, 0, 6, height, 6, plaster);
            Structure(0, height, 0, 7, 1, 7, Cream);
            for (int i = 0; i < 4; i++)
            {
                Place(x, 0, z, i * 90);
                m.Box(-2.8f, height / 2, -2.8f, 0.62f, height, 0.62f, Stone);
                for (int row = 6; row < height - 2; row += 5)
                    m.Box(0, row, -3.03f, 0.82f, 2.6f, 0.12f, Glass);
                for (int side = -1; side <= 1; side += 2)
                    m.Box(side * 1.42f, height - 2.6f, -3.04f, 0.95f, 3, 0.12f, Wood);
                Vector3 tip = new(0, height + 8, 0);
                Vector3 a = new(-3.5f, height + 0.5f, -3.5f);
                Vector3 b = new(3.5f, height + 0.5f, -3.5f);
                m.Quad(a, tip, tip, b, Clay);
                solid.Quad(a, tip, tip, b, Clay);
                m.Beam(a, tip, 0.21f, Stone);
            }
        }

        private void Basilica()
        {
            Place(-80, 0, 122);
            m.Box(0, 11, 12, 24, 22, 24, Cream);
            Roof(24, 22, 24, false);
            Arch(0, 5, 3, 0.8f, Stone);
            for (int i = -2; i <= 2; ++i)
            {
                m.Box(i * 5, 11, -0.3f, 0.6f, 22, 0.6f, Stone);
                if (i != 0) m.Box(i * 5, 13, -0.65f, 1.5f, 8, 0.16f, Glass);
            }
            for (int i = 0; i < 16; i++)
            {
                Vector3 centre = new(0, 15, -0.85f);
                Vector3 a = centre + Quaternion.Euler(0, 0, i * 22.5f) * Vector3.up * 3.8f;
                Vector3 b = centre + Quaternion.Euler(0, 0, (i + 1) * 22.5f) * Vector3.up * 3.8f;
                m.Quad(centre, a, b, centre, (i & 1) == 0 ? Sage : Glass);
                m.Beam(a, b, 0.4f, Ochre);
                m.Beam(a, centre, 0.14f, Cream);
            }
            Vector3 foot = new(0, 23, 14);
            for (int i = 0; i < 7; i++)
            {
                float Radius(int step) => step == 7 ? 0 : 10 * Mathf.Cos(step * Mathf.PI / 14);
                float Rise(int step) => 14 * Mathf.Sin(step * Mathf.PI / 14);
                Vector3 p = foot + Vector3.up * Rise(i);
                m.Ring(p, Radius(i), Radius(i + 1), Rise(i + 1) - Rise(i), Clay, 20);
                solid.Ring(p, Radius(i), Radius(i + 1), Rise(i + 1) - Rise(i), Clay, 20);
            }
            Structure(0, 38, 14, 3, 4, 3, Stone);
            m.Ring(new(0, 40, 14), 2.6f, 0, 4, Clay, 8);
            Spire(-95, 124, 33, Ochre);
            Spire(-65, 124, 33, Ochre);
        }

        private void Garden()
        {
            Place(-103, 0.012f, -79);
            m.Ring(Vector3.zero, 24, 0, 0, Leaves, 36);
            m.Ring(Vector3.up * 0.002f, 18, 14, 0, Stone, 36);
            m.Ring(Vector3.up * 0.004f, 8, 0, 0, Water, 32);
            for (int i = 0; i < 12; i++)
            {
                Place(-103, 0, -79, 30 * i);
                Tree(0, 21, m.Range(10, 18));
                m.Box(0, 0.28f, 11, 4, 0.56f, 2, Cypress);
                for (int j = -3; j <= 3; j++)
                    m.Ring(new(j * 0.53f, 0.57f, 11), 0.3f, 0, 0.5f, i % 2 == 0 ? Flowers : Cream, 6);
            }
        }

        private void Ruins()
        {
            for (int i = 0; i < 3; i++)
            {
                Place(-144 + 15 * i, 0, 55 + 10 * Mathf.Sin(i * 2), i * 24);
                Structure(0, 3, 0, 10, 6, 1, Paving);
                Structure(-4.5f, 5, 4, 1, 10, 8, Stone);
                for (int j = 0; j < 5; ++j)
                {
                    float h = m.Range(1, 9);
                    Structure(2 * j - 4, 6 + h / 2, 0, 2, h, 1, Stone);
                    m.Box(j - 2, 0.4f, m.Range(2, 6), 1, 0.8f, 1.2f, Paving);
                }
            }
        }

        private void Ramparts()
        {
            // The two halves leave a street-level gate between the watchtowers.
            void Wall(float x, float z, float angle, int length)
            {
                Place(x, 0, z, angle);
                Structure(0, 5, 0, length, 10, 3, Paving);
                m.Box(0, 9.7f, 0, length, 0.6f, 3.5f, Stone);
                for (int i = 1; i < length; i += 3)
                    m.Box(i - length / 2f, 10.5f, 1, 1.6f, 1, 0.9f, Stone);
            }
            Wall(-170, -84, 90, 152);
            Wall(-170, 84, 90, 152);
            Wall(-64, 160, 0, 212);
            Wall(-64, -160, 0, 212);
            foreach (int z in new[] { -160, -84, -10, 10, 84, 160 })
                Spire(-170, z, z == 10 || z == -10 ? 29 : 19, Stone);
            foreach (int z in new[] { -160, 160 })
                foreach (int x in new[] { -100, -30, 42 })
                    Spire(x, z, 22, Stone);
            Place(-170, 0, 0);
            Structure(0, 14, 0, 4, 5, 16, Stone);
            Spire(6, -131, 34, Rose);
        }
    }
}
