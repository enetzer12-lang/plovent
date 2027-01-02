using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>A Kilnhorn: a low, plated body with a blunt ram, and a core behind two shutters on its back.</summary>
    public sealed class KilnhornView : CreatureView
    {
        private const float StrideLength = 3.4f;
        private const float LegSize = 0.38f;

        private static readonly Vector3 Hinge = new(0.95f, 1.75f, -0.6f);
        private static readonly Color Heat = new(1f, 0.42f, 0.08f);

        private readonly CreatureLeg[] legs = new CreatureLeg[4];
        private readonly Transform[] shutters = new Transform[2];
        private readonly Renderer[] vents = new Renderer[2];
        private Transform trunk;
        private Transform head;
        private Transform lane;

        protected override void Build()
        {
            Vector3 centre = CreatureBody.Of(CreatureKind.Kilnhorn).Centre;
            KilnhornMeshes own = Meshes.Kilnhorn;
            trunk = Part("Trunk", transform, null, null, centre);
            Part("Hide", trunk, own.Trunk, Meshes.Hide, Vector3.zero);
            Part("Plates", trunk, own.Plates, Meshes.Slate, Vector3.zero);
            Part("Ribs", trunk, own.Ribs, Meshes.Bone, Vector3.zero);
            head = Part("Head", trunk, own.Head, Meshes.Hide, new Vector3(0f, -0.4f, 2.7f));
            Part("Ram", head, own.Ram, Meshes.Bone, Vector3.zero);
            AddEmber(trunk, CreatureBody.Of(CreatureKind.Kilnhorn).Embers[CreatureBody.Core] - centre);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                shutters[i] = Part("Shutter", trunk, own.Shutter, Meshes.Slate, Vector3.Scale(Hinge, new Vector3(side, 1f, 1f)));
                vents[i] = Part("Vent", trunk, own.Vent, Meshes.Glow, new Vector3(side * 1.72f, 0.75f, 0f)).GetComponent<Renderer>();
            }

            // Diagonal pairs, because it trots.
            for (int i = 0; i < legs.Length; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                bool front = i < 2;
                legs[i] = new CreatureLeg(transform, trunk, Meshes, new Vector3(side * 1.45f, -0.75f, front ? 1.7f : -1.9f),
                    front == side > 0f ? 0.5f : 0f, StrideLength, LegSize, 0.95f);
            }

            lane = Part("Charge warning", transform, own.Lane, Meshes.Glow, Vector3.up * 0.12f);
        }

        protected override void Pose(in CreatureState state, float stride)
        {
            float time = state.ModeTime;
            float breath = Mathf.Sin(Time.time * 1.7f + Creature.Id * 2f);
            float step = stride / StrideLength * 2f * Mathf.PI;
            Vector3 offset = Vector3.up * (0.05f * breath + 0.12f * Moving * Mathf.Abs(Mathf.Sin(step)));
            Vector3 tilt = new(1.5f * Moving * Mathf.Sin(step * 2f), 0f, 1.5f * Moving * Mathf.Sin(step));
            float nod = 3f * breath + 4f * Moving * Mathf.Sin(step * 2f);
            float open = 0f;
            float heat = 0.25f + 0.1f * breath;
            float paw = 0f;
            KilnhornTuning own = Tuning.Kilnhorn;
            switch (state.Mode)
            {
                case CreatureMode.Charge:
                    // Leans back and paws the ground, then runs with its ram low.
                    float ready = Mathf.Clamp01(time / own.ChargeWindup);
                    bool runs = CreatureMotor.IsCharging(state, Tuning);
                    offset.z -= runs ? 0f : 0.7f * Mathf.SmoothStep(0f, 1f, ready);
                    offset.x += runs ? 0f : 0.05f * ready * Mathf.Sin(time * 60f);
                    tilt.x += runs ? 5f : -4f * ready;
                    nod = Mathf.Lerp(0f, 22f, ready * 2f);
                    paw = runs ? 0f : Mathf.Max(0f, Mathf.Sin(time * 11f)) * ready;
                    heat = 0.5f + ready;
                    break;
                case CreatureMode.Overheat:
                    // The shutters rattle before they close.
                    float left = own.OverheatTime - time;
                    open = Mathf.SmoothStep(0f, 1f, time / 0.25f) * Mathf.Clamp01(left / 0.18f);
                    open -= left < 0.9f ? 0.12f * Mathf.Abs(Mathf.Sin(time * 30f)) : 0f;
                    offset.y -= 0.35f * open;
                    nod = 16f * open + 5f * Mathf.Sin(time * 5f);
                    heat = 1.5f * Mathf.Clamp01(left / own.OverheatTime + 0.2f);
                    break;
                case CreatureMode.Pulse:
                    float crouch = Mathf.Clamp01(time / own.Flare.Windup) * (time < own.Flare.Windup ? 1f : 0f);
                    float burst = time > own.Flare.Windup ? Mathf.Exp(-(time - own.Flare.Windup) * 5f) : 0f;
                    offset.y += 0.4f * burst - 0.5f * crouch;
                    offset.x += 0.08f * crouch * Mathf.Sin(time * 70f);
                    heat = 0.4f + 1.6f * Mathf.Max(crouch, burst);
                    break;
                case CreatureMode.Dying:
                    float drop = Mathf.Clamp01(time / 0.9f);
                    open = 1f;
                    offset.y -= 1.3f * drop * drop + 7f * Mathf.SmoothStep(0f, 1f, (time - Tuning.DyingTime + 1.8f) / 1.8f);
                    tilt = new Vector3(4f, 0f, -11f) * (drop * drop);
                    nod = 25f * drop;
                    heat = 1f - drop;
                    break;
            }

            trunk.localPosition = CreatureBody.Of(CreatureKind.Kilnhorn).Centre + offset;
            trunk.localRotation = Quaternion.Euler(tilt);
            head.localRotation = Quaternion.Euler(nod, 0f, 0f);
            for (int i = 0; i < 2; i++)
            {
                shutters[i].localRotation = Quaternion.Euler(0f, i == 0 ? 180f : 0f, -105f * open);
                Glow(vents[i], Color.Lerp(Heat, Angry, heat - 0.5f), 3f * heat);
            }

            for (int i = 0; i < legs.Length; i++)
            {
                legs[i].Pose(stride, Moving, i == 0 ? new Vector3(0f, 0.9f, 0.5f) * paw : Vector3.zero);
            }

            Warn(lane, state.Mode == CreatureMode.Charge && CreatureMotor.IsWindingUp(state, Tuning));
        }
    }

    /// <summary>The meshes that only Kilnhorns use.</summary>
    public sealed class KilnhornMeshes
    {
        internal KilnhornMeshes(CreatureMeshes shared)
        {
            var trunk = new FacetMesh();
            trunk.Ball(Vector3.zero, new Vector3(1.8f, 1.75f, 3.3f), 9, 12);
            trunk.Ball(new Vector3(0f, 0.1f, 1.5f), new Vector3(1.95f, 1.7f, 1.6f));
            Trunk = shared.Keep(trunk, "Kilnhorn trunk");

            // Two rows of roof slates. The gap between them is where the core sits.
            var plates = new FacetMesh();
            plates.Plate(Vector3.zero, 3.2f, 1.9f, new Vector2(1.3f, 1.35f), new Vector2(2.1f, 2.05f), 100f);
            plates.Plate(Vector3.zero, 2.2f, 0.7f, new Vector2(1.95f, 1.85f), new Vector2(2.3f, 2.15f), 100f);
            plates.Plate(Vector3.zero, -1.8f, -3f, new Vector2(1.75f, 1.65f), new Vector2(1.75f, 1.6f), 100f);
            plates.Plate(Vector3.zero, -2.6f, -3.8f, new Vector2(1.4f, 1.3f), new Vector2(1.15f, 1.1f), 100f);
            Plates = shared.Keep(plates, "Kilnhorn plates");

            var ribs = new FacetMesh();
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    float z = 0.5f - i * 0.72f;
                    ribs.Tube(new Vector3(side * 1.1f, 1.45f, z), new Vector3(side * 1.95f, 0.3f, z), 0.13f, 0.17f, 5);
                    ribs.Tube(new Vector3(side * 1.95f, 0.3f, z), new Vector3(side * 1.45f, -1.1f, z - 0.1f), 0.17f, 0.05f, 5);
                }
            }

            Ribs = shared.Keep(ribs, "Kilnhorn ribs");

            var head = new FacetMesh();
            head.Loft(new[] { new Vector3(0f, 0.1f, -0.5f), new Vector3(0f, 0f, 0.5f), new Vector3(0f, -0.25f, 1.5f), new Vector3(0f, -0.5f, 2.1f) },
                new[] { new Vector2(1.25f, 1.15f), new Vector2(1.1f, 1f), new Vector2(0.8f, 0.7f), new Vector2(0.45f, 0.35f) }, 9);
            Head = shared.Keep(head, "Kilnhorn head");

            // A broad brow that ends in one blunt, upturned prow.
            var ram = new FacetMesh();
            ram.Loft(new[] { new Vector3(0f, 0.75f, -0.1f), new Vector3(0f, 0.55f, 1.2f), new Vector3(0f, 0.3f, 2.3f), new Vector3(0f, 0.85f, 3f), new Vector3(0f, 1.6f, 3.2f) },
                new[] { new Vector2(0.9f, 0.3f), new Vector2(1.05f, 0.45f), new Vector2(0.75f, 0.5f), new Vector2(0.5f, 0.36f), new Vector2(0.14f, 0.1f) }, 8);
            for (int side = -1; side <= 1; side += 2)
            {
                ram.Tube(new Vector3(side * 0.85f, 0.5f, 1.1f), new Vector3(side * 1.55f, 0.1f, 1.9f), 0.32f, 0.07f, 6);
            }

            Ram = shared.Keep(ram, "Kilnhorn ram");

            // Runs from its hinge to the middle of the back. The other side is the same one, turned around.
            var shutter = new FacetMesh();
            for (int i = 0; i < 3; i++)
            {
                float z = -0.95f + i * 0.95f;
                shutter.Loft(new[] { new Vector3(0.1f, -0.15f, z), new Vector3(-0.12f, 0.85f, z), new Vector3(-0.98f, 1.5f, z) },
                    new[] { new Vector2(0.52f, 0.1f), new Vector2(0.56f, 0.13f), new Vector2(0.5f, 0.07f) }, 6);
            }

            Shutter = shared.Keep(shutter, "Kilnhorn shutter");

            var vent = new FacetMesh();
            for (int i = 0; i < 3; i++)
            {
                vent.Ball(new Vector3(0f, 0f, 0.14f - i * 0.72f), new Vector3(0.1f, 0.5f, 0.2f), 4, 6);
            }

            Vent = shared.Keep(vent, "Kilnhorn vent");

            // Two lines along the street, and arrows between them.
            var lane = new FacetMesh();
            const float length = 18f;
            const float half = 2.6f;
            for (int side = -1; side <= 1; side += 2)
            {
                lane.Floor(new Vector3(side * half, 0f, 4f), new Vector3(side * half, 0f, length), 0.14f);
            }

            for (float z = 6f; z < length; z += 3.5f)
            {
                lane.Floor(new Vector3(-1.1f, 0f, z), new Vector3(0f, 0f, z + 1.1f), 0.16f);
                lane.Floor(new Vector3(1.1f, 0f, z), new Vector3(0f, 0f, z + 1.1f), 0.16f);
            }

            Lane = shared.Keep(lane, "Charge warning");
        }

        public Mesh Trunk { get; }
        public Mesh Plates { get; }
        public Mesh Ribs { get; }
        public Mesh Head { get; }
        public Mesh Ram { get; }
        public Mesh Shutter { get; }
        public Mesh Vent { get; }
        public Mesh Lane { get; }
    }
}
