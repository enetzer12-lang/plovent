using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Networking
{
    /// <summary>What the rules of a match need to know about the world.</summary>
    public interface IMatchWorld
    {
        /// <summary>Network ids of everyone who is in.</summary>
        IReadOnlyList<int> Players { get; }
        int TowerCount { get; }
        int CreatureCount { get; }
        bool IsOnTower(int player, int tower);
        bool IsAlive(int creature);
    }

    /// <summary>
    /// The rules of a match: when it starts and ends, what the current objective is, and who gets points.
    /// Only the server runs them. They know nothing about the network or the scene, so tests can play a match.
    /// </summary>
    public sealed class MatchRules
    {
        private readonly MatchTuning tuning;
        private readonly IMatchWorld world;
        private readonly int ticksPerSecond;
        private readonly Random random;
        private readonly Dictionary<int, (int Points, int Order)> scores = new();
        private MatchState state;
        private uint now;
        private int awards;
        private int heldTicks;
        private int lastTower = -1;
        private bool creatureIsNext;

        public MatchRules(MatchTuning tuning, IMatchWorld world, int ticksPerSecond, int seed)
        {
            this.tuning = tuning;
            this.world = world;
            this.ticksPerSecond = ticksPerSecond;
            random = new Random(seed);
        }

        public MatchState State => state;

        public int PointsOf(int player) => scores.TryGetValue(player, out (int Points, int Order) score) ? score.Points : 0;

        /// <summary>Forgets the match, for example because everyone left.</summary>
        public void Reset()
        {
            scores.Clear();
            state = default;
        }

        /// <param name="ticks">Usually 1. More when the server is catching up.</param>
        public void Step(uint tick, uint ticks)
        {
            now = tick;
            foreach (int gone in scores.Keys.Where(player => !world.Players.Contains(player)).ToArray())
            {
                scores.Remove(gone);
            }

            if (world.Players.Count < tuning.MinPlayers)
            {
                Reset();
                return;
            }

            switch (state.Phase)
            {
                case MatchPhase.Waiting:
                    state = new MatchState { Phase = MatchPhase.Starting, Starts = In(tuning.FirstStartSeconds) };
                    break;
                case MatchPhase.Starting when now >= state.Starts:
                    Begin();
                    break;
                case MatchPhase.Playing:
                    StepObjective((int)ticks);
                    if (state.Phase == MatchPhase.Playing && now >= state.Ends)
                    {
                        Finish();
                    }

                    break;
            }
        }

        /// <summary>The player landed the last hit on a creature, with a strike or with a dart.</summary>
        public void CreatureKilled(int player, int creature)
        {
            bool marked = state.Objective == ObjectiveKind.Creature && state.Target == creature;
            if (marked)
            {
                Rest();
            }

            Award(player, marked ? tuning.MarkedCreaturePoints : tuning.CreaturePoints);
        }

        /// <summary>A player knocked out another one, with a strike or with a dart.</summary>
        public void KnockedOut(int by) => Award(by, tuning.KnockoutPoints);

        private uint In(float seconds) => now + (uint)Math.Round(seconds * ticksPerSecond);

        private void Begin()
        {
            scores.Clear();
            state.Phase = MatchPhase.Playing;
            state.HasResult = false;
            state.Winner = 0;
            state.Ends = In(tuning.MatchSeconds);
            creatureIsNext = false;
            Rest();
        }

        private void Finish()
        {
            // Of two players with the same points, the one who had them first is ahead.
            int winner = scores.Where(score => score.Value.Points > 0)
                .OrderByDescending(score => score.Value.Points)
                .ThenBy(score => score.Value.Order)
                .Select(score => score.Key)
                .FirstOrDefault();
            state = new MatchState
            {
                Phase = MatchPhase.Starting, Starts = In(tuning.ResultSeconds), HasResult = true, Winner = winner,
            };
        }

        private void Award(int player, int points)
        {
            // A hit can land just after the attacker left.
            if (state.Phase != MatchPhase.Playing || points <= 0 || !world.Players.Contains(player))
            {
                return;
            }

            int total = PointsOf(player) + points;
            scores[player] = (total, awards++);
            if (total >= tuning.TargetPoints)
            {
                Finish();
            }
        }

        private void StepObjective(int ticks)
        {
            if (state.Objective == ObjectiveKind.Tower)
            {
                Hold(ticks);
            }

            if (state.Phase != MatchPhase.Playing || now < state.ObjectiveEnds)
            {
                return;
            }

            if (state.Objective == ObjectiveKind.None)
            {
                Choose();
            }
            else
            {
                Rest();
            }
        }

        private void Hold(int ticks)
        {
            int holder = 0;
            foreach (int player in world.Players)
            {
                if (world.IsOnTower(player, state.Target))
                {
                    holder = holder == 0 ? player : MatchState.Contested;
                }
            }

            heldTicks = holder == state.Holder ? heldTicks : 0;
            state.Holder = holder;
            if (holder > 0)
            {
                int before = heldTicks * tuning.TowerPointsPerSecond / ticksPerSecond;
                heldTicks += ticks;
                Award(holder, heldTicks * tuning.TowerPointsPerSecond / ticksPerSecond - before);
            }
        }

        /// <summary>A break until the next objective.</summary>
        private void Rest()
        {
            state.Objective = ObjectiveKind.None;
            state.Target = state.Holder = 0;
            state.ObjectiveEnds = In(tuning.BreakSeconds);
        }

        private void Choose()
        {
            int[] alive = Enumerable.Range(0, world.CreatureCount).Where(world.IsAlive).ToArray();
            int[] towers = Enumerable.Range(0, world.TowerCount)
                .Where(tower => tower != lastTower || world.TowerCount == 1)
                .ToArray();

            // While a new herd is on its way, there is nothing to mark.
            bool creature = alive.Length > 0 && (creatureIsNext || towers.Length == 0);
            int[] targets = creature ? alive : towers;
            if (targets.Length == 0)
            {
                Rest();
                return;
            }

            state.Objective = creature ? ObjectiveKind.Creature : ObjectiveKind.Tower;
            state.Target = targets[random.Next(targets.Length)];
            state.ObjectiveEnds = In(tuning.ObjectiveSeconds);
            state.Holder = heldTicks = 0;
            lastTower = creature ? lastTower : state.Target;
            creatureIsNext = !creature;
        }
    }
}
