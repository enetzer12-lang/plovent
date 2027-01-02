using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Decides what one creature does: wander along the streets, hunt a player who comes close, attack
    /// within reach. It only produces commands, so the same creature can later be driven by a server.
    /// </summary>
    public sealed partial class CreatureBrain
    {
        private const float Arrived = 1f;
        private const float TurnBackGain = 3f;
        private const float PersonalSpace = 14f;
        private const float TurnBackPause = 5f;
        private const float FacePreyRange = 16f;
        private const float AttackMargin = 0.9f;

        private readonly CreaturePaths paths;
        private readonly CreatureTuning tuning;
        private readonly CreatureGait gait;
        private readonly System.Random random;

        // It is always somewhere on the link between these two points.
        private int from;
        private int to;
        private float turnBackTimer;
        private float heldTime;

        public CreatureBrain(CreaturePaths paths, CreatureTuning tuning, CreatureKind kind, int start, int seed)
        {
            this.paths = paths;
            this.tuning = tuning;
            gait = tuning.GaitOf(kind);
            random = new System.Random(seed);
            from = to = start;
        }

        /// <summary>The player it hunts, or null.</summary>
        public SimulatedPlayer Prey { get; private set; }

        /// <param name="lead">How far the creature is ahead of the players, in seconds. 0 in single player.</param>
        public CreatureCommand Decide(SimulatedCreature self, IReadOnlyList<SimulatedPlayer> players,
            IReadOnlyList<SimulatedCreature> herd, MovementTuning movement, IWorldQuery world, float lead, float deltaTime)
        {
            CreatureState state = self.Current;
            turnBackTimer = Mathf.Max(0f, turnBackTimer - deltaTime);
            Prey = ChoosePrey(state, players);

            // One player hanging on is enough to annoy it, whoever it hunts.
            bool held = false;
            foreach (SimulatedPlayer player in players)
            {
                held |= CreatureCombat.HoldsOn(player.Current, self.Id) || CreatureCombat.StandsOn(self.Present, player.Current)
                    || Crowds(self.Present, player.Current);
            }

            heldTime = held ? heldTime + deltaTime : 0f;

            if (state.Mode == CreatureMode.Charge)
            {
                Vector3 onwards = ChargeOn(state, self, herd, deltaTime);
                return new CreatureCommand { Move = onwards, Facing = onwards };
            }

            var command = new CreatureCommand();
            float preyDistance = float.PositiveInfinity;
            Vector3 toPrey = default;
            if (Prey != null)
            {
                toPrey = Flat(Prey.Current.Position - state.Position);
                preyDistance = toPrey.magnitude;
                command.Attack = state.Mode == CreatureMode.Walk && state.AttackCooldown <= 0f
                    ? ChooseAttack(state, self.Present, toPrey, movement, world, lead, deltaTime)
                    : CreatureAttack.None;
                command.Target = ChooseTarget(state, command.Attack, lead, deltaTime);
            }

            bool close = preyDistance <= gait.StandOff;
            if (!close && state.Mode == CreatureMode.Walk)
            {
                command.Move = Walk(state, self, herd);
            }

            bool facePrey = preyDistance < FacePreyRange || state.Mode == CreatureMode.Spit
                || (Prey != null && command.Move == Vector3.zero);
            command.Facing = facePrey && preyDistance > 1f ? toPrey : command.Move;
            if (command.Attack == CreatureAttack.Charge)
            {
                command.Facing = chargeWay;
            }

            return command;
        }

        /// <summary>Being hurt from a distance gives the player away, unless it already hunts someone.</summary>
        internal void Notice(SimulatedPlayer player)
        {
            Prey ??= player;
        }

        private SimulatedPlayer ChoosePrey(in CreatureState state, IReadOnlyList<SimulatedPlayer> players)
        {
            SimulatedPlayer nearest = null;
            float best = float.PositiveInfinity;
            foreach (SimulatedPlayer player in players)
            {
                float distance = Vector3.Distance(player.Current.Position, state.Position);
                if (distance <= (player == Prey ? tuning.LoseRange : tuning.NoticeRange) && distance < best)
                {
                    best = distance;
                    nearest = player;
                }
            }

            return nearest;
        }

        /// <param name="present">Where the players see it, which is also where its colliders are.</param>
        private CreatureAttack ChooseAttack(in CreatureState state, in CreatureState present, Vector3 toPrey, MovementTuning movement,
            IWorldQuery world, float lead, float deltaTime)
        {
            bool reachable = CreatureCombat.CanReach(present, Prey.Current, movement, world);
            return state.Kind switch
            {
                CreatureKind.Kilnhorn => ChooseForKilnhorn(state, toPrey, reachable),
                CreatureKind.Wickstrider => ChooseForWickstrider(state, reachable, lead, deltaTime),
                CreatureKind.Gloamdrift => ChooseForGloamdrift(toPrey, reachable),
                _ => ChooseForLanternback(state, present, reachable, lead, deltaTime),
            };
        }

        private Vector3 ChooseTarget(in CreatureState state, CreatureAttack attack, float lead, float deltaTime)
        {
            if (state.Kind == CreatureKind.Wickstrider)
            {
                return StabTarget(state, lead, deltaTime);
            }

            // A spiral is so slow that aiming ahead would not help it.
            bool atPrey = state.Mode == CreatureMode.Snap || attack == CreatureAttack.Snap || state.Kind == CreatureKind.Gloamdrift;
            return atPrey
                ? Prey.Current.Position + Vector3.up
                : CreatureCombat.AimAhead(state.ToWorld(state.Body.Muzzle), Prey.Previous, Prey.Current, tuning, state.Position.y, deltaTime, lead);
        }

        private CreatureAttack ChooseForLanternback(in CreatureState state, in CreatureState present, bool reachable, float lead, float deltaTime)
        {
            // It judges where the player will be when the head arrives, not where they are now.
            PlayerState prey = Prey.Current;
            float distance = Flat(prey.Position - state.Position).magnitude;
            if (reachable && distance < tuning.SnapNoticeRange && CreatureCombat.SnapHits(state,
                CreatureCombat.Predict(Prey.Previous, prey, lead + tuning.SnapWindup, deltaTime), tuning))
            {
                return CreatureAttack.Snap;
            }

            if (heldTime >= tuning.PulsePatience)
            {
                if (state.Embers[CreatureShape.BackEmber] > 0f)
                {
                    return CreatureAttack.Pulse;
                }

                if (CreatureCombat.StandsOn(present, prey))
                {
                    return CreatureAttack.Stomp;
                }
            }

            // Start from a little closer than the stomp reaches, because the player moves during the wind-up.
            if (reachable && distance < tuning.StompRange * AttackMargin && CreatureCombat.StompHits(state, prey, tuning))
            {
                return CreatureAttack.Stomp;
            }

            bool inSight = reachable && distance >= tuning.SpitMinRange && distance <= tuning.SpitRange
                && Vector3.Angle(state.Rotation * Vector3.forward, Flat(prey.Position - state.Position)) <= tuning.SpitHalfAngle;
            return inSight && state.Embers[CreatureShape.ThroatEmber] > 0f ? CreatureAttack.Spit : CreatureAttack.None;
        }

        private Vector3 Walk(in CreatureState state, SimulatedCreature self, IReadOnlyList<SimulatedCreature> herd)
        {
            int goal = Prey != null ? paths.Nearest(Prey.Current.Position) : -1;
            if (goal >= 0 && WayThrough(state, from, goal) + TurnBackGain < WayThrough(state, to, goal))
            {
                (from, to) = (to, from);
            }

            if (Flat(paths.Points[to] - state.Position).magnitude < Arrived)
            {
                if (to == goal)
                {
                    return Vector3.zero;
                }

                int next = goal >= 0 ? paths.StepTowards(to, goal) : Wander();
                from = to;
                to = next;
            }

            Vector3 direction = (paths.Points[to] - state.Position).normalized;
            if (Blocked(state, self, direction, herd))
            {
                if (goal >= 0 || turnBackTimer > 0f)
                {
                    return Vector3.zero;
                }

                turnBackTimer = TurnBackPause;
                (from, to) = (to, from);
                direction = (paths.Points[to] - state.Position).normalized;
            }

            return direction * (Prey != null ? 1f : gait.WalkSpeed / gait.HuntSpeed);
        }

        private float WayThrough(in CreatureState state, int point, int goal)
        {
            return Vector3.Distance(state.Position, paths.Points[point]) + paths.Distance(point, goal);
        }

        /// <summary>Any street except the one it came from, unless that is the only one.</summary>
        private int Wander()
        {
            IReadOnlyList<int> options = paths.Neighbours(to);
            if (options.Count == 1)
            {
                return options[0];
            }

            int pick = random.Next(options.Count);
            return options[pick] != from ? options[pick] : options[(pick + 1) % options.Count];
        }

        private static bool Blocked(in CreatureState state, SimulatedCreature self, Vector3 direction,
            IReadOnlyList<SimulatedCreature> herd)
        {
            foreach (SimulatedCreature other in herd)
            {
                Vector3 offset = other.Current.Position - state.Position;
                if (other != self && other.Current.Alive && offset.magnitude < PersonalSpace
                    && Vector3.Dot(offset.normalized, direction) > 0.5f)
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 Flat(Vector3 vector)
        {
            return new Vector3(vector.x, 0f, vector.z);
        }
    }
}
