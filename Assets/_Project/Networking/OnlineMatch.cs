using System;
using System.Collections.Generic;
using Game.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace Game.Networking
{
    /// <summary>
    /// The match of a multiplayer session. The server runs the <see cref="MatchRules"/> and sends the result;
    /// clients only read it. A scene without a <see cref="MatchArena"/> has no matches.
    /// </summary>
    public sealed class OnlineMatch : IMatchWorld
    {
        // Longer than any hiccup: after this, everyone must have left in between.
        private const uint LongestPause = 50;

        private static readonly int TicksPerSecond = Mathf.RoundToInt(1f / OnlineHerd.TickTime);

        private readonly MatchArena arena;
        private readonly CreatureSimulation creatures;
        private readonly MatchRules rules;
        private readonly List<int> ids = new();
        private NetworkedMatch ghost;
        private uint steppedTick;
        private string logged;

        internal OnlineMatch(MatchArena arena, CreatureSimulation creatures)
        {
            this.arena = arena;
            this.creatures = creatures;
            rules = arena ? new MatchRules(arena.Tuning, this, TicksPerSecond, Environment.TickCount) : null;
        }

        /// <summary>False before the server's first message, and in a scene without matches.</summary>
        public bool Exists => rules != null && ghost;
        public MatchState State => ghost ? ghost.State : default;

        IReadOnlyList<int> IMatchWorld.Players => ids;
        int IMatchWorld.TowerCount => arena.Towers.Count;
        int IMatchWorld.CreatureCount => creatures ? creatures.Creatures.Count : 0;

        /// <summary>Client only: seconds until a step of the network, as the local player sees it.</summary>
        public static float SecondsUntil(uint tick)
        {
            NetworkTick now = Netcode.Time.ServerTick;
            return now.IsValid ? Mathf.Max(0f, (int)(tick - now.TickIndexForValidTick) * OnlineHerd.TickTime) : 0f;
        }

        bool IMatchWorld.IsOnTower(int player, int tower)
        {
            NetworkedPlayer found = Find(player);
            return found != null && arena.Towers[tower].Contains(found.State.Position);
        }

        bool IMatchWorld.IsAlive(int creature) => creatures.Creatures[creature].Current.Alive;

        internal void Attach(NetworkedMatch match) => ghost = match;

        internal void Clear()
        {
            ghost = null;
            steppedTick = 0;
            logged = null;
            rules?.Reset();
        }

        /// <summary>Server only. Call before a player moves. Only the first player in a step causes any work.</summary>
        internal void Step(uint tick, uint ticks)
        {
            if (!Exists || tick == steppedTick)
            {
                return;
            }

            if (tick - steppedTick > LongestPause)
            {
                rules.Reset();
            }

            steppedTick = tick;
            ids.Clear();
            foreach (NetworkedPlayer player in NetworkSession.Active.OnlinePlayers)
            {
                ids.Add(player.NetworkId);
            }

            rules.Step(tick, ticks);
            Publish();
        }

        /// <summary>Server only: the player landed the last hit.</summary>
        internal void CreatureKilled(NetworkedPlayer player, int creature)
        {
            if (Exists)
            {
                rules.CreatureKilled(player.NetworkId, creature);
                Publish();
            }
        }

        /// <summary>Server only: a player knocked out another one.</summary>
        internal void KnockedOut(int by)
        {
            if (Exists)
            {
                rules.KnockedOut(by);
                Publish();
            }
        }

        /// <summary>Client only: everyone was sent back to their spawn point less than a second ago.</summary>
        internal bool HasJustStarted
        {
            get
            {
                NetworkTick now = Netcode.Time.ServerTick;
                return State.Phase != MatchPhase.Waiting && now.IsValid
                    && now.TickIndexForValidTick >= State.Starts
                    && now.TickIndexForValidTick - State.Starts < TicksPerSecond;
            }
        }

        /// <summary>
        /// Whether a match starts in this step, so that everyone goes back to their spawn point. Clients know
        /// it long before, so they predict it and nobody gets corrected.
        /// </summary>
        internal bool StartsIn(uint tick, uint ticks)
        {
            MatchState state = State;
            return state.Phase != MatchPhase.Waiting && state.Starts > tick - ticks && state.Starts <= tick;
        }

        private void Publish()
        {
            ghost.Publish(rules.State);
            foreach (NetworkedPlayer player in NetworkSession.Active.OnlinePlayers)
            {
                player.Points = rules.PointsOf(player.NetworkId);
            }

            Log();
        }

        /// <summary>Notes every change on the server, and in development builds also on clients, to compare the two.</summary>
        internal void Log()
        {
            MatchState state = State;
            string line = $"{state.Phase} {(state.HasResult ? $"won by {state.Winner} " : "")}{state.Objective} {state.Target}";
            if (line == logged)
            {
                return;
            }

            logged = line;
            var scores = new System.Text.StringBuilder();
            foreach (NetworkedPlayer player in NetworkSession.Active.OnlinePlayers)
            {
                scores.Append($" | {player.NetworkId}: {player.Points}");
            }

            Debug.Log($"[Match] {line}{scores}");
        }

        private static NetworkedPlayer Find(int id)
        {
            foreach (NetworkedPlayer player in NetworkSession.Active.OnlinePlayers)
            {
                if (player.NetworkId == id)
                {
                    return player;
                }
            }

            return null;
        }
    }
}
