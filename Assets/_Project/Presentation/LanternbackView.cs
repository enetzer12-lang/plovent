using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>A lanternback: a slate-plated body on four long legs that carries three glowing embers.</summary>
    public sealed class LanternbackView : CreatureView
    {
        private const float HipHeight = 7.2f;
        private const float StrideLength = 6f;

        private static readonly Vector3 TailTip = new(0f, -1.1f, -4f);

        private readonly CreatureLeg[] legs = new CreatureLeg[4];
        private Transform trunk;
        private Transform neck;
        private Transform tail;
        private Transform warning;

        protected override void Build()
        {
            trunk = Part("Trunk", transform, null, null, CreatureShape.BodyCentre);
            Part("Hide", trunk, Meshes.Trunk, Meshes.Hide, Vector3.zero);
            Part("Shell", trunk, Meshes.Shell, Meshes.Slate, Vector3.zero);
            Part("Cradles", trunk, Meshes.Cradles, Meshes.Bone, Vector3.zero);
            neck = Part("Neck", trunk, Meshes.Neck, Meshes.Hide, CreatureShape.NeckBase - CreatureShape.BodyCentre);
            Part("Crest", neck, Meshes.Crest, Meshes.Bone, Vector3.zero);
            tail = Part("Tail", trunk, Meshes.Tail, Meshes.Hide, new Vector3(0f, -0.3f, -3f));
            for (int i = 0; i < CreatureShape.Embers.Length; i++)
            {
                AddEmber(trunk, CreatureShape.Embers[i] - CreatureShape.BodyCentre);
            }

            // Walking order: each foot lifts a quarter of a stride after the one before it.
            for (int i = 0; i < legs.Length; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                bool front = i < 2;
                legs[i] = new CreatureLeg(transform, trunk, Meshes, new Vector3(side * 1.55f, HipHeight - CreatureShape.BodyHeight, front ? 1.9f : -1.9f),
                    (front ? 0.25f : 0f) + (side > 0f ? 0.5f : 0f), StrideLength);
            }

            warning = Part("Stomp warning", transform, Meshes.WarningRing, Meshes.Glow, Vector3.up * 0.12f);
            warning.localScale = Vector3.one * Tuning.StompRange;
        }

        protected override void Pose(in CreatureState state, float stride)
        {
            PoseBody(state, stride, out float frontLift);
            foreach (CreatureLeg leg in legs)
            {
                leg.Pose(stride, Moving, leg.IsFront ? new Vector3(0f, 3.4f, 1.2f) * frontLift : Vector3.zero);
            }

            Warn(warning, state.Mode == CreatureMode.Stomp && CreatureMotor.IsWindingUp(state, Tuning));
        }

        /// <summary>The ember that powers an attack gives it away.</summary>
        protected override bool Powers(in CreatureState state, int ember)
        {
            return (state.Mode == CreatureMode.Spit && ember == CreatureShape.ThroatEmber)
                || (state.Mode == CreatureMode.Pulse && ember == CreatureShape.BackEmber);
        }

        /// <summary>Everything the body shows comes from the mode and the time spent in it.</summary>
        private void PoseBody(in CreatureState state, float stride, out float frontLift)
        {
            float time = state.ModeTime;
            float breath = Mathf.Sin(Time.time * 1.3f + Creature.Id * 2f);
            float step = stride / StrideLength * 2f * Mathf.PI;
            Vector3 offset = Vector3.up * (0.06f * breath + 0.12f * Moving * Mathf.Cos(step * 2f));
            Vector3 tilt = new(0f, 0f, 1.6f * Moving * Mathf.Sin(step));
            Vector3 neckTurn = new(2f * breath + 4f * Moving * Mathf.Sin(step * 2f), 6f * Mathf.Sin(Time.time * 0.6f + Creature.Id), 0f);
            float neckReach = 0f;
            float tailReach = 0f;
            frontLift = 0f;
            switch (state.Mode)
            {
                case CreatureMode.Stomp:
                    float rise = Mathf.SmoothStep(0f, 1f, time / (Tuning.StompWindup * 0.75f));
                    float fall = Mathf.Clamp01((time - Tuning.StompWindup + 0.12f) / 0.12f);
                    frontLift = rise * (1f - fall * fall);
                    float impact = time > Tuning.StompWindup ? Mathf.Exp(-(time - Tuning.StompWindup) * 5f) : 0f;
                    tilt.x = -20f * frontLift + 6f * impact;
                    offset.y += 1f * frontLift - 1.1f * impact;
                    neckTurn.x = -18f * frontLift + 25f * impact;
                    break;
                case CreatureMode.Snap:
                    // Draws back, strikes at the target, then recovers.
                    float draw = Mathf.SmoothStep(0f, 1f, time / (Tuning.SnapWindup * 0.6f));
                    float strike = Mathf.Clamp01((time - Tuning.SnapWindup + 0.09f) / 0.09f);
                    float settle = Mathf.SmoothStep(0f, 1f, (time - Tuning.SnapWindup - 0.12f) / 0.4f);
                    bool withTail = state.ToLocal(state.Target).z < 0f;
                    (withTail ? ref tailReach : ref neckReach) = (strike - 0.35f * draw * (1f - strike)) * (1f - settle);
                    offset += transform.InverseTransformDirection(Flat(state.Target - state.Position).normalized)
                        * ((1.6f * strike - 0.5f * draw) * (1f - settle));
                    break;
                case CreatureMode.Pulse:
                    // Crouches, shivers and bursts upright.
                    float crouch = Mathf.Clamp01(time / Tuning.PulseWindup) * (time < Tuning.PulseWindup ? 1f : 0f);
                    float burst = time > Tuning.PulseWindup ? Mathf.Exp(-(time - Tuning.PulseWindup) * 5f) : 0f;
                    offset.y += 0.7f * burst - 0.9f * crouch;
                    offset.x += 0.1f * crouch * Mathf.Sin(time * 70f);
                    neckTurn.x = 20f * crouch - 25f * burst;
                    break;
                case CreatureMode.Spit:
                    // Follows the target with its head, and recoils with every shot.
                    float aim = Mathf.SmoothStep(0f, 1f, time / (Tuning.SpitWindup * 0.7f));
                    float sinceShot = time - Tuning.SpitWindup;
                    float end = Tuning.SpitShots * Tuning.SpitInterval;
                    float recoil = sinceShot > 0f && sinceShot < end ? Mathf.Exp(-Mathf.Repeat(sinceShot, Tuning.SpitInterval) * 14f) : 0f;
                    neckReach = (0.5f * aim - 0.25f * recoil) * (1f - Mathf.Clamp01((sinceShot - end) / 0.2f));
                    offset.y -= 0.3f * aim + 0.2f * recoil;
                    break;
                case CreatureMode.Stagger:
                    float shaken = 1f - Mathf.SmoothStep(0f, 1f, time / Tuning.StaggerTime);
                    offset.y -= 1.5f * shaken;
                    tilt.z += 9f * shaken * Mathf.Sin(time * 11f);
                    neckTurn.x = 35f * shaken;
                    break;
                case CreatureMode.Dying:
                    // Folds onto the street, lies still and then sinks away.
                    float drop = Mathf.Clamp01(time / 1.3f);
                    offset.y -= 5.3f * drop * drop;
                    offset.y -= 6f * Mathf.SmoothStep(0f, 1f, (time - Tuning.DyingTime + 1.8f) / 1.8f);
                    tilt = new Vector3(5f, 0f, 14f) * (drop * drop);
                    neckTurn = new Vector3(50f * drop, 20f * drop, 0f);
                    break;
            }

            trunk.localPosition = CreatureShape.BodyCentre + offset;
            trunk.localRotation = Quaternion.Euler(tilt);
            Reach(neck, Quaternion.Euler(neckTurn), CreatureShape.Head - CreatureShape.NeckBase, state.Target, neckReach);
            Reach(tail, Quaternion.Euler(4f * breath, 9f * Mathf.Sin(step) * Moving + 7f * breath, 0f), TailTip, state.Target, tailReach);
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
    }
}
