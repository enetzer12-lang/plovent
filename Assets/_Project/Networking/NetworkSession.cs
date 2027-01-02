using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Game.Core;
using Game.Gameplay;
using Unity.Collections;
using Unity.Entities;
using Unity.Netcode;
using Unity.Networking.Transport;
using UnityEngine;

namespace Game.Networking
{
    public enum SessionPhase
    {
        Offline,
        Connecting,
        Online,
        Serving,
    }

    /// <summary>
    /// Runs one multiplayer session, either as the dedicated server or as a client of it.
    /// The movement rules and the world come from a PlayerSimulation that does not step by itself.
    /// </summary>
    public sealed class NetworkSession : MonoBehaviour
    {
        public const ushort DefaultPort = 7979;

        private const int MaxAttempts = 5;
        private const float RetryDelay = 1f;
        private const float SpawnRadius = 1.5f;

        // The reason for a refusal has to arrive before the connection closes.
        private const float RefusalDelay = 1f;

        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private NetworkedCreature creaturePrefab;
        [SerializeField] private NetworkedMatch matchPrefab;

        private readonly SessionRoster roster = new();
        private readonly Dictionary<ulong, GameObject> spawned = new();
        private readonly List<(Connection Connection, float At)> refused = new();
        private readonly Dictionary<Entity, (Connection Connection, string Challenge)> challenged = new();
        private readonly List<NetworkedPlayer> players = new();
        private NetworkEndpoint endpoint;
        private Vector3 spawnCentre;
        private int version;
        private string password = "";
        private int attempts;
        private float retryAt;
        private string lostBecause;
        private bool turnedAway;
        private float? restartAt;

        public static NetworkSession Active { get; private set; }

        public SessionPhase Phase { get; private set; }

        /// <summary>Why the last session ended or could not start, for the player. Empty if there is nothing to say.</summary>
        public string Message { get; private set; } = "";

        public IReadOnlyList<IOnlinePlayer> Players => players;
        public PlayerSimulation Simulation { get; private set; }
        public ICommandSource Source { get; private set; }

        /// <summary>The creatures of this session. Empty in a scene without any.</summary>
        public OnlineHerd Herd { get; private set; }

        /// <summary>The match of this session. Empty in a scene without an arena.</summary>
        public OnlineMatch Match { get; private set; }

        internal IReadOnlyList<NetworkedPlayer> OnlinePlayers => players;

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>How many predicted ticks were replayed, how many of them changed, and by how many metres at most.</summary>
        public int ReplayedTicks { get; internal set; }
        public int CorrectedTicks { get; internal set; }
        public float LargestCorrection { get; internal set; }
#endif

        /// <summary>People the server has let in. Only the server knows this.</summary>
        public int PlayerCount => roster.Count;

        /// <summary>Seconds until the server restarts for an update, or null if none is planned.</summary>
        public float? RestartsIn => restartAt is { } at ? Mathf.Max(0f, at - Time.unscaledTime) : null;

        /// <summary>Round trip to the server in milliseconds.</summary>
        public float Ping => Phase == SessionPhase.Online ? Netcode.LocalConnection.RTT : 0f;

        /// <param name="creatures">The scene's herd, or null if it has none.</param>
        /// <param name="source">Commands of the local player. A server has none.</param>
        /// <param name="arena">The scene's rules for matches, or null if it has none.</param>
        public static NetworkSession Create(PlayerSimulation simulation, CreatureSimulation creatures, ICommandSource source,
            MatchArena arena)
        {
            NetworkSession session = Instantiate(Resources.Load<NetworkSession>("NetworkSession"));
            session.Simulation = simulation;
            session.Source = source;
            session.Herd = new OnlineHerd(simulation, creatures);
            session.Match = new OnlineMatch(arena, creatures);
            return session;
        }

        /// <summary>Players start in a small ring, so that nobody appears inside someone else.</summary>
        public static Vector3 SpawnOffset(int slot)
        {
            return Quaternion.Euler(0f, slot * 360f / SessionRoster.MaxPlayers, 0f) * Vector3.forward * SpawnRadius;
        }

        /// <param name="sessionPassword">What players have to know. Empty lets everyone in.</param>
        public bool Serve(ushort port, Vector3 spawn, string gameVersion, string sessionPassword)
        {
            spawnCentre = spawn;
            version = VersionNumber(gameVersion);
            password = sessionPassword;
            if (ClientServerBootstrap.ServerWorld is not { IsCreated: true })
            {
                ClientServerBootstrap.CreateServerWorld("Server");
            }

            RequireApproval(ClientServerBootstrap.ServerWorld);
            if (!Netcode.Listen(NetworkEndpoint.AnyIpv4.WithPort(port)))
            {
                Message = $"Port {port} cannot be used.";
                return false;
            }

            TellVersion(ClientServerBootstrap.ServerWorld);
            Phase = SessionPhase.Serving;
            for (int i = 0; i < Herd.Size; i++)
            {
                Instantiate(creaturePrefab).SetNumber(i);
            }

            Instantiate(matchPrefab);

            return true;
        }

        /// <param name="address">A name or an IPv4 address, with or without a port.</param>
        public async void Join(string address, string gameVersion, string sessionPassword)
        {
            if (Phase != SessionPhase.Offline)
            {
                return;
            }

            Phase = SessionPhase.Connecting;
            Message = "";
            attempts = 0;
            turnedAway = false;
            password = sessionPassword;
            version = VersionNumber(gameVersion);
            NetworkEndpoint? found = await Resolve(address);
            if (this == null || Phase != SessionPhase.Connecting)
            {
                return;
            }

            if (found == null)
            {
                End($"Cannot find the server \"{address}\".");
                return;
            }

            endpoint = found.Value;
            Connect();
        }

        /// <summary>Server only: tells every player when the server will restart.</summary>
        public void AnnounceRestart(int seconds)
        {
            Netcode.RPC.Invoke(new RestartNotice { Seconds = seconds }, Netcode.AllConnections);
        }

        /// <summary>Ends the session, whatever it is doing.</summary>
        public void End(string reason = "")
        {
            Phase = SessionPhase.Offline;
            Message = reason;
            if (reason.Length > 0)
            {
                Debug.Log($"[Online] {reason}");
            }

            retryAt = 0f;
            lostBecause = null;
            restartAt = null;
            Netcode.Shutdown();
            players.Clear();
            Herd.Clear();
            Match.Clear();
        }

        internal void Add(NetworkedPlayer player) => players.Add(player);

        internal void Remove(NetworkedPlayer player) => players.Remove(player);

        private static async Task<NetworkEndpoint?> Resolve(string address)
        {
            string[] parts = address.Trim().Split(':');
            ushort port = DefaultPort;
            if (parts[0].Length == 0 || parts.Length > 2 || (parts.Length == 2 && !ushort.TryParse(parts[1], out port)))
            {
                return null;
            }

            try
            {
                IPAddress ip = (await Dns.GetHostAddressesAsync(parts[0]))
                    .FirstOrDefault(candidate => candidate.AddressFamily == AddressFamily.InterNetwork);
                return ip == null ? null : NetworkEndpoint.Parse(ip.ToString(), port);
            }
            catch (Exception exception) when (exception is SocketException or ArgumentException)
            {
                return null;
            }
        }

        /// <summary>string.GetHashCode differs between runs, and both sides need the same number.</summary>
        private static int VersionNumber(string text)
        {
            unchecked
            {
                return text.Aggregate((int)2166136261, (hash, letter) => (hash ^ letter) * 16777619);
            }
        }

        /// <summary>Netcode refuses a connection when these numbers differ.</summary>
        private void TellVersion(NetcodeWorld world)
        {
            world.EntityManager.CreateSingleton(new GameProtocolVersion { Version = version });
        }

        /// <summary>Without approval a connection gets no player, sees nobody and can only send password messages.</summary>
        private static void RequireApproval(NetcodeWorld world)
        {
            using EntityQuery query = world.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<NetworkStreamDriver>());
            query.GetSingletonRW<NetworkStreamDriver>().ValueRW.RequireConnectionApproval = true;
        }

        private void Awake()
        {
            Active = this;
            // Otherwise every new world connects or listens by itself, before it can ask for approval.
            ClientServerBootstrap.AutoConnectPort = 0;
            Netcode.RegisterPrefab(playerPrefab);
            Netcode.RegisterPrefab(creaturePrefab.gameObject);
            Netcode.RegisterPrefab(matchPrefab.gameObject);
            Netcode.OnConnectionEvent += OnConnection;
        }

        private void OnDestroy()
        {
            Netcode.OnConnectionEvent -= OnConnection;
            Active = null;
            if (Phase != SessionPhase.Offline)
            {
                Netcode.Shutdown();
            }
        }

        private void Update()
        {
            if (lostBecause != null)
            {
                End(lostBecause);
                return;
            }

            if (Phase == SessionPhase.Connecting && retryAt > 0f && Time.unscaledTime > retryAt)
            {
                retryAt = 0f;
                Netcode.Shutdown();
                Connect();
            }

            if (Phase == SessionPhase.Serving)
            {
                CheckAnswers();
                CloseRefused();
            }
            else if (Phase != SessionPhase.Offline)
            {
                if (Phase == SessionPhase.Connecting && !AnswerChallenge())
                {
                    End(password.Length == 0 ? "This server needs a password." : "The password is wrong.");
                    return;
                }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
                Match.Log();
#endif
                foreach (RestartNotice notice in Netcode.RPC.Query<RestartNotice>())
                {
                    restartAt = Time.unscaledTime + notice.Seconds;
                }

                foreach (SessionFull full in Netcode.RPC.Query<SessionFull>())
                {
                    End($"The server is full: {full.MaxPlayers} players are already in.");
                    return;
                }
            }
        }

        private void Connect()
        {
            attempts++;
            if (ClientServerBootstrap.ClientWorld is not { IsCreated: true })
            {
                ClientServerBootstrap.CreateClientWorld("Client");
            }

            RequireApproval(ClientServerBootstrap.ClientWorld);
            Netcode.Connect(endpoint);
            TellVersion(ClientServerBootstrap.ClientWorld);
        }

        private void OnConnection(Connection connection, NetcodeConnectionEvent change)
        {
            if (Phase == SessionPhase.Serving)
            {
                OnClient(connection, change);
            }
            else if (Phase == SessionPhase.Connecting && change.State == ConnectionState.State.Connected)
            {
                Phase = SessionPhase.Online;
                Debug.Log($"[Online] connected at attempt {attempts}");
            }
            else if (Phase != SessionPhase.Offline && change.State == ConnectionState.State.Disconnected)
            {
                OnLost(change.DisconnectReason);
            }
        }

        private void OnLost(NetworkStreamDisconnectReason reason)
        {
            // Netcode reports a version mismatch as InvalidRpc. If the server notices it first, it just hangs up.
            bool otherVersion = reason is NetworkStreamDisconnectReason.BadProtocolVersion or NetworkStreamDisconnectReason.InvalidRpc;
            turnedAway |= reason == NetworkStreamDisconnectReason.ClosedByRemote;
            if (Phase == SessionPhase.Connecting && !otherVersion && attempts < MaxAttempts)
            {
                // A lost packet during the handshake can end an attempt for good, so start over.
                retryAt = Time.unscaledTime + RetryDelay;
                return;
            }

            // Netcode is still inside its own update here, so Update ends the session afterwards.
            lostBecause = otherVersion || (turnedAway && Phase == SessionPhase.Connecting) ? "The server runs another version. Restart the game to update it, or try again later."
                : Phase == SessionPhase.Online && restartAt != null ? "The server is being updated. Restart the game to update it too."
                : Phase == SessionPhase.Online ? "The connection to the server was lost."
                : "The server does not answer.";
        }

        private void OnClient(Connection connection, NetcodeConnectionEvent change)
        {
            if (change.State == ConnectionState.State.Approval)
            {
                string challenge = SessionPassword.NewChallenge();
                challenged[change.ConnectionEntity] = (connection, challenge);
                Send(new PasswordChallenge { Challenge = challenge }, connection.World, change.ConnectionEntity);
                return;
            }

            if (change.State == ConnectionState.State.Disconnected)
            {
                challenged.Remove(change.ConnectionEntity);
            }

            ulong id = (ulong)change.Id.Value;
            if (change.State == ConnectionState.State.Connected)
            {
                if (!roster.TryJoin(id, out int slot))
                {
                    Debug.Log($"[Server] refused connection {id}: full");
                    Netcode.RPC.Invoke(new SessionFull { MaxPlayers = SessionRoster.MaxPlayers }, connection);
                    refused.Add((connection, Time.unscaledTime + RefusalDelay));
                    return;
                }

                Vector3 position = spawnCentre + SpawnOffset(slot);
                GameObject player = Instantiate(playerPrefab, position, Quaternion.identity);
                player.GetComponent<GhostObject>().OwnerNetworkId = connection.NetworkId;
                player.GetComponent<NetworkedPlayer>().Spawn(position, slot, connection);
                spawned[id] = player;
                Debug.Log($"[Server] player {id} joined in slot {slot}, {roster.Count} of {SessionRoster.MaxPlayers}");
            }
            else if (change.State == ConnectionState.State.Disconnected && roster.Leave(id))
            {
                Destroy(spawned[id]);
                spawned.Remove(id);
                Debug.Log($"[Server] player {id} left ({change.DisconnectReason}), {roster.Count} of {SessionRoster.MaxPlayers}");
            }
        }

        /// <summary>Server only: lets in everyone who proved the password, once per challenge.</summary>
        private void CheckAnswers()
        {
            EntityManager entities = ClientServerBootstrap.ServerWorld.EntityManager;
            foreach ((PasswordAnswer answer, Entity from) in Receive<PasswordAnswer>(entities))
            {
                if (!challenged.Remove(from, out (Connection Connection, string Challenge) asked) || !entities.Exists(from))
                {
                    continue;
                }

                if (password.Length == 0 || SessionPassword.IsProof(answer.Proof.ToString(), password, asked.Challenge))
                {
                    entities.AddComponent<ConnectionApproved>(from);
                    continue;
                }

                Debug.Log("[Server] refused a connection: wrong password");
                Send(new PasswordRefused(), asked.Connection.World, from);
                refused.Add((asked.Connection, Time.unscaledTime + RefusalDelay));
            }
        }

        /// <summary>Client only.</summary>
        /// <returns>False if the server refused the password.</returns>
        private bool AnswerChallenge()
        {
            NetcodeWorld world = ClientServerBootstrap.ClientWorld;
            if (world is not { IsCreated: true })
            {
                return true;
            }

            foreach ((PasswordChallenge asked, Entity from) in Receive<PasswordChallenge>(world.EntityManager))
            {
                Send(new PasswordAnswer { Proof = SessionPassword.Prove(password, asked.Challenge.ToString()) }, world, from);
            }

            return Receive<PasswordRefused>(world.EntityManager).Count == 0;
        }

        private static void Send<T>(T message, NetcodeWorld world, Entity connection) where T : unmanaged, IApprovalRpcCommand
        {
            Entity request = world.EntityManager.CreateEntity();
            world.EntityManager.AddComponentData(request, message);
            world.EntityManager.AddComponentData(request, new SendRpcCommandRequest { TargetConnection = connection });
        }

        /// <summary>Takes the received messages of one kind. Netcode.RPC.Query cannot read approval messages.</summary>
        private static List<(T Message, Entity From)> Receive<T>(EntityManager entities) where T : unmanaged, IApprovalRpcCommand
        {
            var received = new List<(T, Entity)>();
            using EntityQuery query = entities.CreateEntityQuery(ComponentType.ReadOnly<T>(), ComponentType.ReadOnly<ReceiveRpcCommandRequest>());
            using NativeArray<Entity> messages = query.ToEntityArray(Allocator.Temp);
            foreach (Entity message in messages)
            {
                T content = ComponentType.ReadOnly<T>().IsZeroSized ? default : entities.GetComponentData<T>(message);
                received.Add((content, entities.GetComponentData<ReceiveRpcCommandRequest>(message).SourceConnection));
                entities.DestroyEntity(message);
            }

            return received;
        }

        private void CloseRefused()
        {
            for (int i = refused.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime > refused[i].At)
                {
                    if (refused[i].Connection.IsValid())
                    {
                        refused[i].Connection.RequestDisconnect();
                    }

                    refused.RemoveAt(i);
                }
            }
        }
    }
}
