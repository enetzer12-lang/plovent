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
        private const int BatchFrameRate = 60;

        private readonly Dictionary<IOnlinePlayer, (SimulatedPlayer Player, PlayerView View)> others = new();
        private readonly Dictionary<IOnlinePlayer, (PlayerState Previous, PlayerState Current, float At)> steps = new();
        private readonly List<IOnlinePlayer> gone = new();
        private readonly MenuPage page = new();

        /// <summary>What the Esc menu shows.</summary>
        private enum Tab
        {
            Controls,
            Loadout,
            Online,
        }

        private static (string Address, string Password)? joinNext;

        private PrototypeSession session;
        private NetworkSession network;
        private PlayerView ownView;
        private CreatureSimulation creatures;
        private string originalTuning;
        private bool online;
        private bool fromMenu;
        private Tab tab;
        private ConnectionForm connection;
        private LoadoutForm loadout;

        /// <summary>True while the local player is on a server.</summary>
        internal bool IsPlaying => online;

        /// <summary>
        /// The next scene joins this server before its player appears. When that session ends, for whatever
        /// reason, the main menu opens again.
        /// </summary>
        internal static void JoinNext(string address, string password) => joinNext = (address, password);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            joinNext = null;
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
            connection = new ConnectionForm();
            loadout = new LoadoutForm();

            // Tests run in batch mode, and must not depend on what somebody chose on this computer.
            session.Input.Loadout = Application.isBatchMode ? default : loadout.Loadout;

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
                    "duel" => new DuelingBot(() => session.Player, session.Simulation, creatures.Tuning),
                    "hold" => new HoldingBot(() => session.Player.Current, arena),
                    _ => new WanderingBot(() => session.Player.Current),
                };
                source = new EquippedBot(source, LoadoutForm.Parse(Argument("-loadout") ?? nameof(MeleeWeapon.TwinBlades)));
            }

            if (arena && HasArgument("-quick-match"))
            {
                arena.HurryForTests();
                for (int i = 0; i < creatures.Creatures.Count; i++)
                {
                    // Bots rarely finish a healthy creature in such a short match.
                    CreatureState creature = creatures.Creatures[i].Current;
                    for (int ember = 0; ember < creature.Body.Embers.Count; ember++)
                    {
                        creatures.Damage(i, ember, creature.Embers[ember] * 0.8f);
                    }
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
            else if (joinNext is { } chosen)
            {
                // Otherwise the player would already run around alone behind the menu.
                fromMenu = true;
                session.enabled = false;
                network.Join(chosen.Address, Version, chosen.Password);
            }

            joinNext = null;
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
                session.Simulation.RefreshTuning();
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
            if (fromMenu && network.Phase == SessionPhase.Offline)
            {
                Leave(MainMenu.Page.Multiplayer, network.Message);
                return;
            }

            if (fromMenu && !session.enabled && network.Players.Any(player => player.IsOwn))
            {
                session.enabled = true;
            }

            bool menu = session.MenuOpen || !session.enabled;
            if (!menu)
            {
                tab = Tab.Controls;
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

        /// <summary>Ends the session, if there is one, and goes back to the main menu.</summary>
        internal void Leave(MainMenu.Page next, string reason = "")
        {
            fromMenu = false;
            if (network.Phase != SessionPhase.Offline)
            {
                network.End();
            }

            MainMenu.Open(next, reason);
        }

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

            page.Begin(creatures ? "B O R G O" : "G R A P P L E", NameOf(tab));
            switch (tab)
            {
                case Tab.Controls:
                    DrawControls();
                    break;
                case Tab.Loadout:
                    loadout.Draw(page);
                    session.Input.Loadout = loadout.Loadout;
                    break;
                case Tab.Online:
                    DrawConnection();
                    break;
            }

            if (page.Button(new Rect(0f, 806f, 208f, 66f), "Esc   Return"))
            {
                session.Resume();
            }

            // Buttons for the two pages that are not open.
            Tab open = tab;
            float x = 216f;
            foreach (Tab other in new[] { Tab.Controls, Tab.Loadout, Tab.Online })
            {
                if (other == open || (other == Tab.Loadout && !creatures))
                {
                    continue;
                }

                if (page.Button(new Rect(x, 806f, 208f, 66f), NameOf(other)))
                {
                    GUI.FocusControl(null);
                    tab = other;
                }

                x += 216f;
            }

            if (MainMenu.Exists && page.Button(new Rect(0f, 892f, MenuPage.Width, 66f), "Main menu"))
            {
                Leave(MainMenu.Page.Home);
            }

            page.End();
        }

        private static string NameOf(Tab tab) => tab switch
        {
            Tab.Loadout => "Loadout",
            Tab.Online => "Play online",
            _ => "Controls",
        };

        private void DrawControls()
        {
            page.Binding(0, "Run and steer", "W A S D");
            page.Binding(1, "Look", "Mouse");
            page.Binding(2, "Hold a grapple line", "Right click");
            page.Binding(3, "Jump / hold to reel in", "Space");
            page.Binding(4, "Restart", "R");
            page.Binding(5, "Toggle fullscreen", "F11");
            if (creatures)
            {
                page.Binding(6, "Strike", "F");
                page.Binding(7, "Shoot", "Left click");
            }

            page.Binding(creatures ? 8 : 6, "Dash left / right", "Q / E");

            if (online)
            {
                page.Text(new Rect(0f, 748f, MenuPage.Width, 52f),
                    $"{network.Players.Count} of {SessionRoster.MaxPlayers} players     Ping {network.Ping:0} ms");
            }
        }

        private void DrawConnection()
        {
            if (network.Phase == SessionPhase.Offline)
            {
                if (connection.Draw(page))
                {
                    network.Join(connection.Address, Version, connection.Password);
                }
            }
            else
            {
                bool connecting = network.Phase == SessionPhase.Connecting;
                page.Text(new Rect(0f, 170f, MenuPage.Width, 64f), connecting ? "Connecting..." : "Connected");
                if (page.Button(new Rect(0f, 270f, MenuPage.Width, 68f), connecting ? "Cancel" : "Leave"))
                {
                    network.End();
                }
            }

            page.Text(new Rect(0f, 550f, MenuPage.Width, 222f), network.Message);
        }

        private void OnDestroy() => page.Dispose();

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

        internal static bool HasArgument(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        private static string Argument(string name)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, name);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
        }
    }
}
