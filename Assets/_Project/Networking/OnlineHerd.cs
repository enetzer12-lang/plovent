using System;
using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace Game.Networking
{
    /// <summary>
    /// The herd of a multiplayer session. The server decides every step <see cref="LeadTicks"/> early, so that
    /// it reaches the clients before they predict that step. Creatures are then in the same place for everyone.
    /// </summary>
    public sealed class OnlineHerd
    {
        /// <summary>
        /// 0.2 s. A client predicts about a round trip and two steps ahead of the newest message it has, so this
        /// covers 100 ms of delay and a lost message. Creatures react this much later than in single player.
        /// </summary>
        public const uint LeadTicks = 10;

        /// <summary>Like the simulation rate in Assets/NetcodeConfig.asset and the fixed time step.</summary>
        public const float TickTime = 0.02f;

        private readonly PlayerSimulation players;
        private readonly CreatureSimulation creatures;
        private readonly HerdTimeline timeline;
        private readonly List<NetworkedCreature> ghosts = new();
        private readonly CreatureState[] before;
        private readonly CreatureState[] after;
        private readonly CreatureState[] posed;
        private uint preparedTick;

        internal OnlineHerd(PlayerSimulation players, CreatureSimulation creatures)
        {
            this.players = players;
            this.creatures = creatures;
            int size = creatures ? creatures.HerdSize : 0;
            timeline = new HerdTimeline(size, creatures ? creatures.Tuning : null, TickTime);
            before = new CreatureState[size];
            after = new CreatureState[size];
            posed = new CreatureState[size];
        }

        public int Size => timeline.Count;

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Steps that a client had to guess, because the server's message was not there yet.</summary>
        public int GuessedTicks { get; private set; }
        public int PredictedTicks { get; private set; }
#endif

        internal void Add(NetworkedCreature creature) => ghosts.Add(creature);

        internal void Remove(NetworkedCreature creature) => ghosts.Remove(creature);

        internal void Clear()
        {
            timeline.Clear();
            preparedTick = 0;
        }

        /// <summary>
        /// Call before a player moves. Every player asks, but only the first one in a step causes any work. The
        /// colliders then stand where the creatures were at the end of the step before, as in single player.
        /// </summary>
        /// <param name="ticks">Usually 1. More when the server or client is catching up.</param>
        internal void Prepare(uint tick, uint ticks, bool server)
        {
            if (Size == 0 || (server && tick == preparedTick))
            {
                return;
            }

            preparedTick = tick;
            uint start = tick - ticks;
            if (server)
            {
                Decide(start, tick + LeadTicks);
            }
            else
            {
                Receive();
            }

            PoseAt(start);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Measure(tick, server);
#endif
        }

        /// <summary>Server only: decides all steps up to the given one.</summary>
        private void Decide(uint start, uint until)
        {
            if (timeline.Newest < start)
            {
                // Nobody was online, so the herd waited. It goes on where it stopped.
                timeline.Clear();
                Record(start);
            }

            PoseAt(start);
            timeline.CopyTo(before, start);
            for (uint tick = timeline.Newest + 1; tick <= until; tick++)
            {
                creatures.Decide(before, (tick - start) * TickTime, TickTime);
                Record(tick);
            }

            foreach (NetworkedCreature ghost in ghosts)
            {
                SimulatedCreature creature = creatures.Creatures[ghost.Number];
                ghost.Publish(creatures.Herds, until, creature.Current, NetworkIdOf(creature.Prey), 0);
            }
        }

        private void Record(uint tick)
        {
            foreach (SimulatedCreature creature in creatures.Creatures)
            {
                timeline.Record(creature.Id, tick, creatures.Herds, creature.Current);
            }
        }

        /// <summary>Client only: notes the newest step that arrived for each creature.</summary>
        private void Receive()
        {
            foreach (NetworkedCreature ghost in ghosts)
            {
                // A herd that nobody has met yet has no steps.
                if (ghost.Tick != 0 && ghost.Number < Size)
                {
                    timeline.Record(ghost.Number, ghost.Tick, ghost.Herd, ghost.State);
                }
            }
        }

        private void PoseAt(uint tick)
        {
            timeline.CopyTo(posed, tick);
            creatures.Pose(posed);
        }

        private static int NetworkIdOf(SimulatedPlayer player)
        {
            foreach (NetworkedPlayer candidate in NetworkSession.Active.OnlinePlayers)
            {
                if (player != null && candidate.Shown == player)
                {
                    return candidate.NetworkId;
                }
            }

            return 0;
        }

        private static SimulatedPlayer PlayerWith(int networkId)
        {
            foreach (NetworkedPlayer candidate in NetworkSession.Active.OnlinePlayers)
            {
                if (networkId != 0 && candidate.NetworkId == networkId)
                {
                    return candidate.Shown;
                }
            }

            return null;
        }

        // --- Showing it on a client ------------------------------------------------------------------

        private readonly List<EmberBolt> flying = new();
        private readonly List<SimulatedPlayer> hunted = new();
        private uint announced;

        /// <summary>Client only: shows the herd where the local player's own steps meet it. Call it in LateUpdate.</summary>
        public void Show()
        {
            var time = Netcode.Time;
            if (Size == 0 || !time.ServerTick.IsValid)
            {
                return;
            }

            Receive();
            if (timeline.Newest == 0)
            {
                return;
            }

            // Like Netcode's smoothing of our own player: between the last two full steps.
            uint tick = time.ServerTick.TickIndexForValidTick - (time.IsPartialTick ? 1u : 0u);
            float blend = time.IsPartialTick ? time.ServerTickFraction : 0f;
            timeline.CopyTo(before, tick - 1);
            timeline.CopyTo(after, tick);
            hunted.Clear();
            for (int i = 0; i < Size; i++)
            {
                hunted.Add(null);
            }

            foreach (NetworkedCreature ghost in ghosts)
            {
                if (ghost.Number < Size)
                {
                    hunted[ghost.Number] = PlayerWith(ghost.Prey);
                }
            }

            creatures.Show(before, after, hunted, flying, blend);
            creatures.Pose(after);
            Announce(tick);
        }

        /// <summary>Turns what the creatures did since the last call into events for effects and the HUD.</summary>
        private void Announce(uint until)
        {
            until = Math.Min(until, timeline.Newest);
            if (announced == 0 || announced + 50 < until || announced < timeline.First)
            {
                // Just joined, or back after a long pause.
                announced = Math.Max(until, timeline.First);
                creatures.Raise(new CombatEvent(CombatEventKind.HerdArrived, default));
                return;
            }

            while (announced < until)
            {
                announced++;
                if (timeline.HerdAt(0, announced) != timeline.HerdAt(0, announced - 1))
                {
                    creatures.Raise(new CombatEvent(CombatEventKind.HerdArrived, default));
                }
            }
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        private const uint LogEvery = 25;

        /// <summary>Notes where the creatures are in the same steps on every computer, for comparing the logs.</summary>
        private void Measure(uint tick, bool server)
        {
            if (!server && !Netcode.Time.IsFirstTimeFullyPredictingTick)
            {
                return;
            }

            bool guessed = tick > timeline.Newest;
            PredictedTicks++;
            GuessedTicks += guessed ? 1 : 0;
            if (tick % LogEvery != 0)
            {
                return;
            }

            timeline.CopyTo(after, tick);
            var line = new System.Text.StringBuilder($"[Herd] {tick} {(guessed ? "guessed" : "known")}");
            foreach (CreatureState creature in after)
            {
                line.Append(FormattableString.Invariant(
                    $" {creature.Position.x:0.0000},{creature.Position.z:0.0000},{creature.Yaw:0.000},{(int)creature.Mode}"));
            }

            Debug.Log(line.ToString());
        }
#endif
    }
}
