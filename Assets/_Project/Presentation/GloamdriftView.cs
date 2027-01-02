using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>A Gloamdrift: a tiered bell that floats over the streets, with three lanterns on long tethers.</summary>
    public sealed class GloamdriftView : CreatureView
    {
        private const int Fins = 6;

        private readonly Transform[] fins = new Transform[Fins];
        private readonly Transform[] tethers = new Transform[3];
        private readonly Transform[] lanterns = new Transform[3];
        private CreatureBody body;
        private Transform bell;
        private Transform crown;

        protected override void Build()
        {
            body = CreatureBody.Of(CreatureKind.Gloamdrift);
            GloamdriftMeshes own = Meshes.Gloamdrift;
            bell = Part("Bell", transform, own.Bell, Meshes.Hide, body.Centre);
            Part("Tiers", bell, own.Tiers, Meshes.Slate, Vector3.zero);
            crown = Part("Crown", bell, own.Crown, Meshes.Bone, Vector3.zero);
            for (int i = 0; i < Fins; i++)
            {
                fins[i] = Part("Fin", bell, own.Fin, Meshes.Hide, Quaternion.Euler(0f, i * 360f / Fins, 0f) * new Vector3(0f, -0.9f, 1.9f));
            }

            for (int i = 0; i < 3; i++)
            {
                tethers[i] = Part("Tether", transform, own.Tether, Meshes.Bone, Vector3.zero);
                lanterns[i] = Part("Lantern", transform, own.Cage, Meshes.Bone, body.Embers[i]);
                AddEmber(lanterns[i], Vector3.zero);
            }
        }

        protected override bool Powers(in CreatureState state, int ember) => state.Mode is CreatureMode.Spiral or CreatureMode.Pulse;

        protected override void Pose(in CreatureState state, float stride)
        {
            float time = state.ModeTime;
            float clock = Time.time + Creature.Id * 1.7f;
            Vector3 offset = new(0.15f * Mathf.Sin(clock * 0.5f), 0.2f * Mathf.Sin(clock * 0.9f), 0f);
            Vector3 tilt = new(7f * Moving + 2f * Mathf.Sin(clock * 0.7f), 0f, 3f * Mathf.Sin(clock * 0.6f));
            float squeeze = 0.03f * Mathf.Sin(clock * 1.8f);
            float flap = 14f * Mathf.Sin(clock * 1.8f);
            float spin = clock * 12f;
            float sway = 0.12f;
            switch (state.Mode)
            {
                case CreatureMode.Spiral:
                    // Draws itself together, then opens and spins with the bolts.
                    bool fires = !CreatureMotor.IsWindingUp(state, Tuning);
                    float drawn = Mathf.SmoothStep(0f, 1f, time / Tuning.Gloamdrift.SpiralWindup);
                    squeeze = fires ? 0.1f : -0.16f * drawn;
                    flap = fires ? -35f : 45f * drawn;
                    spin += fires ? (time - Tuning.Gloamdrift.SpiralWindup) * Tuning.Gloamdrift.SpiralStep / Tuning.Gloamdrift.SpiralInterval : 0f;
                    offset.y += fires ? 0.3f : 0.5f * drawn;
                    break;
                case CreatureMode.Pulse:
                    PulseTuning pulse = Tuning.Gloamdrift.Pulse;
                    float crouch = time < pulse.Windup ? Mathf.Clamp01(time / pulse.Windup) : 0f;
                    float burst = time > pulse.Windup ? Mathf.Exp(-(time - pulse.Windup) * 5f) : 0f;
                    squeeze = 0.22f * burst - 0.18f * crouch;
                    offset.x += 0.1f * crouch * Mathf.Sin(time * 70f);
                    flap = 50f * crouch - 40f * burst;
                    break;
                case CreatureMode.Stagger:
                    float shaken = 1f - Mathf.SmoothStep(0f, 1f, time / Tuning.Gloamdrift.StaggerTime);
                    offset.y -= 0.8f * shaken;
                    tilt.z += 16f * shaken * Mathf.Sin(time * 9f);
                    sway += 0.5f * shaken;
                    break;
                case CreatureMode.Dying:
                    float dying = Mathf.Clamp01(time / 1f);
                    tilt = new Vector3(20f, 0f, 35f) * dying;
                    squeeze = -0.3f * dying;
                    flap = 60f * dying;
                    sway = 0f;
                    offset.y -= 6f * Mathf.SmoothStep(0f, 1f, (time - Tuning.DyingTime + 1.8f) / 1.8f);
                    break;
            }

            bell.localPosition = body.Centre + offset + Vector3.down * state.Drop;
            bell.localRotation = Quaternion.Euler(tilt);
            bell.localScale = new Vector3(1f + squeeze, 1f - 0.6f * squeeze, 1f + squeeze);
            crown.localRotation = Quaternion.Euler(0f, spin, 0f);
            for (int i = 0; i < Fins; i++)
            {
                fins[i].localRotation = Quaternion.Euler(0f, i * 360f / Fins, 0f) * Quaternion.Euler(35f + flap + 8f * Mathf.Sin(clock * 1.8f - i), 0f, 0f);
            }

            for (int i = 0; i < 3; i++)
            {
                Vector3 swing = new(Mathf.Sin(clock * 1.1f + i * 2f), 0.3f * Mathf.Sin(clock * 0.9f + i), Mathf.Cos(clock * 0.8f + i * 2f));
                Vector3 place = body.Embers[i] + swing * sway;
                place.y = Mathf.Max(place.y - state.Drop, 0.6f + Mathf.Min(0f, offset.y + 1f));
                Vector3 root = new(body.Embers[i].x * 0.5f, -1.6f, body.Embers[i].z * 0.5f);
                lanterns[i].localPosition = place;
                Stretch(tethers[i], transform.InverseTransformPoint(bell.TransformPoint(root)), place + Vector3.up * 1f, 1f);
            }
        }
    }

    /// <summary>The meshes that only Gloamdrifts use.</summary>
    public sealed class GloamdriftMeshes
    {
        internal GloamdriftMeshes(CreatureMeshes shared)
        {
            var bell = new FacetMesh();
            bell.Loft(new[] { Vector3.up * 2f, Vector3.up * 1.6f, Vector3.up * 0.4f, Vector3.down * 1.1f, Vector3.down * 1.7f },
                new[] { Vector2.one * 0.3f, Vector2.one * 1.1f, Vector2.one * 1.95f, Vector2.one * 2.1f, Vector2.one * 1.2f }, 12);
            Bell = shared.Keep(bell, "Gloamdrift bell");

            // Slate rings like the roof of a bell tower.
            var tiers = new FacetMesh();
            for (int i = 0; i < 3; i++)
            {
                float y = 1.9f - i * 0.95f;
                float top = new[] { 0.5f, 1.35f, 1.95f }[i];
                tiers.Tube(new Vector3(0f, y, 0f), new Vector3(0f, y - 0.85f, 0f), top, top + 0.75f, 12);
            }

            Tiers = shared.Keep(tiers, "Gloamdrift tiers");

            // Hooked spines around the top. They show how fast it spins.
            var crown = new FacetMesh();
            for (int i = 0; i < 5; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 72f, 0f);
                crown.Tube(turn * new Vector3(0f, 1.7f, 0.4f), turn * new Vector3(0.3f, 2.6f, 1.2f), 0.2f, 0.12f, 5);
                crown.Tube(turn * new Vector3(0.3f, 2.6f, 1.2f), turn * new Vector3(1f, 2.9f, 1.3f), 0.12f, 0.02f, 5);
            }

            Crown = shared.Keep(crown, "Gloamdrift crown");

            // A thin sail that hangs from the edge of the bell.
            var fin = new FacetMesh();
            fin.Loft(new[] { Vector3.zero, new Vector3(0f, -0.9f, 0.5f), new Vector3(0f, -2.1f, 0.4f), new Vector3(0f, -3f, 0f) },
                new[] { new Vector2(0.7f, 0.1f), new Vector2(0.85f, 0.08f), new Vector2(0.45f, 0.06f), new Vector2(0.04f, 0.03f) }, 6);
            Fin = shared.Keep(fin, "Gloamdrift fin");

            var tether = new FacetMesh();
            tether.Tube(Vector3.zero, Vector3.forward, 0.09f, 0.06f, 5);
            Tether = shared.Keep(tether, "Gloamdrift tether");

            var cage = new FacetMesh();
            for (int i = 0; i < 4; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 90f + 45f, 0f);
                cage.Tube(Vector3.up * 1.15f, turn * new Vector3(0f, 0.45f, 0.95f), 0.1f, 0.1f, 5);
                cage.Tube(turn * new Vector3(0f, 0.45f, 0.95f), turn * new Vector3(0f, -0.5f, 0.85f), 0.1f, 0.08f, 5);
                cage.Tube(turn * new Vector3(0f, -0.5f, 0.85f), Vector3.down * 1.2f, 0.08f, 0.04f, 5);
            }

            Cage = shared.Keep(cage, "Gloamdrift lantern");
        }

        public Mesh Bell { get; }
        public Mesh Tiers { get; }
        public Mesh Crown { get; }
        public Mesh Fin { get; }
        public Mesh Tether { get; }
        public Mesh Cage { get; }
    }
}
