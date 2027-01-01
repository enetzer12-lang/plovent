using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>Draws one lanternback: a slate-plated body on four long legs that carries three glowing embers.</summary>
    public sealed class CreatureView : MonoBehaviour
    {
        private const float UpperLeg = 4.4f;
        private const float LowerLeg = 4.4f;
        private const float HipHeight = 7.2f;
        private const float StrideLength = 6f;
        private const float StancePart = 0.7f;
        private const float StepHeight = 1.3f;

        private static readonly Vector3 TailTip = new(0f, -1.1f, -4f);

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Calm = new(0.1f, 0.85f, 1f);
        private static readonly Color Angry = new(1f, 0.12f, 0.2f);

        private sealed class Leg
        {
            public Vector3 Hip;
            public float Offset;
            public Transform Upper;
            public Transform Lower;
            public Transform Foot;
        }

        private readonly Leg[] legs = new Leg[4];
        private readonly Renderer[] embers = new Renderer[3];
        private readonly float[] flash = new float[3];
        private SimulatedCreature creature;
        private CreatureSimulation simulation;
        private CreatureTuning tuning;
        private CreatureMeshes meshes;
        private Transform trunk;
        private Transform neck;
        private Transform tail;
        private Transform warning;
        private MaterialPropertyBlock glow;
        private float moving;

        public void Bind(SimulatedCreature ownCreature, CreatureSimulation ownSimulation, CreatureMeshes sharedMeshes)
        {
            creature = ownCreature;
            simulation = ownSimulation;
            tuning = ownSimulation.Tuning;
            meshes = sharedMeshes;
            glow = new MaterialPropertyBlock();
            Build();
            LateUpdate();
        }

        /// <summary>Lights up the weak point that was just hit.</summary>
        public void Flash(Vector3 position)
        {
            int nearest = 0;
            for (int i = 1; i < embers.Length; i++)
            {
                if ((embers[i].transform.position - position).sqrMagnitude
                    < (embers[nearest].transform.position - position).sqrMagnitude)
                {
                    nearest = i;
                }
            }

            flash[nearest] = 1f;
        }

        private void Build()
        {
            trunk = Part("Trunk", transform, null, null, CreatureShape.BodyCentre);
            Part("Hide", trunk, meshes.Trunk, meshes.Hide, Vector3.zero);
            Part("Shell", trunk, meshes.Shell, meshes.Slate, Vector3.zero);
            Part("Cradles", trunk, meshes.Cradles, meshes.Bone, Vector3.zero);
            neck = Part("Neck", trunk, meshes.Neck, meshes.Hide, CreatureShape.NeckBase - CreatureShape.BodyCentre);
            Part("Crest", neck, meshes.Crest, meshes.Bone, Vector3.zero);
            tail = Part("Tail", trunk, meshes.Tail, meshes.Hide, new Vector3(0f, -0.3f, -3f));
            for (int i = 0; i < embers.Length; i++)
            {
                embers[i] = Part("Ember", trunk, meshes.Ember, meshes.Glow, CreatureShape.Embers[i] - CreatureShape.BodyCentre)
                    .GetComponent<Renderer>();
            }

            // Walking order: each foot lifts a quarter of a stride after the one before it.
            for (int i = 0; i < legs.Length; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                bool front = i < 2;
                legs[i] = new Leg
                {
                    Hip = new Vector3(side * 1.55f, HipHeight - CreatureShape.BodyHeight, front ? 1.9f : -1.9f),
                    Offset = (front ? 0.25f : 0f) + (side > 0f ? 0.5f : 0f),
                    Upper = Part("Thigh", transform, meshes.UpperLeg, meshes.Hide, Vector3.zero),
                    Lower = Part("Shin", transform, meshes.LowerLeg, meshes.Slate, Vector3.zero),
                    Foot = Part("Foot", transform, meshes.Foot, meshes.Bone, Vector3.zero),
                };
            }

            warning = Part("Stomp warning", transform, meshes.WarningRing, meshes.Glow, Vector3.up * 0.12f);
            warning.localScale = Vector3.one * tuning.StompRange;
        }

        private static Transform Part(string name, Transform parent, Mesh mesh, Material material, Vector3 position)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            if (mesh != null)
            {
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            return part.transform;
        }

        private void LateUpdate()
        {
            if (creature == null)
            {
                return;
            }

            CreatureState state = creature.Current;
            if (state.Mode == CreatureMode.Dead)
            {
                gameObject.SetActive(false);
                return;
            }

            float blend = simulation.DrawBlend;
            transform.SetPositionAndRotation(creature.DrawnPosition(blend), creature.DrawnRotation(blend));
            float pace = (creature.Current.Stride - creature.Previous.Stride) / Time.fixedDeltaTime;
            moving = Mathf.Lerp(moving, Mathf.Clamp01(pace / 2f), 1f - Mathf.Exp(-8f * Time.deltaTime));
            float stride = Mathf.Lerp(creature.Previous.Stride, creature.Current.Stride, blend);

            PoseBody(state, stride, out float frontLift);
            foreach (Leg leg in legs)
            {
                PoseLeg(leg, stride, frontLift);
            }

            DrawEmbers(state);
            bool warns = state.Mode == CreatureMode.Stomp && state.ModeTime < tuning.StompWindup;
            warning.gameObject.SetActive(warns);
            Glow(warning.GetComponent<Renderer>(), Angry, 3f);
        }

        /// <summary>Everything the body shows comes from the mode and the time spent in it.</summary>
        private void PoseBody(in CreatureState state, float stride, out float frontLift)
        {
            float time = state.ModeTime;
            float breath = Mathf.Sin(Time.time * 1.3f + creature.Id * 2f);
            float step = stride / StrideLength * 2f * Mathf.PI;
            Vector3 offset = Vector3.up * (0.06f * breath + 0.12f * moving * Mathf.Cos(step * 2f));
            Vector3 tilt = new(0f, 0f, 1.6f * moving * Mathf.Sin(step));
            Vector3 neckTurn = new(2f * breath + 4f * moving * Mathf.Sin(step * 2f), 6f * Mathf.Sin(Time.time * 0.6f + creature.Id), 0f);
            float neckReach = 0f;
            float tailReach = 0f;
            frontLift = 0f;
            switch (state.Mode)
            {
                case CreatureMode.Stomp:
                    float rise = Mathf.SmoothStep(0f, 1f, time / (tuning.StompWindup * 0.75f));
                    float fall = Mathf.Clamp01((time - tuning.StompWindup + 0.12f) / 0.12f);
                    frontLift = rise * (1f - fall * fall);
                    float impact = time > tuning.StompWindup ? Mathf.Exp(-(time - tuning.StompWindup) * 5f) : 0f;
                    tilt.x = -20f * frontLift + 6f * impact;
                    offset.y += 1f * frontLift - 1.1f * impact;
                    neckTurn.x = -18f * frontLift + 25f * impact;
                    break;
                case CreatureMode.Snap:
                    // Draws back, strikes at the target, then recovers.
                    float draw = Mathf.SmoothStep(0f, 1f, time / (tuning.SnapWindup * 0.6f));
                    float strike = Mathf.Clamp01((time - tuning.SnapWindup + 0.09f) / 0.09f);
                    float settle = Mathf.SmoothStep(0f, 1f, (time - tuning.SnapWindup - 0.12f) / 0.4f);
                    bool withTail = state.ToLocal(state.Target).z < 0f;
                    (withTail ? ref tailReach : ref neckReach) = (strike - 0.35f * draw * (1f - strike)) * (1f - settle);
                    offset += transform.InverseTransformDirection(Flat(state.Target - state.Position).normalized)
                        * ((1.6f * strike - 0.5f * draw) * (1f - settle));
                    break;
                case CreatureMode.Pulse:
                    // Crouches, shivers and bursts upright.
                    float crouch = Mathf.Clamp01(time / tuning.PulseWindup) * (time < tuning.PulseWindup ? 1f : 0f);
                    float burst = time > tuning.PulseWindup ? Mathf.Exp(-(time - tuning.PulseWindup) * 5f) : 0f;
                    offset.y += 0.7f * burst - 0.9f * crouch;
                    offset.x += 0.1f * crouch * Mathf.Sin(time * 70f);
                    neckTurn.x = 20f * crouch - 25f * burst;
                    break;
                case CreatureMode.Spit:
                    // Follows the target with its head, and recoils with every shot.
                    float aim = Mathf.SmoothStep(0f, 1f, time / (tuning.SpitWindup * 0.7f));
                    float sinceShot = time - tuning.SpitWindup;
                    float end = tuning.SpitShots * tuning.SpitInterval;
                    float recoil = sinceShot > 0f && sinceShot < end ? Mathf.Exp(-Mathf.Repeat(sinceShot, tuning.SpitInterval) * 14f) : 0f;
                    neckReach = (0.5f * aim - 0.25f * recoil) * (1f - Mathf.Clamp01((sinceShot - end) / 0.2f));
                    offset.y -= 0.3f * aim + 0.2f * recoil;
                    break;
                case CreatureMode.Stagger:
                    float shaken = 1f - Mathf.SmoothStep(0f, 1f, time / tuning.StaggerTime);
                    offset.y -= 1.5f * shaken;
                    tilt.z += 9f * shaken * Mathf.Sin(time * 11f);
                    neckTurn.x = 35f * shaken;
                    break;
                case CreatureMode.Dying:
                    // Folds onto the street, lies still and then sinks away.
                    float drop = Mathf.Clamp01(time / 1.3f);
                    offset.y -= 5.3f * drop * drop;
                    offset.y -= 6f * Mathf.SmoothStep(0f, 1f, (time - tuning.DyingTime + 1.8f) / 1.8f);
                    tilt = new Vector3(5f, 0f, 14f) * (drop * drop);
                    neckTurn = new Vector3(50f * drop, 20f * drop, 0f);
                    break;
            }

            trunk.localPosition = CreatureShape.BodyCentre + offset;
            trunk.localRotation = Quaternion.Euler(tilt);
            Reach(neck, Quaternion.Euler(neckTurn), CreatureShape.Head - CreatureShape.NeckBase, state.Target, neckReach);
            Reach(tail, Quaternion.Euler(4f * breath, 9f * Mathf.Sin(step) * moving + 7f * breath, 0f), TailTip, state.Target, tailReach);
        }

        /// <summary>Points the neck or the tail at the target and stretches it. Negative amounts pull it back.</summary>
        private void Reach(Transform part, Quaternion rest, Vector3 tip, Vector3 target, float amount)
        {
            Vector3 way = trunk.InverseTransformPoint(target) - part.localPosition;
            Quaternion aimed = Quaternion.FromToRotation(tip, way);
            part.localRotation = Quaternion.SlerpUnclamped(rest, aimed, amount);
            part.localScale = Vector3.one * (1f + 0.5f * Mathf.Max(0f, amount));
        }

        private static Vector3 Flat(Vector3 vector)
        {
            return new Vector3(vector.x, 0f, vector.z);
        }

        private void PoseLeg(Leg leg, float stride, float frontLift)
        {
            bool front = leg.Hip.z > 0f;
            float phase = Mathf.Repeat(stride / StrideLength + leg.Offset, 1f);
            float reach = StancePart * StrideLength * 0.5f;
            bool planted = phase < StancePart;
            float swing = planted ? 0f : (phase - StancePart) / (1f - StancePart);

            // A planted foot moves backwards exactly as fast as the body moves forwards.
            float along = planted ? Mathf.Lerp(reach, -reach, phase / StancePart) : Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, swing));
            float lift = Mathf.Sin(swing * Mathf.PI) * StepHeight * moving;
            Vector3 foot = new(leg.Hip.x * 1.25f, 0.35f + lift, leg.Hip.z + along * Mathf.Lerp(0.35f, 1f, moving));
            if (front)
            {
                foot += new Vector3(0f, 3.4f, 1.2f) * frontLift;
            }

            Vector3 hip = transform.InverseTransformPoint(trunk.TransformPoint(leg.Hip));
            if (hip.y < 0.5f)
            {
                // Sinking away after death takes the feet along.
                foot.y += hip.y - 0.5f;
            }

            Vector3 way = foot - hip;
            float length = Mathf.Clamp(way.magnitude, 0.5f, UpperLeg + LowerLeg - 0.05f);
            Vector3 direction = way.normalized;
            foot = hip + direction * length;
            float half = (UpperLeg * UpperLeg - LowerLeg * LowerLeg + length * length) / (2f * length);
            float bend = Mathf.Sqrt(Mathf.Max(0f, UpperLeg * UpperLeg - half * half));
            Vector3 outward = new(Mathf.Sign(leg.Hip.x) * 0.35f, 0.3f, front ? 1f : -1f);
            Vector3 knee = hip + direction * half + Vector3.ProjectOnPlane(outward, direction).normalized * bend;

            Stretch(leg.Upper, hip, knee);
            Stretch(leg.Lower, knee, foot);
            leg.Foot.localPosition = foot;
        }

        private static void Stretch(Transform part, Vector3 from, Vector3 to)
        {
            part.localPosition = from;
            part.localRotation = Quaternion.LookRotation(to - from, Vector3.right);
        }

        private void DrawEmbers(in CreatureState state)
        {
            bool windingUp = CreatureMotor.IsWindingUp(state, tuning);
            bool spitting = state.Mode == CreatureMode.Spit;
            for (int i = 0; i < embers.Length; i++)
            {
                float health = state.Embers[i] / tuning.EmberHealth;
                embers[i].enabled = health > 0f;
                flash[i] = Mathf.MoveTowards(flash[i], 0f, Time.deltaTime * 4f);

                // The ember that powers an attack gives it away.
                bool powers = (spitting && i == CreatureShape.ThroatEmber)
                    || (state.Mode == CreatureMode.Pulse && i == CreatureShape.BackEmber);
                float pulse = 1f + 0.18f * Mathf.Sin(Time.time * (windingUp ? 22f : 3f) + i) + (powers ? 0.45f : 0f);
                embers[i].transform.localScale = Vector3.one * (pulse * Mathf.Lerp(0.75f, 1f, health) + 0.35f * flash[i]);
                Color color = Color.Lerp(windingUp || powers ? Angry : Calm, Color.white, flash[i]);
                Glow(embers[i], color, Mathf.Lerp(1.6f, 3.2f, health) + 5f * flash[i]);
            }
        }

        private void Glow(Renderer target, Color color, float strength)
        {
            glow.SetColor(BaseColor, color);
            glow.SetColor(EmissionColor, color.linear * strength);
            target.SetPropertyBlock(glow);
        }
    }
}
