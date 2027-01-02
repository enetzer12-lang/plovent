using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Core;
using Game.Gameplay;
using Game.Networking;
using Game.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.Modes
{
    /// <summary>
    /// Adds online play to every scene with a PrototypeSession. Online, the network steps the players, and
    /// the scene's own player, camera and HUD show the result. A dedicated server starts serving at once.
    /// </summary>
    public sealed class OnlineMode : MonoBehaviour
    {
        private const string AddressKey = "online.address";
        private const string PasswordKey = "online.password";
        private const int BatchFrameRate = 60;

        private readonly Dictionary<IOnlinePlayer, (SimulatedPlayer Player, PlayerView View)> others = new();
        private readonly Dictionary<IOnlinePlayer, (PlayerState Previous, PlayerState Current, float At)> steps = new();
        private readonly List<IOnlinePlayer> gone = new();

        private PrototypeSession session;
        private NetworkSession network;
        private PlayerView ownView;
        private CreatureSimulation creatures;
        private string originalTuning;
        private bool online;
        private string address;
        private string password;
        private GUIStyle text;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var found = FindAnyObjectByType<PrototypeSession>();
            if (found && !found.GetComponent<OnlineMode>())
            {
                found.gameObject.AddComponent<OnlineMode>().Begin(found);
            }
        }

        private void Begin(PrototypeSession ownSession)
        {
            session = ownSession;
            originalTuning = JsonUtility.ToJson(session.Simulation.Tuning);
            creatures = FindAnyObjectByType<CreatureSimulation>();
            var arena = FindAnyObjectByType<MatchArena>();
            address = PlayerPrefs.GetString(AddressKey, "");
            password = PlayerPrefs.GetString(PasswordKey, "");

            ICommandSource source = session.Input;
            if (Application.isBatchMode)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = BatchFrameRate;
            }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (HasArgument("-bot"))
            {
                InvokeRepeating(nameof(Report), 5f, 5f);
                source = Argument("-bot") switch
                {
                    "fight" => new FightingBot(() => session.Player.Current, creatures),
                    "hold" => new HoldingBot(() => session.Player.Current, arena),
                    _ => new WanderingBot(() => session.Player.Current),
                };
            }

            if (arena && HasArgument("-quick-match"))
            {
                arena.HurryForTests();
                for (int i = 0; i < creatures.HerdSize * CreatureShape.Embers.Length; i++)
                {
                    // Bots rarely finish a healthy creature in such a short match.
                    creatures.Damage(i / CreatureShape.Embers.Length, i % CreatureShape.Embers.Length, creatures.Tuning.EmberHealth * 0.8f);
                }
            }
#endif
            network = NetworkSession.Create(session.Simulation, creatures, source, arena);
            // The Editor defines UNITY_SERVER too, after someone built the server in it.
#if UNITY_SERVER && !UNITY_EDITOR
            Serve();
#else
            if (HasArgument("-serve"))
            {
                Serve();
            }
            else if (Argument("-join") is { } server)
            {
                network.Join(server, Version, PasswordFromFile() ?? "");
            }
#endif
        }

        private void Serve()
        {
            // Nobody plays on the server, so the scene's own player never starts.
            session.enabled = false;
            session.Simulation.enabled = false;
            HandOverCreatures();
            ushort port = ushort.TryParse(Argument("-port"), out ushort chosen) ? chosen : NetworkSession.DefaultPort;
            string required = PasswordFromFile();
            if (required == "")
            {
                // An empty file is a mistake, and must not open the server to everyone.
                Debug.LogError("[Server] The password file is missing or empty.");
                Application.Quit(1);
                return;
            }

            if (network.Serve(port, session.SpawnPoint, Version, required ?? ""))
            {
                if (required == null)
                {
                    Debug.LogWarning("[Server] There is no -password-file, so anyone can join.");
                }

                Debug.Log($"[Server] version {Version} is ready on port {port}");
                gameObject.AddComponent<ServerStatus>().Begin(network, Version, Argument("-state"), Argument("-notice"));
                return;
            }

            Debug.LogError($"[Server] {network.Message}");
            Application.Quit(1);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Tests can pretend to be another version.</summary>
        private static string Version => Argument("-pretend-version") ?? Application.version;

        private void Report()
        {
            PlayerState state = session.Player.Current;
            Debug.Log($"[Online] {network.Phase}, {network.Players.Count} players, ping {network.Ping:0} ms, "
                + $"corrected {network.CorrectedTicks} of {network.ReplayedTicks} ticks, largest {network.LargestCorrection * 1000f:0.0} mm, "
                + $"at {state.Position:0}, {state.Velocity.magnitude:0} m/s, {others.Count} others drawn, "
                + $"{FindObjectsByType<CreatureView>().Length} creatures, "
                + $"guessed {network.Herd.GuessedTicks} of {network.Herd.PredictedTicks} steps");
        }
#else
        private static string Version => Application.version;
#endif

        private void LateUpdate()
        {
            if (network.Phase == SessionPhase.Serving || session.Player == null)
            {
                return;
            }

            IOnlinePlayer own = null;
            foreach (IOnlinePlayer player in network.Players)
            {
                own = player.IsOwn ? player : own;
            }

            if (online != (own != null))
            {
                SwitchTo(own != null);
            }

            foreach (IOnlinePlayer player in network.Players)
            {
                (PlayerState previous, PlayerState current) = LastSteps(player);
                player.Shown = player == own ? session.Player : Other(player);
                Vector3 position = player == own ? player.DrawnPosition : network.Herd.KeepOnCreature(player, ref current);
                session.Simulation.Show(player.Shown, previous, current, position);
            }

            if (online)
            {
                network.Herd.Show();
            }

            RemoveGone();
        }

        /// <summary>
        /// Remembers the step before the current one. Most frames bring no new step. A player whose state
        /// stays the same for longer is standing still, so then both steps are equal.
        /// </summary>
        private (PlayerState Previous, PlayerState Current) LastSteps(IOnlinePlayer player)
        {
            PlayerState state = player.State;
            if (!steps.TryGetValue(player, out (PlayerState Previous, PlayerState Current, float At) last))
            {
                last = (state, state, Time.time);
            }
            else if (state.Position != last.Current.Position || state.Velocity != last.Current.Velocity)
            {
                last = (last.Current, state, Time.time);
            }
            else if (Time.time - last.At > 2f * Time.fixedDeltaTime)
            {
                last = (state, state, last.At);
            }

            steps[player] = last;
            return (last.Previous, last.Current);
        }

        /// <summary>Hands the movement over to the network, or takes it back.</summary>
        internal void SwitchTo(bool nowOnline)
        {
            online = nowOnline;
            session.Simulation.enabled = !online;
            session.AllowTuning = !online;
            if (creatures)
            {
                creatures.enabled = !online;
                if (online)
                {
                    creatures.BeginShowing();
                }
                else
                {
                    creatures.EndShowing();
                }
            }

            if (online)
            {
                JsonUtility.FromJsonOverwrite(originalTuning, session.Simulation.Tuning);
            }
            else
            {
                session.Simulation.Place(session.Player, session.SpawnPoint);
            }
        }

        /// <summary>On a server the network steps the creatures, and nobody looks at them.</summary>
        internal void HandOverCreatures()
        {
            if (creatures)
            {
                creatures.enabled = false;
            }

            // Only the components: the HUD shares its object with the creatures' colliders, which players need.
            foreach (Type part in new[] { typeof(HerdView), typeof(CombatHud) })
            {
                foreach (UnityEngine.Object found in FindObjectsByType(part))
                {
                    ((Behaviour)found).enabled = false;
                }
            }
        }

        private SimulatedPlayer Other(IOnlinePlayer player)
        {
            if (!others.TryGetValue(player, out (SimulatedPlayer Player, PlayerView View) other))
            {
                ownView = ownView ? ownView : FindAnyObjectByType<PlayerView>();
                other.Player = session.Simulation.AddPlayer(null, player.DrawnPosition);
                other.View = Instantiate(ownView);
                other.View.Bind(other.Player, session.Simulation);
                others.Add(player, other);
            }

            return other.Player;
        }

        private void RemoveGone()
        {
            gone.Clear();
            foreach (IOnlinePlayer player in others.Keys)
            {
                if (!online || !network.Players.Contains(player))
                {
                    gone.Add(player);
                }
            }

            foreach (IOnlinePlayer player in gone)
            {
                session.Simulation.RemovePlayer(others[player].Player);
                Destroy(others[player].View.gameObject);
                others.Remove(player);
            }

            if (steps.Count > network.Players.Count)
            {
                foreach (IOnlinePlayer player in steps.Keys.Where(player => !network.Players.Contains(player)).ToArray())
                {
                    steps.Remove(player);
                }
            }
        }

        private void Update()
        {
            bool menu = session.MenuOpen;
            if (!menu)
            {
                showOnline = false;
            }

            // Typing an address must not move the player.
            InputActionMap controls = InputSystem.actions.FindActionMap("Player");
            if (menu == controls.enabled && network.Phase != SessionPhase.Serving)
            {
                if (menu)
                {
                    controls.Disable();
                }
                else
                {
                    controls.Enable();
                }
            }
        }

        private const float MenuScale = 0.8f;
        private static readonly Color Paper = new Color32(248, 240, 218, 255);
        private static readonly Color Gold = new Color32(237, 210, 158, 255);
        private static readonly Color Rule = new Color32(211, 214, 195, 44);
        private GUIStyle heading;
        private GUIStyle key;
        private GUIStyle field;
        private bool showOnline;
        private Texture2D shade;

        private void OnGUI()
        {
            if (network.Phase == SessionPhase.Serving || session.Player == null)
            {
                return;
            }

            if (network.Phase == SessionPhase.Online && network.RestartsIn is { } seconds)
            {
                string when = seconds > 90f ? $"in {Mathf.CeilToInt(seconds / 60f)} minutes" : "in a moment";
                GUI.Box(new Rect(Screen.width * 0.5f - 255f, 12f, 510f, 32f),
                    $"The server restarts {when} for an update. Restart the game afterwards.");
            }

            if (!session.MenuOpen)
            {
                return;
            }

            text ??= Style(28, Paper, TextAnchor.MiddleLeft);
            heading ??= Style(68, Paper, TextAnchor.MiddleLeft);
            key ??= Style(24, Gold, TextAnchor.MiddleCenter);
            field ??= new GUIStyle(GUI.skin.textField) { fontSize = 26, alignment = TextAnchor.MiddleLeft };
            shade ??= MakeShade();
            Matrix4x4 saved = GUI.matrix;
            float scale = MenuScale * Mathf.Min(Screen.height / 1080f, Screen.width / 860f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            float left = Mathf.Min(width * 0.06f, 116f);
            float top = (height - 890f) * 0.5f;
            GUI.DrawTexture(new Rect(0f, 0f, Mathf.Max(width, 1680f / MenuScale), height), shade);
            GUI.BeginGroup(new Rect(left, top, 640f, 900f));
            GUI.Label(new Rect(0f, 0f, 160f, 36f), creatures ? "B O R G O" : "G R A P P L E", key);
            Tint(new Rect(175f, 17f, 465f, 2f), Rule);
            GUI.Label(new Rect(0f, 44f, 640f, 100f), showOnline ? "Play online" : "Controls", heading);
            if (showOnline)
            {
                DrawConnection();
            }
            else
            {
                DrawControls();
            }

            if (ActionButton(new Rect(0f, 806f, 315f, 66f), "Esc   Return to game"))
            {
                session.Resume();
            }

            if (ActionButton(new Rect(335f, 806f, 305f, 66f), showOnline ? "Controls" : "Play online"))
            {
                GUI.FocusControl(null);
                showOnline = !showOnline;
            }

            GUI.EndGroup();
            GUI.matrix = saved;
        }

        private void DrawControls()
        {
            Binding(0, "Run and steer", "W A S D");
            Binding(1, "Look", "Mouse");
            Binding(2, "Hold a grapple line", "Right click");
            Binding(3, "Jump / hold to reel in", "Space");
            Binding(4, "Restart", "R");
            Binding(5, "Toggle fullscreen", "F11");
            if (creatures)
            {
                Binding(6, "Strike an ember", "F");
                Binding(7, "Shoot a dart", "Left click");
            }

            if (online)
            {
                GUI.Label(new Rect(0f, 748f, 640f, 52f),
                    $"{network.Players.Count} of {SessionRoster.MaxPlayers} players     Ping {network.Ping:0} ms", text);
            }
        }

        private void Binding(int row, string action, string binding)
        {
            float y = 166f + row * 72f;
            GUI.Label(new Rect(0f, y, 444f, 72f), action, text);
            float width = Mathf.Max(62f, key.CalcSize(new GUIContent(binding)).x + 32f);
            var cap = new Rect(640f - width, y + 14f, width, 44f);
            Tint(cap, new Color(1f, 0.9f, 0.71f, 0.12f));
            GUI.Label(cap, binding, key);
            Tint(new Rect(0f, y + 71f, 640f, 1.5f), Rule);
        }

        private void DrawConnection()
        {
            if (network.Phase == SessionPhase.Offline)
            {
                GUI.Label(new Rect(0f, 170f, 640f, 48f), "Server address", text);
                address = GUI.TextField(new Rect(0f, 225f, 640f, 60f), address, 100, field);
                GUI.Label(new Rect(0f, 312f, 640f, 48f), "Password", text);
                password = GUI.PasswordField(new Rect(0f, 367f, 640f, 60f), password, '*', 100, field);
                GUI.enabled = !string.IsNullOrWhiteSpace(address);
                if (ActionButton(new Rect(0f, 470f, 640f, 68f), "Join"))
                {
                    PlayerPrefs.SetString(AddressKey, address.Trim());
                    PlayerPrefs.SetString(PasswordKey, password.Trim());
                    network.Join(address, Version, password.Trim());
                }

                GUI.enabled = true;
            }
            else
            {
                bool connecting = network.Phase == SessionPhase.Connecting;
                GUI.Label(new Rect(0f, 170f, 640f, 64f), connecting ? "Connecting..." : "Connected", text);
                if (ActionButton(new Rect(0f, 270f, 640f, 68f), connecting ? "Cancel" : "Leave"))
                {
                    network.End();
                }
            }

            GUI.Label(new Rect(0f, 550f, 640f, 222f), network.Message, text);
        }

        private bool ActionButton(Rect area, string caption)
        {
            bool hovered = GUI.enabled && area.Contains(Event.current.mousePosition);
            Tint(area, hovered ? new Color(1f, 0.87f, 0.64f, 0.26f) : Rule);
            return GUI.Button(area, caption, key);
        }

        private static GUIStyle Style(int size, Color color, TextAnchor align)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size, alignment = align, wordWrap = true, padding = new RectOffset(),
            };
            style.normal.textColor = color;
            style.hover.textColor = Paper;
            style.active.textColor = Color.white;
            return style;
        }

        private static void Tint(Rect area, Color color)
        {
            Color saved = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = saved;
        }

        private static Texture2D MakeShade()
        {
            var texture = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < texture.width; x++)
            {
                float opacity = Mathf.SmoothStep(0.96f, 0.16f, (x / 127f / MenuScale - 0.44f) / 0.35f);
                texture.SetPixel(x, 0, new Color(0.04f, 0.11f, 0.13f, opacity));
            }

            texture.Apply(false, true);
            return texture;
        }

        private void OnDestroy()
        {
            if (shade != null)
            {
                Destroy(shade);
            }
        }

        /// <summary>The password comes from a file, because other programs can see command lines.</summary>
        /// <returns>Null without the argument, and an empty text if the file is missing or empty.</returns>
        private static string PasswordFromFile()
        {
            string path = Argument("-password-file");
            if (path == null)
            {
                return null;
            }

            try
            {
                return File.ReadAllText(path).Trim();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogError($"{path}: {exception.Message}");
                return "";
            }
        }

        private static bool HasArgument(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        private static string Argument(string name)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, name);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
        }
    }
}
