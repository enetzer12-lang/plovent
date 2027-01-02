using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>A Wickstrider: a narrow, hooded body on three stilts, with one long arm that it folds on its back.</summary>
    public sealed class WickstriderView : CreatureView
    {
        private const float StrideLength = 7f;
        private const float StancePart = 0.68f;
        private const float StepHeight = 2f;
        private const float StabHeight = 7f;
        private const int Rear = 2;

        private static readonly Vector3 Shoulder = new(0f, 17.3f, 0f);
        private static readonly Vector3 RearKnee = new(0f, 8.7f, -1.5f);

        private readonly Transform[] thighs = new Transform[3];
        private readonly Transform[] shins = new Transform[3];
        private readonly Transform[] feet = new Transform[3];
        private CreatureBody body;
        private Transform trunk;
        private Transform hood;
        private Transform arm;
        private Transform target;
        private Transform reach;
        private float stabbing;

        protected override void Build()
        {
            body = CreatureBody.Of(CreatureKind.Wickstrider);
            WickstriderMeshes own = Meshes.Wickstrider;
            trunk = Part("Trunk", transform, null, null, body.Centre);
            Part("Robe", trunk, own.Robe, Meshes.Hide, Vector3.zero);
            Part("Slates", trunk, own.Slates, Meshes.Slate, Vector3.zero);
            hood = Part("Hood", trunk, own.Hood, Meshes.Bone, body.Embers[CreatureBody.Crown] - body.Centre + Vector3.up * 1.1f);
            for (int i = 0; i < 3; i++)
            {
                thighs[i] = Part("Thigh", transform, own.Stilt, Meshes.Hide, Vector3.zero);
                shins[i] = Part("Shin", transform, own.Stilt, Meshes.Slate, Vector3.zero);
                feet[i] = Part("Foot", transform, own.Spike, Meshes.Bone, Vector3.zero);
            }

            // In the order of the rules: both knees, then the crown.
            AddEmber(transform, body.Embers[CreatureBody.LeftKnee]);
            AddEmber(transform, body.Embers[CreatureBody.RightKnee]);
            AddEmber(trunk, body.Embers[CreatureBody.Crown] - body.Centre);
            arm = Part("Arm", transform, own.Arm, Meshes.Bone, Shoulder);
            target = Part("Stab warning", transform, Meshes.WarningRing, Meshes.Glow, Vector3.zero);
            target.localScale = Vector3.one * Tuning.Wickstrider.StabRadius;
            reach = Part("Sweep warning", transform, Meshes.WarningRing, Meshes.Glow, Vector3.zero);
            reach.localScale = Vector3.one * Tuning.Wickstrider.SweepRange;
        }

        protected override bool Powers(in CreatureState state, int ember)
        {
            return state.Mode == CreatureMode.Stab && ember == StabbingLeg(state);
        }

        protected override void Pose(in CreatureState state, float stride)
        {
            float time = state.ModeTime;
            float breath = Mathf.Sin(Time.time * 0.9f + Creature.Id * 2f);
            float step = stride / StrideLength * 2f * Mathf.PI;
            WickstriderTuning own = Tuning.Wickstrider;
            Vector3 offset = new(0.25f * Moving * Mathf.Sin(step), 0.1f * breath + 0.15f * Moving * Mathf.Cos(step * 2f), 0f);
            Vector3 tilt = new(4f * Moving + 1.5f * breath, 0f, 3f * Moving * Mathf.Sin(step));
            float lifted = state.Mode is CreatureMode.Fallen or CreatureMode.Dying ? 1f : 0f;
            stabbing = 0f;
            switch (state.Mode)
            {
                case CreatureMode.Stab:
                    float raise = Mathf.SmoothStep(0f, 1f, time / (own.StabWindup - 0.14f));
                    float thrust = Mathf.Clamp01((time - own.StabWindup + 0.14f) / 0.14f);
                    stabbing = time < own.StabWindup ? raise : 1f - Mathf.SmoothStep(0f, 1f, (time - own.StabWindup - 0.15f) / 0.3f);
                    tilt.x += -8f * raise * (1f - thrust) + 10f * thrust * stabbing;
                    break;
                case CreatureMode.Sweep:
                    tilt.x += 8f * Mathf.Clamp01(time / own.SweepWindup);
                    break;
                case CreatureMode.Stagger:
                    float shaken = 1f - Mathf.SmoothStep(0f, 1f, time / Tuning.StaggerTime);
                    offset.y -= 1.2f * shaken;
                    tilt.z += 10f * shaken * Mathf.Sin(time * 8f);
                    break;
                case CreatureMode.Fallen:
                    // Sits slumped on the ground, and trembles before it gets up.
                    float down = Mathf.Clamp01(time / own.FallTime);
                    tilt = new Vector3(14f * down, 0f, 5f * down + 2f * Mathf.Sin(time * 3f));
                    offset.x = own.FallenTime - time < 1.2f ? 0.07f * Mathf.Sin(time * 50f) : 0f;
                    break;
                case CreatureMode.Dying:
                    float dying = Mathf.Clamp01(time / 1.2f);
                    tilt = new Vector3(55f, 0f, 20f) * (dying * dying);
                    offset.y -= 1.2f * dying + 7f * Mathf.SmoothStep(0f, 1f, (time - Tuning.DyingTime + 1.8f) / 1.8f);
                    break;
            }

            trunk.localPosition = body.Centre + offset + Vector3.down * state.Drop;
            trunk.localRotation = Quaternion.Euler(tilt);
            hood.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -100f, lifted), 0f, 0f);
            for (int i = 0; i < 3; i++)
            {
                PoseLeg(i, state, stride);
            }

            PoseArm(state, breath);
            Warn(target, state.Mode == CreatureMode.Stab && CreatureMotor.IsWindingUp(state, Tuning));
            target.position = state.Target + Vector3.down * 0.85f;
            Warn(reach, state.Mode == CreatureMode.Sweep && CreatureMotor.IsWindingUp(state, Tuning));
            reach.localPosition = Vector3.up * own.SweepLow;
        }

        /// <summary>The front leg on the side of the target, as long as its knee burns. Otherwise the other one.</summary>
        private static int StabbingLeg(in CreatureState state)
        {
            int leg = state.ToLocal(state.Target).x < 0f ? CreatureBody.LeftKnee : CreatureBody.RightKnee;
            return state.Embers[leg] > 0f ? leg : 1 - leg;
        }

        private void PoseLeg(int leg, in CreatureState state, float stride)
        {
            Vector3 knee = leg == Rear ? RearKnee : body.Embers[leg];
            float side = leg == Rear ? 0f : Mathf.Sign(knee.x);
            float phase = Mathf.Repeat(stride / StrideLength + leg / 3f, 1f);
            float half = StancePart * StrideLength * 0.5f;
            float swing = phase < StancePart ? 0f : (phase - StancePart) / (1f - StancePart);

            // A planted foot moves backwards exactly as fast as the body moves forwards.
            float along = phase < StancePart ? Mathf.Lerp(half, -half, phase / StancePart) : Mathf.Lerp(-half, half, Mathf.SmoothStep(0f, 1f, swing));
            Vector3 foot = new(knee.x * 1.15f, Mathf.Sin(swing * Mathf.PI) * StepHeight * Moving, knee.z * 1.3f + along * Mathf.Lerp(0.3f, 1f, Moving));

            // Without knees, the stilts fold out to the front and to the back.
            float folded = Mathf.Clamp01(state.Drop / Tuning.Wickstrider.FallDrop);
            Vector3 foldedKnee = leg == Rear ? new Vector3(0.3f, 4.2f, -3.6f) : new Vector3(side * 2.6f, 4.6f, 2.6f);
            Vector3 foldedFoot = leg == Rear ? new Vector3(0.6f, 0f, -8.5f) : new Vector3(side * 3f, 0f, 7.5f);
            knee = Vector3.Lerp(knee, foldedKnee, folded);
            foot = Vector3.Lerp(foot, foldedFoot, folded);
            if (stabbing > 0f && leg == StabbingLeg(state))
            {
                float thrust = Mathf.Clamp01((state.ModeTime - Tuning.Wickstrider.StabWindup + 0.14f) / 0.14f);
                Vector3 hit = transform.InverseTransformPoint(state.Target + Vector3.down);
                foot = Vector3.Lerp(foot, hit + Vector3.up * (StabHeight * (1f - thrust * thrust)), stabbing);
            }

            Vector3 hip = transform.InverseTransformPoint(trunk.TransformPoint(new Vector3(side * 0.6f, -2f, leg == Rear ? -0.5f : 0.3f)));
            if (hip.y < 0f)
            {
                // Sinking away after death takes the stilts along.
                knee.y += 2f * hip.y;
                foot.y += 2f * hip.y;
            }

            Stretch(thighs[leg], hip, knee, 1f);
            Stretch(shins[leg], knee, foot + Vector3.up * 0.9f, 1f, 0.8f);
            feet[leg].localPosition = foot;
        }

        /// <summary>Folded up behind the back, or stretched out on the way around.</summary>
        private void PoseArm(in CreatureState state, float breath)
        {
            WickstriderTuning own = Tuning.Wickstrider;
            Quaternion rest = Quaternion.Euler(-62f + 4f * breath, 180f, 0f);
            float extended = 0f;
            Quaternion turned = rest;
            if (state.Mode == CreatureMode.Sweep)
            {
                extended = Mathf.SmoothStep(0f, 1f, state.ModeTime / (own.SweepWindup * 0.8f));
                extended *= 1f - Mathf.SmoothStep(0f, 1f, (state.ModeTime - own.SweepWindup - own.SweepDuration - 0.1f) / 0.5f);
                turned = Quaternion.Slerp(rest, Quaternion.Euler(0f, CreatureCombat.SweepAngle(state, Tuning), 0f), extended);
            }

            arm.localPosition = Shoulder + Vector3.down * state.Drop;
            arm.localRotation = turned;
            arm.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.34f, 1f, extended) * own.SweepRange);
            arm.gameObject.SetActive(state.Alive);
        }
    }

    /// <summary>The meshes that only Wickstriders use.</summary>
    public sealed class WickstriderMeshes
    {
        internal WickstriderMeshes(CreatureMeshes shared)
        {
            var robe = new FacetMesh();
            robe.Loft(new[] { new Vector3(0f, -2.6f, 0f), new Vector3(0f, -1.8f, 0f), new Vector3(0f, 0.2f, 0f), new Vector3(0f, 1.8f, 0.1f), new Vector3(0f, 2.9f, 0.25f) },
                new[] { Vector2.one * 0.5f, Vector2.one * 1.05f, Vector2.one * 0.85f, Vector2.one * 0.8f, Vector2.one * 0.35f }, 9);
            Robe = shared.Keep(robe, "Wickstrider robe");

            // Tiers of slate like a spire, each one wider at its lower edge.
            var slates = new FacetMesh();
            for (int i = 0; i < 4; i++)
            {
                float y = 1.3f - i * 1f;
                slates.Tube(new Vector3(0f, y, 0f), new Vector3(0f, y - 1.1f, 0f), 0.8f + i * 0.05f, 1.2f + i * 0.08f, 9);
            }

            Slates = shared.Keep(slates, "Wickstrider slates");

            // Ribs that close like a lid in front of the crown. They turn up around the top.
            var hood = new FacetMesh();
            for (int i = -2; i <= 2; i++)
            {
                float x = i * 0.42f;
                float bulge = 1.25f - 0.12f * i * i;
                hood.Tube(new Vector3(x * 0.3f, 0f, -0.5f), new Vector3(x, -0.3f, bulge - 0.25f), 0.16f, 0.2f, 5);
                hood.Tube(new Vector3(x, -0.3f, bulge - 0.25f), new Vector3(x, -1.5f, bulge), 0.2f, 0.17f, 5);
                hood.Tube(new Vector3(x, -1.5f, bulge), new Vector3(x * 0.5f, -2.3f, bulge - 0.45f), 0.17f, 0.04f, 5);
            }

            hood.Tube(new Vector3(0f, -0.1f, -0.4f), new Vector3(0f, 2f, -1.1f), 0.38f, 0.03f, 6);
            Hood = shared.Keep(hood, "Wickstrider hood");

            var stilt = new FacetMesh();
            stilt.Loft(new[] { Vector3.zero, Vector3.forward * 0.12f, Vector3.forward * 0.88f, Vector3.forward },
                new[] { Vector2.one * 0.2f, Vector2.one * 0.3f, Vector2.one * 0.2f, Vector2.one * 0.3f }, 6);
            Stilt = shared.Keep(stilt, "Wickstrider stilt");

            var spike = new FacetMesh();
            spike.Loft(new[] { Vector3.zero, Vector3.up * 0.7f, Vector3.up * 1.3f }, new[] { Vector2.one * 0.06f, Vector2.one * 0.42f, Vector2.one * 0.26f }, 6);
            Spike = shared.Keep(spike, "Wickstrider foot");

            // 1 m long, and drawn as long as the rules say.
            var arm = new FacetMesh();
            arm.Loft(new[] { Vector3.zero, Vector3.forward * 0.3f, Vector3.forward * 0.55f, Vector3.forward * 0.85f, Vector3.forward },
                new[] { Vector2.one * 0.35f, Vector2.one * 0.22f, Vector2.one * 0.34f, new Vector2(0.12f, 0.62f), new Vector2(0.03f, 0.1f) }, 7);
            Arm = shared.Keep(arm, "Wickstrider arm");
        }

        public Mesh Robe { get; }
        public Mesh Slates { get; }
        public Mesh Hood { get; }
        public Mesh Stilt { get; }
        public Mesh Spike { get; }
        public Mesh Arm { get; }
    }
}
