using System;
using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using Unity.Netcode;
using Unity.Networking.Transport;
using UnityEngine;

namespace Game.Sandbox.LagSpike
{
    /// <summary>Starts a server or a client from the command line, and measures in both.</summary>
    public sealed class SpikeSession : MonoBehaviour
    {
        private const float WarmUp = 5f;

        [SerializeField] private GameObject playerPrefab;

        private readonly Dictionary<int, GameObject> players = new();
        private string role;
        private string report;
        private float duration;
        private float started = -1f;
        private float retryAt = -1f;
        private Vector3 lastPosition;

        public static MovementTuning Tuning { get; private set; }
        public static IWorldQuery World { get; private set; }

        public static Vector3 SpawnPoint(int id)
        {
            // A ring on the parade ground, which is clear of houses.
            return new Vector3(6f, 0.5f, -90f) + Quaternion.Euler(0f, id * 45f, 0f) * new Vector3(0f, 0f, 10f);
        }

        private void Awake()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Tuning = new MovementTuning();
            World = new PhysicsWorldQuery(gameObject.scene.GetPhysicsScene(), Tuning, gameObject.AddComponent<CapsuleCollider>());
            Netcode.OnConnectionEvent += OnConnection;
        }

        private void Start()
        {
            role = Argument("-spikeRole", "client");
            SpikeStats.MapHash = HashMap(out SpikeStats.MapVertices);
            Debug.Log($"[Spike] map {SpikeStats.MapHash}, {SpikeStats.MapVertices} vertices");
            if (role == "client" && !Application.isBatchMode)
            {
                gameObject.AddComponent<SpikeHuman>().Autopilot = Argument("-spikeAutopilot", "0") == "1";
                if (Argument("-spikeTrace", "") != "")
                {
                    gameObject.AddComponent<SpikeTrace>().Path = Argument("-spikeTrace", "");
                }

                Application.targetFrameRate = -1;
                QualitySettings.vSyncCount = 1;
            }

            report = Argument("-spikeReport", "");
            duration = float.Parse(Argument("-spikeSeconds", "30"));
            ushort port = ushort.Parse(Argument("-spikePort", "7979"));
            if (role == "server")
            {
                // A wrong value on purpose proves that the measurement notices corrections.
                Tuning.Gravity = float.Parse(Argument("-spikeGravity", Tuning.Gravity.ToString()));
                bool listening = Netcode.Listen(NetworkEndpoint.AnyIpv4.WithPort(port));
                Debug.Log($"[Spike] listening on {port}: {listening}");
            }
            else
            {
                Connect();
            }
        }

        private static void Connect()
        {
            SpikeStats.ConnectAttempts++;
            Netcode.Connect(NetworkEndpoint.Parse(Argument("-spikeAddress", "127.0.0.1"), ushort.Parse(Argument("-spikePort", "7979"))));
        }

        private void OnDestroy()
        {
            Netcode.OnConnectionEvent -= OnConnection;
        }

        private void OnConnection(Connection connection, NetcodeConnectionEvent change)
        {
            Debug.Log($"[Spike] {role} connection {change.Id.Value}: {change.State} {change.DisconnectReason}");
            if (role != "server")
            {
                // A lost packet during the handshake can end the attempt for good, so try again.
                if (change.State == ConnectionState.State.Disconnected && started < 0f)
                {
                    retryAt = Time.realtimeSinceStartup + 1f;
                }

                return;
            }

            if (change.State == ConnectionState.State.Disconnected && players.Remove(change.Id.Value, out GameObject gone))
            {
                Destroy(gone);
            }
            else if (change.State == ConnectionState.State.Connected)
            {
                int id = connection.NetworkId.Value;
                GameObject player = Instantiate(playerPrefab, SpawnPoint(id), Quaternion.identity);
                player.GetComponent<GhostObject>().OwnerNetworkId = connection.NetworkId;
                player.GetComponent<SpikePlayer>().Place(SpawnPoint(id));
                players[id] = player;
            }
        }

        private void Update()
        {
            // Time counts from the first player on, so that loading does not shorten the measurement.
            if (started < 0f)
            {
                if (retryAt > 0f && Time.realtimeSinceStartup > retryAt)
                {
                    retryAt = -1f;
                    Connect();
                }

                if (SpikePlayer.All.Count > 0)
                {
                    started = Time.realtimeSinceStartup;
                }

                return;
            }

            float elapsed = Time.realtimeSinceStartup - started;
            if (elapsed < WarmUp)
            {
                SpikeStats.Corrections.Clear();
                SpikeStats.MotorTicks = SpikeStats.MotorSteps = SpikeStats.Replays = 0;
                SpikeStats.RemoteFrames = SpikeStats.RemoteJumps = 0;
                SpikeStats.RemoteDistance = 0;
                return;
            }

            Measure();

            // No duration means: keep running until someone stops it.
            if (duration > 0f && elapsed > WarmUp + duration)
            {
                SpikeStats.Write(report, role, duration);
                Debug.Log("[Spike] report written");
                Netcode.Shutdown();
                Application.Quit(0);
                enabled = false;
            }
        }

        private void Measure()
        {
            SpikeStats.Frames++;
            SpikeStats.MaxPlayers = Mathf.Max(SpikeStats.MaxPlayers, SpikePlayer.All.Count);
            if (role == "server")
            {
                return;
            }

            SpikeStats.Rtt.Add(Netcode.LocalConnection.RTT);
            SpikePlayer own = SpikePlayer.All.Find(player => player.CanWriteState);
            if (own == null)
            {
                return;
            }

            PlayerState state = own.State;
            if (lastPosition != default)
            {
                SpikeStats.LocalDistance += Vector3.Distance(lastPosition, state.Position);
            }

            lastPosition = state.Position;
            SpikeStats.TopSpeed = Mathf.Max(SpikeStats.TopSpeed, state.Velocity.magnitude);
            SpikeStats.LineFrames += state.AnyLineAttached ? 1 : 0;
        }

        /// <summary>A fingerprint of the exact collision mesh, to compare the server's map with each client's.</summary>
        private static string HashMap(out int vertices)
        {
            ulong hash = 14695981039346656037;
            vertices = 0;
            foreach (MeshCollider surface in FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
            {
                Mesh mesh = surface.sharedMesh;
                foreach (Vector3 vertex in mesh.vertices)
                {
                    Add(ref hash, BitConverter.SingleToInt32Bits(vertex.x));
                    Add(ref hash, BitConverter.SingleToInt32Bits(vertex.y));
                    Add(ref hash, BitConverter.SingleToInt32Bits(vertex.z));
                }

                foreach (int index in mesh.triangles)
                {
                    Add(ref hash, index);
                }

                vertices += mesh.vertexCount;
            }

            return hash.ToString("x16");
        }

        private static void Add(ref ulong hash, int value)
        {
            hash = (hash ^ (uint)value) * 1099511628211;
        }

        private static string Argument(string name, string fallback)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, name);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : fallback;
        }
    }
}
