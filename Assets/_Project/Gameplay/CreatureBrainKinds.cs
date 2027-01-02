using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>How the Kilnhorn, the Wickstrider and the Gloamdrift choose their attacks.</summary>
    public sealed partial class CreatureBrain
    {
        private const float StraightOn = 25f;
        private const float ChargeArrived = 1.5f;
        private const float ShortestCharge = 10f;
        private const float ChargeAngle = 35f;

        /// <summary>A player this close gets charged past, whatever the direction of the street.</summary>
        private const float ChargeAnywayRange = 12f;

        // The direction and the rest of the current charge.
        private Vector3 chargeWay;
        private float chargeLeft;

        /// <summary>A Kilnhorn has no quick attack, so staying close to it has to be dangerous in itself.</summary>
        private bool Crowds(in CreatureState present, in PlayerState player)
        {
            return present.Kind == CreatureKind.Kilnhorn
                && CreatureCombat.DistanceTo(present, player) <= tuning.PulseOf(present.Kind).Range * AttackMargin;
        }

        // --- Kilnhorn --------------------------------------------------------------------------------

        private CreatureAttack ChooseForKilnhorn(in CreatureState state, Vector3 toPrey, bool reachable)
        {
            if (heldTime >= tuning.Kilnhorn.Flare.Patience)
            {
                return CreatureAttack.Pulse;
            }

            return reachable && toPrey.magnitude <= tuning.Kilnhorn.ChargeRange && PlanCharge(state, toPrey)
                ? CreatureAttack.Charge
                : CreatureAttack.None;
        }

        /// <summary>It can only charge along the street it stands in, towards the player or at least past them.</summary>
        private bool PlanCharge(in CreatureState state, Vector3 toPrey)
        {
            if (from == to)
            {
                return false;
            }

            float distance = toPrey.magnitude;
            Vector3 link = Flat(paths.Points[to] - paths.Points[from]).normalized;
            bool back = Vector3.Dot(link, toPrey) < 0f;
            if (Vector3.Angle(back ? -link : link, toPrey) > ChargeAngle && distance > ChargeAnywayRange)
            {
                return false;
            }

            chargeLeft = Mathf.Min(distance + tuning.Kilnhorn.ChargeOverrun, tuning.Kilnhorn.ChargeRange);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (back)
                {
                    (from, to) = (to, from);
                    link = -link;
                }

                // It turns while it winds up, but not all the way round.
                bool turns = Vector3.Angle(state.Rotation * Vector3.forward, link) <= gait.TurnRate * tuning.Kilnhorn.ChargeWindup;
                if (turns && RoomAhead(state) >= ShortestCharge)
                {
                    chargeWay = link;
                    return true;
                }

                // A dead end. Next to a player, the other way is better than nothing.
                if (distance > ChargeAnywayRange)
                {
                    return false;
                }

                back = true;
            }

            return false;
        }

        private float RoomAhead(in CreatureState state)
        {
            float room = Flat(paths.Points[to] - state.Position).magnitude;
            int before = from;
            int at = to;
            while (room < chargeLeft && TryStraightOn(before, at, out int next))
            {
                room += Flat(paths.Points[next] - paths.Points[at]).magnitude;
                (before, at) = (at, next);
            }

            return room;
        }

        /// <summary>The next point of the street, if it goes on without a sharp bend.</summary>
        private bool TryStraightOn(int before, int at, out int next)
        {
            next = -1;
            float best = StraightOn;
            Vector3 way = Flat(paths.Points[at] - paths.Points[before]);
            foreach (int candidate in paths.Neighbours(at))
            {
                float bend = Vector3.Angle(way, Flat(paths.Points[candidate] - paths.Points[at]));
                if (candidate != before && bend < best)
                {
                    best = bend;
                    next = candidate;
                }
            }

            return next >= 0;
        }

        /// <returns>The direction to run in, or zero when it has to stop now.</returns>
        private Vector3 ChargeOn(in CreatureState state, SimulatedCreature self, IReadOnlyList<SimulatedCreature> herd, float deltaTime)
        {
            float speed = state.Velocity.magnitude;
            chargeLeft -= speed * deltaTime;
            Vector3 way = Flat(paths.Points[to] - state.Position);
            bool goesOn = TryStraightOn(from, to, out int next);
            if (goesOn && way.magnitude < ChargeArrived)
            {
                (from, to) = (to, next);
                way = Flat(paths.Points[to] - state.Position);
                goesOn = TryStraightOn(from, to, out _);
            }

            const float margin = 0.5f;
            float braking = speed * speed / (2f * tuning.Kilnhorn.ChargeAcceleration);
            float room = goesOn ? chargeLeft : Mathf.Min(chargeLeft, way.magnitude);
            bool stops = room <= braking + margin || Blocked(state, self, way.normalized, herd);
            return stops ? Vector3.zero : way.normalized;
        }

        // --- Wickstrider -----------------------------------------------------------------------------

        /// <summary>It sweeps at players among the roofs, and stabs at those below.</summary>
        private CreatureAttack ChooseForWickstrider(in CreatureState state, bool reachable, float lead, float deltaTime)
        {
            WickstriderTuning strider = tuning.Wickstrider;
            Vector3 soon = CreatureCombat.Predict(Prey.Previous, Prey.Current, lead + strider.SweepWindup, deltaTime);
            bool high = CreatureCombat.IsInSweep(state, soon, tuning) || CreatureCombat.IsInSweep(state, Prey.Current.Position, tuning);
            if (high && (reachable || heldTime >= strider.Patience))
            {
                return CreatureAttack.Sweep;
            }

            Vector3 offset = StabTarget(state, lead, deltaTime) - state.Position;
            bool low = offset.y < strider.SweepLow && Flat(offset).magnitude <= strider.StabRange;
            return reachable && low ? CreatureAttack.Stab : CreatureAttack.None;
        }

        /// <summary>Where the player will be when the leg comes down.</summary>
        private Vector3 StabTarget(in CreatureState state, float lead, float deltaTime)
        {
            float left = tuning.Wickstrider.StabWindup - (state.Mode == CreatureMode.Stab ? state.ModeTime : 0f);
            Vector3 feet = CreatureCombat.Predict(Prey.Previous, Prey.Current, lead + Mathf.Max(0f, left), deltaTime);
            feet.y = Mathf.Max(feet.y, state.Position.y);
            return feet + Vector3.up;
        }

        // --- Gloamdrift ------------------------------------------------------------------------------

        private CreatureAttack ChooseForGloamdrift(Vector3 toPrey, bool reachable)
        {
            if (heldTime >= tuning.Gloamdrift.Pulse.Patience)
            {
                return CreatureAttack.Pulse;
            }

            return reachable && toPrey.magnitude <= tuning.Gloamdrift.SpiralRange ? CreatureAttack.Spiral : CreatureAttack.None;
        }
    }
}
