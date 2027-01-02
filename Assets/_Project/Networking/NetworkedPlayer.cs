using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using Unity.Netcode;
using Unity.Transforms;
using UnityEngine;

namespace Game.Networking
{
    /// <summary>
    /// One player in a multiplayer session. The server decides the state. The owner predicts it with the
    /// same rules, and Netcode replays their commands when the server disagrees.
    /// </summary>
    public partial class NetworkedPlayer : GhostBehaviour, IOnlinePlayer
    {
        private GhostInput<NetworkedCommand> input;
        private GhostField<PlayerState> state;
        private GhostField<Vector3> spawnPoint;
        private GhostField<int> number;
        private GhostField<int> points;

        private Connection connection;
        private NetworkedCommand captured;
        private uint capturedTick;

        public PlayerState State => state.Value;

        public int Id => NetworkId;
        public int Number => number.Value;

        public int Points
        {
            get => points.Value;
            internal set => points.Value = value;
        }

        public bool IsOwn => !IsServer && CanWriteState;

        public SimulatedPlayer Shown { get; set; }

        internal int NetworkId => Ghost.OwnerNetworkId.Value;
        internal Vector3 SpawnPoint => spawnPoint.Value;

        /// <summary>Client only: how far this player is drawn from <see cref="DrawnPosition"/> to stay on a creature.</summary>
        internal Vector3 Shift { get; set; }

        /// <summary>Client only: how many darts this player had used when last drawn, or -1 before that.</summary>
        internal int DartsSeen { get; set; } = -1;

        /// <summary>Client only: the lost health and the truce after a knockout when last shown.</summary>
        internal float DamageSeen { get; set; }
        internal bool FreshSeen { get; set; }

        /// <summary>Server only: where this player was in the last steps.</summary>
        internal PlayerTrail Trail { get; } = new();

        /// <summary>Server only: hits by other players that this one has not felt yet.</summary>
        internal List<Blow> Blows { get; } = new();

        /// <summary>
        /// Server only: how many steps in the past this player sees the others. That is what their client
        /// reports and one more, because others are drawn a frame after Netcode moved them, and the next
        /// command is aimed at that picture. In tests with bots, no error was then larger than a dart's radius.
        /// </summary>
        internal uint ViewDelay => connection.IsValid()
            ? connection.World.EntityManager.GetComponentData<NetworkSnapshotAck>(connection.ConnectionEntity).RemoteInterpolationDelay + 1
            : 0;

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Strikes that hit, and attacks that did, for comparing a client with the server.</summary>
        internal int Struck { get; set; }
        internal int Suffered { get; set; }
#endif

        /// <summary>
        /// Where to draw this player in LateUpdate. The transform of our own player still holds the last tick
        /// there: Netcode smooths the entity before LateUpdate, but copies that to the transform afterwards.
        /// </summary>
        public Vector3 DrawnPosition => IsOwn
            ? (Vector3)Ghost.World.EntityManager.GetComponentData<LocalToWorld>(Ghost.Entity).Position
            : transform.position;

        /// <summary>Server only: puts a new player into the world.</summary>
        internal void Spawn(Vector3 position, int slot, Connection owner)
        {
            number.Value = slot + 1;
            connection = owner;
            spawnPoint.Value = position;
            state.Value = PlayerState.At(position);
            transform.position = position;
            Shown = NetworkSession.Active.Simulation.AddPlayer(null, position);
        }

        public override void OnGhostSpawn()
        {
            NetworkSession.Active.Add(this);
        }

        public override void OnGhostDespawn()
        {
            if (NetworkSession.Active)
            {
                NetworkSession.Active.Remove(this);
                if (IsServer && Shown != null)
                {
                    NetworkSession.Active.Simulation.RemovePlayer(Shown);
                }
            }
        }

        public override void PredictionGatherInput(PredictionGatherInputContext context)
        {
            uint tick = Netcode.Tick.TickIndexForValidTick;
            NetworkedCommand next = NetworkedCommand.From(NetworkSession.Active.Source.NextCommand());
            captured = tick == capturedTick ? next.WithPressesOf(captured) : next;
            capturedTick = tick;
            input.Capture(captured);
        }

        public override void PredictionUpdate(PredictionUpdateContext context)
        {
            NetworkSession session = NetworkSession.Active;
            uint tick = Netcode.Tick.TickIndexForValidTick;
            uint ticks = (uint)Mathf.Max(1, Mathf.RoundToInt(context.TickedDeltaTime / OnlineHerd.TickTime));
            session.Herd.Prepare(tick, ticks, IsServer);
            if (IsServer)
            {
                session.Match.Step(tick, ticks);
            }

            PlayerState previous = state.Value;
            PlayerState next = previous;
            if (!session.Simulation.Advance(ref next, input.GetForCurrentTick().ToCommand(), spawnPoint.Value, context.TickedDeltaTime))
            {
                previous = next;
                Trail.Clear();
                Blows.Clear();
            }

            if (session.Match.StartsIn(tick, ticks))
            {
                previous = next = session.Herd.Return(spawnPoint.Value);
                Trail.Clear();
                Blows.Clear();
            }

            session.Herd.Meet(ref next, previous, this, tick, ticks, context.TickedDeltaTime);
            state.Value = next;
            transform.position = next.Position;
            if (IsServer)
            {
                // The creatures look for players here.
                session.Simulation.Show(Shown, previous, next, next.Position);
                Trail.Record(tick, ticks, next);
            }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (!IsServer)
            {
                Compare(tick, next.Position);
            }
#endif
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        private const int History = 256;
        private const float Noticeable = 0.001f;

        private readonly uint[] historyTicks = new uint[History];
        private readonly Vector3[] historyPositions = new Vector3[History];

        /// <summary>A replayed tick that ends somewhere else than before means that the server corrected us.</summary>
        private void Compare(uint tick, Vector3 position)
        {
            uint slot = tick % History;
            if (historyTicks[slot] == tick)
            {
                float distance = Vector3.Distance(historyPositions[slot], position);
                NetworkSession.Active.ReplayedTicks++;
                if (distance > Noticeable)
                {
                    NetworkSession.Active.CorrectedTicks++;
                    NetworkSession.Active.LargestCorrection = Mathf.Max(NetworkSession.Active.LargestCorrection, distance);
                }
            }

            historyTicks[slot] = tick;
            historyPositions[slot] = position;
        }
#endif
    }
}
