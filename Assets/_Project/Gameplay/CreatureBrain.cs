using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Decides what one creature does: wander along the streets, hunt a player who comes close, attack
    /// within reach. It only produces commands, so the same creature can later be driven by a server.
    /// </summary>
    public sealed class CreatureBrain
    {
        private const float Arrived = 1f;
        private const float TurnBackGain = 3f;
        private const float PersonalSpace = 14f;
        private const float TurnBackPause = 5f;
        private const float FacePreyRange = 16f;
        private const float AttackMargin = 0.9f;

        private readonly CreaturePaths paths;
        private readonly CreatureTuning tuning;
        private readonly System.Random random;

        // It is always somewhere on the link between these two points.
        private int from;
        private int to;
        private float turnBackTimer;

        public CreatureBrain(CreaturePaths paths, CreatureTuning tuning, int start, int seed)
        {
            this.paths = paths;
            this.tuning = tuning;
            random = new System.Random(seed);
            from = to = start;
        }

        /// <summary>The player it hunts, or null.</summary>
        public SimulatedPlayer Prey { get; private set; }

        public CreatureCommand Decide(SimulatedCreature self, IReadOnlyList<SimulatedPlayer> players,
            IReadOnlyList<SimulatedCreature> herd, MovementTuning movement, IWorldQuery world, float deltaTime)
        {
            CreatureState state = self.Current;
            turnBackTimer = Mathf.Max(0f, turnBackTimer - deltaTime);
            Prey = ChoosePrey(state, players);

            var command = new CreatureCommand();
            float preyDistance = float.PositiveInfinity;
            Vector3 toPrey = default;
            if (Prey != null)
            {
                toPrey = Flat(Prey.Current.Position - state.Position);
                preyDistance = toPrey.magnitude;
                command.Attack = ChooseAttack(state, Prey.Current, movement, world);
            }

            bool close = preyDistance <= tuning.StandOff;
            if (!close && state.Mode == CreatureMode.Walk)
            {
                command.Move = Walk(state, self, herd);
            }

            bool facePrey = preyDistance < FacePreyRange || (Prey != null && command.Move == Vector3.zero);
            command.Facing = facePrey && preyDistance > 1f ? toPrey : command.Move;
            return command;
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

        private CreatureAttack ChooseAttack(in CreatureState state, in PlayerState prey, MovementTuning movement, IWorldQuery world)
        {
            if (state.Mode != CreatureMode.Walk || state.AttackCooldown > 0f)
            {
                return CreatureAttack.None;
            }

            if (CreatureCombat.StandsOn(state, prey))
            {
                return CreatureAttack.Stomp;
            }

            // Start from a little closer than the attack reaches, because the player moves during the wind-up.
            float distance = Flat(prey.Position - state.Position).magnitude;
            CreatureAttack attack = CreatureAttack.None;
            if (distance < tuning.StompRange * AttackMargin && CreatureCombat.StompHits(state, prey, tuning))
            {
                attack = CreatureAttack.Stomp;
            }
            else if (distance < tuning.LashRange * AttackMargin && CreatureCombat.LashHits(state, prey, tuning))
            {
                attack = CreatureAttack.Lash;
            }

            return attack != CreatureAttack.None && CreatureCombat.CanReach(state, prey, movement, world)
                ? attack
                : CreatureAttack.None;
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

            return direction * (Prey != null ? 1f : tuning.WalkSpeed / tuning.HuntSpeed);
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
