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
    /// it reaches the clients before they predict that step. Creatures are then in the same place for everyone,
    /// and each player's fight with them is part of the movement that Netcode replays.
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

        /// <summary>How fast a player who grabs a creature is drawn next to it instead of in the past, per second.</summary>
        private const float ShiftRate = 12f;

        /// <summary>What a shot meets on its way, besides players.</summary>
        private sealed class Flight
        {
            /// <summary>Its age when it hits the city or burns out.</summary>
            public float End;

            /// <summary>Server only: the step in which it hit somebody.</summary>
            public uint SpentAt = uint.MaxValue;

            /// <summary>Client only: it is not drawn any more.</summary>
            public bool Gone;
        }

        private readonly PlayerSimulation players;
        private readonly CreatureSimulation creatures;
        private readonly HerdTimeline timeline;
        private readonly OnlineDuels duels;
        private readonly List<NetworkedCreature> ghosts = new();
        private readonly Dictionary<EmberShot, Flight> flights = new();
        private readonly List<EmberShot> burnt = new();
        private readonly CreatureState[] before;
        private readonly CreatureState[] after;
        private readonly CreatureState[] posed;
        private readonly int[] strikers;
        private readonly List<DartShot> shots = new();
        private uint preparedTick;

        // Only for showing it on a client.
        private readonly List<CombatEvent> noted = new();
        private readonly List<EmberBolt> flying = new();
        private readonly List<SimulatedPlayer> hunted = new();
        private uint announced;

        internal OnlineHerd(PlayerSimulation players, CreatureSimulation creatures)
        {
            this.players = players;
            this.creatures = creatures;
            int size = creatures ? creatures.HerdSize : 0;
            timeline = new HerdTimeline(size, creatures ? creatures.Tuning : null, TickTime);
            duels = new OnlineDuels(players, creatures, this);
            before = new CreatureState[size];
            after = new CreatureState[size];
            posed = new CreatureState[size];
            strikers = new int[size];
        }

        public int Size => timeline.Count;

        internal void Add(NetworkedCreature creature) => ghosts.Add(creature);

        internal void Remove(NetworkedCreature creature) => ghosts.Remove(creature);

        internal void Clear()
        {
            timeline.Clear();
            flights.Clear();
            noted.Clear();
            duels.Clear();
            preparedTick = 0;
            announced = 0;
        }

        // --- Simulation, on the server and in the prediction of a client -----------------------------

        /// <summary>
        /// Call before a player moves. On the server, only the first player in a step causes any work. The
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
                PoseAt(start);
            }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Measure(tick, server);
#endif
        }

        /// <summary>
        /// Call after a player has moved: everything the herd and other players do to them in this step, and
        /// their strike. The order is the same as in <see cref="CreatureSimulation"/>.
        /// </summary>
        /// <param name="previous">The player before this step, or the same as the player if they were put back.</param>
        internal void Meet(ref PlayerState player, PlayerState previous, NetworkedPlayer self, uint tick, uint ticks, float deltaTime)
        {
            if (Size == 0)
            {
                return;
            }

            CreatureTuning tuning = creatures.Tuning;
            uint start = tick - ticks;
            timeline.CopyTo(before, start);
            CreatureContact.HoldOn(ref player, previous, before);
            CreatureCombat.StepPlayer(ref player, previous.StrikeHeld, creatures.TuningOf(player), deltaTime);
            Fire(ref player, previous, self, tick, deltaTime);
            for (uint step = start + 1; step <= tick; step++)
            {
                timeline.CopyTo(after, step);
                MeetBolts(ref player, ref previous, self, step);
                for (int i = 0; i < Size; i++)
                {
                    CreatureContact.Carry(ref player, i, before[i], after[i]);
                    if (CreatureMotor.Lands(before[i], after[i], tuning)
                        && CreatureContact.Touches(after[i], i, player, tuning, out float damage)
                        && CreatureCombat.CanReach(after[i], player, players.Tuning, players.World))
                    {
                        Hurt(ref player, ref previous, self, CreatureCombat.ThrowAway(after[i], player, tuning), damage);
                    }

                    before[i] = after[i];
                }
            }

            if (self.IsServer)
            {
                duels.Suffer(self, ref player, ref previous, tick);
            }

            if (CreatureContact.StrikesArmour(player, previous, after, creatures.TuningOf(player), players.Tuning,
                out int armoured, out int covered))
            {
                CreatureState shut = after[armoured];
                Note(self, new CombatEvent(CombatEventKind.ArmourStruck, shut.ToWorld(shut.Body.Embers[covered]), self.Shown,
                    ember: covered, creature: shut.Kind));
            }

            // A weak point comes first. Otherwise friends who fight the same creature would only hit each other.
            if (CreatureContact.TryStrike(ref player, previous, after, creatures.TuningOf(player), players.Tuning,
                out int struck, out int ember, out float power))
            {
                Wound(self, struck, ember, power, after[struck]);
            }
            else if (duels.Strike(self, ref player, previous, tick, out Vector3 place))
            {
                Note(self, new CombatEvent(CombatEventKind.PlayerStruck, place, self.Shown));
            }
        }

        /// <summary>A player back at their spawn point. Everyone starts there, so nobody can hurt anyone for a moment.</summary>
        internal PlayerState Return(Vector3 spawnPoint)
        {
            return creatures ? PlayerCombat.Return(spawnPoint, creatures.Tuning) : PlayerState.At(spawnPoint);
        }

        /// <summary>Server only: decides all steps up to the given one.</summary>
        private void Decide(uint start, uint until)
        {
            if (timeline.Newest < start)
            {
                // Nobody was online, so the herd waited. It goes on where it stopped.
                timeline.Clear();
                flights.Clear();
                Record(start);
            }

            PoseAt(start);
            for (uint tick = timeline.Newest + 1; tick <= until; tick++)
            {
                creatures.Decide(posed, (tick - start) * TickTime, TickTime);
                Record(tick);
            }

            foreach (NetworkedCreature ghost in ghosts)
            {
                SimulatedCreature creature = creatures.Creatures[ghost.Number];
                ghost.Publish(creatures.Herds, until, creature.Current, NetworkIdOf(creature.Prey), strikers[ghost.Number]);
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
                    strikers[ghost.Number] = ghost.StruckBy;
                }
            }
        }

        private void PoseAt(uint tick)
        {
            timeline.CopyTo(posed, tick);
            creatures.Pose(posed);
        }

        private void MeetBolts(ref PlayerState player, ref PlayerState previous, NetworkedPlayer self, uint step)
        {
            foreach (EmberShot shot in timeline.Shots)
            {
                Flight flight = FlightOf(shot);
                if (step <= shot.Tick || step > flight.SpentAt)
                {
                    continue;
                }

                float age = (step - 1 - shot.Tick) * TickTime;
                if (age < flight.End && CreatureCombat.BoltHits(Place(shot, age), Place(shot, Mathf.Min(age + TickTime, flight.End)),
                    previous, player, creatures.Tuning))
                {
                    flight.SpentAt = self.IsServer ? step : flight.SpentAt;
                    Hurt(ref player, ref previous, self, CreatureContact.PushByBolt(player, shot.Bolt.Velocity, creatures.Tuning),
                        shot.Bolt.Damage);
                }
            }
        }

        private Flight FlightOf(EmberShot shot)
        {
            if (!flights.TryGetValue(shot, out Flight flight))
            {
                float speed = shot.Bolt.Velocity.magnitude;
                flight = new Flight
                {
                    End = creatures.ClearWay(shot.Bolt.Position, shot.Bolt.Velocity / speed, speed * shot.Bolt.Lifetime) / speed,
                };
                flights.Add(shot, flight);
                Forget(shot.Tick);
            }

            return flight;
        }

        /// <summary>A server runs for days, so it must not keep every shot it ever saw.</summary>
        private void Forget(uint now)
        {
            burnt.Clear();
            foreach (EmberShot shot in flights.Keys)
            {
                if (shot.Tick + HerdTimeline.Kept < now)
                {
                    burnt.Add(shot);
                }
            }

            foreach (EmberShot shot in burnt)
            {
                flights.Remove(shot);
            }
        }

        private static Vector3 Place(EmberShot shot, float age) => shot.Bolt.Position + shot.Bolt.Velocity * age;

        private void Hurt(ref PlayerState player, ref PlayerState previous, NetworkedPlayer self, Vector3 velocity, float damage)
        {
            if (CreatureCombat.IsSpared(player, creatures.Tuning))
            {
                return;
            }

            Vector3 position = player.Position;
            bool knockedOut = CreatureCombat.Hurt(ref player, velocity, damage, creatures.TuningOf(player));
            if (knockedOut)
            {
                player = previous = PlayerCombat.Return(self.SpawnPoint, creatures.Tuning);
                self.Trail.Clear();
            }

            Note(self, new CombatEvent(knockedOut ? CombatEventKind.PlayerKnockedOut : CombatEventKind.PlayerHurt,
                position, self.Shown, damage));
        }

        private void Fire(ref PlayerState player, in PlayerState previous, NetworkedPlayer self, uint tick, float deltaTime)
        {
            CreatureTuning own = creatures.TuningOf(player);
            CreatureContact.Shoot(ref player, previous, before, own, players.Tuning, players.World, deltaTime, shots, out bool empty);
            if (empty)
            {
                Note(self, new CombatEvent(CombatEventKind.OutOfDarts, player.Position, self.Shown));
            }

            foreach (DartShot shot in shots)
            {
                Land(shot, player, previous, self, tick, own.DartDamage);
            }
        }

        private void Land(DartShot shot, in PlayerState player, in PlayerState previous, NetworkedPlayer self, uint tick, float damage)
        {
            bool hitPlayer = duels.Shoot(self, player, previous, tick, ref shot);
            Note(self, new CombatEvent(CombatEventKind.DartFired, shot.End, self.Shown));
            if (hitPlayer)
            {
                Note(self, new CombatEvent(CombatEventKind.PlayerStruck, shot.End, self.Shown));
            }
            else if (shot.Creature >= 0)
            {
                if (self.IsServer)
                {
                    creatures.Notice(shot.Creature, self.Shown);
                }

                Wound(self, shot.Creature, shot.Ember, damage, before[shot.Creature]);
            }
            else if (shot.Blocked)
            {
                Note(self, new CombatEvent(CombatEventKind.DartBlocked, shot.End, self.Shown));
            }
        }

        private void Wound(NetworkedPlayer self, int creature, int ember, float damage, in CreatureState state)
        {
            if (self.IsServer)
            {
                bool lived = creatures.Creatures[creature].Current.Alive;
                creatures.Damage(creature, ember, damage);
                strikers[creature] = self.NetworkId;
                if (lived && !creatures.Creatures[creature].Current.Alive)
                {
                    NetworkSession.Active.Match.CreatureKilled(self, creature);
                }
            }

            Note(self, new CombatEvent(CombatEventKind.EmberHit, state.ToWorld(state.Body.Embers[ember]),
                self.Shown, damage, ember));
        }

        /// <summary>A client shows its own hits at once. Replaying the same step must not show them again.</summary>
        private void Note(NetworkedPlayer self, in CombatEvent happened)
        {
            if (!self.IsServer && !Netcode.Time.IsFirstTimeFullyPredictingTick)
            {
                return;
            }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            self.Struck += happened.Kind == CombatEventKind.EmberHit ? 1 : 0;
            self.Suffered += happened.Kind is CombatEventKind.PlayerHurt or CombatEventKind.PlayerKnockedOut ? 1 : 0;
#endif
            if (!self.IsServer && self.Shown != null)
            {
                noted.Add(happened);
            }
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

        // --- Showing it on a client ------------------------------------------------------------------

        /// <summary>
        /// Client only: shows the herd where the local player's own steps meet it. Call it in LateUpdate, after
        /// every player has been shown.
        /// </summary>
        public void Show()
        {
            if (Size == 0 || !Now(out uint tick, out float blend))
            {
                return;
            }

            Receive();
            if (timeline.Newest == 0)
            {
                return;
            }

            timeline.CopyTo(before, tick - 1);
            timeline.CopyTo(after, tick);
            hunted.Clear();
            for (int i = 0; i < Size; i++)
            {
                hunted.Add(null);
                if (timeline.HerdAt(i, tick - 1) != timeline.HerdAt(i, tick))
                {
                    before[i] = after[i];
                }
            }

            foreach (NetworkedCreature ghost in ghosts)
            {
                if (ghost.Number < Size)
                {
                    hunted[ghost.Number] = PlayerWith(ghost.Prey);
                }
            }

            FlyBolts(tick);
            creatures.Show(before, after, hunted, flying, blend);
            creatures.Pose(after);
            ShowDartsOfOthers();
            Announce(tick);
            duels.Show(noted);
            foreach (CombatEvent happened in noted)
            {
                creatures.Raise(happened);
            }

            noted.Clear();
        }

        /// <summary>
        /// Other players are drawn a little in the past, and creatures are not. So somebody who holds on to a
        /// creature would hang in the air behind it. This moves them along with the part they hold.
        /// </summary>
        /// <returns>Where to draw the player.</returns>
        public Vector3 KeepOnCreature(IOnlinePlayer player, ref PlayerState state)
        {
            var self = (NetworkedPlayer)player;
            Vector3 position = player.DrawnPosition;
            Vector3 shift = default;
            if (timeline.Newest != 0 && Netcode.InterpolationTick.IsValid && Now(out uint tick, out float blend))
            {
                shift = ShiftWithCreature(ref state, position, Netcode.InterpolationTick.TickIndexForValidTick,
                    Netcode.Time.InterpolationTickFraction, tick, blend);
            }

            self.Shift = Vector3.Lerp(self.Shift, shift, 1f - Mathf.Exp(-ShiftRate * Time.deltaTime));
            return position + self.Shift;
        }

        /// <summary>
        /// How far a creature took a player with it between two steps, if they held on to it or stood on it.
        /// Their lines move along. The server uses it too, to judge a hit by what the attacker saw.
        /// </summary>
        internal Vector3 ShiftWithCreature(ref PlayerState state, Vector3 position, uint past, float pastBlend, uint tick, float blend)
        {
            Vector3 shift = default;
            CarryLine(ref state.Right);
            CarryLine(ref state.Left);
            for (int i = 0; i < Size; i++)
            {
                CreatureState then = Drawn(i, past, pastBlend);
                if (CreatureCombat.StandsOn(then, state))
                {
                    shift = Drawn(i, tick, blend).ToWorld(then.ToLocal(position)) - position;
                }
            }

            return shift;

            void CarryLine(ref GrappleLine line)
            {
                if (line.Attached && line.Creature > 0 && line.Creature <= Size)
                {
                    Vector3 held = Drawn(line.Creature - 1, past, pastBlend).ToLocal(line.Anchor);
                    Vector3 anchor = Drawn(line.Creature - 1, tick, blend).ToWorld(held);
                    shift = anchor - line.Anchor;
                    line.Anchor = anchor;
                }
            }
        }

        /// <summary>A creature between the step before the given one and that step.</summary>
        private CreatureState Drawn(int creature, uint tick, float blend)
        {
            CreatureState from = timeline.At(creature, tick - 1);
            CreatureState state = timeline.At(creature, tick);
            state.Position = Vector3.Lerp(from.Position, state.Position, blend);
            state.Yaw = Mathf.LerpAngle(from.Yaw, state.Yaw, blend);
            state.Drop = Mathf.Lerp(from.Drop, state.Drop, blend);
            return state;
        }

        /// <summary>The steps to draw between. The same as Netcode's smoothing uses for our own player.</summary>
        private static bool Now(out uint tick, out float blend)
        {
            var time = Netcode.Time;
            tick = 0;
            blend = 0f;
            if (!time.ServerTick.IsValid)
            {
                return false;
            }

            tick = time.ServerTick.TickIndexForValidTick - (time.IsPartialTick ? 1u : 0u);
            blend = time.IsPartialTick ? time.ServerTickFraction : 0f;
            return true;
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

        /// <summary>A bolt ends at the first player it reaches on this screen, even if the server decides otherwise.</summary>
        private void FlyBolts(uint tick)
        {
            flying.Clear();
            foreach (EmberShot shot in timeline.Shots)
            {
                Flight flight = FlightOf(shot);
                if (flight.Gone || tick < shot.Tick)
                {
                    continue;
                }

                float age = (tick - shot.Tick) * TickTime;
                EmberBolt bolt = shot.Bolt;
                bolt.Position = Place(shot, Mathf.Min(age, flight.End));
                bolt.Age = age;
                flight.Gone = age >= flight.End || ReachesSomeone(bolt);
                if (flight.Gone)
                {
                    noted.Add(new CombatEvent(CombatEventKind.BoltBurst, bolt.Position));
                }
                else
                {
                    flying.Add(bolt);
                }
            }
        }

        /// <summary>A dart is not sent either: the number of darts used and the aim are enough to draw it.</summary>
        private void ShowDartsOfOthers()
        {
            foreach (NetworkedPlayer player in NetworkSession.Active.OnlinePlayers)
            {
                PlayerState state = player.State;
                if (!player.IsOwn && player.Shown != null && state.DartsUsed > player.DartsSeen && player.DartsSeen >= 0)
                {
                    shots.Clear();
                    CreatureContact.Trace(PlayerMotor.Chest(player.Shown.Current, players.Tuning), state.FireAim, after,
                        creatures.TuningOf(state), players.World, shots);
                    foreach (DartShot shot in shots)
                    {
                        noted.Add(new CombatEvent(CombatEventKind.DartFired, shot.End, player.Shown));
                        if (shot.Blocked && shot.Creature < 0)
                        {
                            noted.Add(new CombatEvent(CombatEventKind.DartBlocked, shot.End, player.Shown));
                        }
                    }
                }

                player.DartsSeen = state.DartsUsed;
            }
        }

        private bool ReachesSomeone(in EmberBolt bolt)
        {
            foreach (NetworkedPlayer player in NetworkSession.Active.OnlinePlayers)
            {
                if (player.Shown != null && CreatureShape.DistanceToSegment(player.Shown.Current.Position + Vector3.up,
                    bolt.Position - bolt.Velocity * TickTime, bolt.Position) <= creatures.Tuning.BoltRadius)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Turns what the creatures did since the last call into events for effects and the HUD. The state says
        /// it all, so nobody has to send events, and someone who joins late misses nothing that still matters.
        /// </summary>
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
                    continue;
                }

                for (int i = 0; i < Size; i++)
                {
                    Announce(i, timeline.At(i, announced - 1), timeline.At(i, announced));
                }
            }
        }

        private void Announce(int creature, in CreatureState was, in CreatureState state)
        {
            if (CreatureMotor.Lands(was, state, creatures.Tuning))
            {
                if (CreatureContact.TryDescribe(state, creatures.Tuning, out CombatEvent landed))
                {
                    creatures.Raise(landed);
                }
            }

            if (state.EmbersLeft > was.EmbersLeft)
            {
                creatures.Raise(new CombatEvent(CombatEventKind.EmbersRelit, state.ToWorld(state.Body.Centre)));
            }

            NetworkedPlayer striker = null;
            foreach (NetworkedPlayer candidate in NetworkSession.Active.OnlinePlayers)
            {
                striker = candidate.NetworkId == strikers[creature] ? candidate : striker;
            }

            for (int i = 0; i < state.Body.Embers.Count; i++)
            {
                float lost = was.Embers[i] - state.Embers[i];
                bool burst = state.Embers[i] <= 0f;

                // Our own hits already flashed when we struck.
                if (lost > 0f && (burst || striker == null || !striker.IsOwn))
                {
                    creatures.Raise(new CombatEvent(burst ? CombatEventKind.EmberBurst : CombatEventKind.EmberHit,
                        state.ToWorld(state.Body.Embers[i]), striker?.Shown, lost, i));
                }
            }

            if (was.Alive && !state.Alive)
            {
                creatures.Raise(new CombatEvent(CombatEventKind.CreatureDied, state.Position, striker?.Shown));
            }
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        // --- Measuring -------------------------------------------------------------------------------

        private const uint LogEvery = 25;

        /// <summary>Steps that a client had to guess, because the server's message was not there yet.</summary>
        public int GuessedTicks { get; private set; }
        public int PredictedTicks { get; private set; }

        /// <summary>Notes what the creatures do in the same steps on every computer, for comparing the logs.</summary>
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

            var line = new System.Text.StringBuilder($"[Herd] {tick} {(guessed ? "guessed" : "known")}");
            for (int i = 0; i < Size; i++)
            {
                CreatureState creature = timeline.At(i, tick);
                line.Append(FormattableString.Invariant($" {creature.Position.x:0.0000},{creature.Position.z:0.0000},{creature.Yaw:0.000},")
                    + FormattableString.Invariant($"{(int)creature.Mode},{creature.Embers.x + creature.Embers.y + creature.Embers.z:0.00},")
                    + timeline.HerdAt(i, tick));
            }

            foreach (NetworkedPlayer player in NetworkSession.Active.OnlinePlayers)
            {
                if (server || player.IsOwn)
                {
                    line.Append($" | {player.NetworkId} {player.Struck} {player.Suffered}");
                }
            }

            Debug.Log(line.ToString());
        }
#endif
    }
}
