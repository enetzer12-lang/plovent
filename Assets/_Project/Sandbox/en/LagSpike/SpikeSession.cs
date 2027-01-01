using System;
using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using Unity.Netcode;
using Unity.Networking.Transport;
using UnityEngine;

namespace Game.Sandbox.LagSpike
{
    /// <summary>Starts a server or a client from the command line, and builds the same city in both.</summary>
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
            return Quaternion.Euler(0f, id * 45f, 0f) * new Vector3(0f, 0.5f, 60f);
        }

        private void Awake()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Tuning = new MovementTuning();
            BuildCity();
            Physics.SyncTransforms();
            World = new PhysicsWorldQuery(gameObject.scene.GetPhysicsScene(), Tuning, gameObject.AddComponent<CapsuleCollider>());
            Netcode.OnConnectionEvent += OnConnection;
        }

        private void Start()
        {
            role = Argument("-spikeRole", "client");
            if (role == "client" && !Application.isBatchMode)
            {
                gameObject.AddComponent<SpikeHuman>();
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

        private void BuildCity()
        {
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(400f, 1f, 400f));
            for (int x = -5; x <= 5; x++)
            {
                for (int z = -5; z <= 5; z++)
                {
                    float height = 22f + Mathf.Abs(x * 7 + z * 13) % 5 * 6f;
                    Box(new Vector3(x * 26f + 13f, height * 0.5f, z * 26f + 13f), new Vector3(10f, height, 10f));
                }
            }
        }

        private void Box(Vector3 position, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(transform);
            box.transform.position = position;
            box.transform.localScale = size;
            if (!Application.isBatchMode)
            {
                float shade = 0.45f + Mathf.Abs(position.x * 3f + position.z * 7f) % 5f * 0.09f;
                Renderer surface = box.GetComponent<Renderer>();

                // The default material of a new primitive is not part of a build, but the prefab's is.
                surface.sharedMaterial = playerPrefab.GetComponent<Renderer>().sharedMaterial;
                surface.material.color = size.y > 1f ? new Color(shade, shade * 0.92f, shade * 0.8f) : new Color(0.3f, 0.36f, 0.3f);
            }
        }

        private static string Argument(string name, string fallback)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, name);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : fallback;
        }
    }
}
