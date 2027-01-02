using System.Collections;
using System.Linq;
using Game.Core;
using Game.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Modes
{
    /// <summary>
    /// The first screen of the game. It holds the Bootstrapper back until the player chooses a mode, and
    /// covers the map until they can play. Servers and automatic runs never see it.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        private const string Scene = "Bootstrap";

        internal enum Page
        {
            Home,
            Multiplayer,
            Loadout,
            Loading,
        }

        // What the next menu opens with, because a new one is made each time the scene loads.
        private static Page firstPage;
        private static string firstMessage = "";

        private readonly MenuPage panel = new();
        private ConnectionForm connection;
        private LoadoutForm loadout;
        private Bootstrapper bootstrapper;
        private OnlineMode online;
        private Texture2D backdrop;
        private string message;
        private bool joining;

        internal Page Current { get; private set; }
        internal string Message => message;

        /// <summary>A playtest build of one scene has no menu to go back to.</summary>
        internal static bool Exists => Application.CanStreamedLevelBeLoaded(Scene);

        /// <summary>Leaves the map and opens the menu.</summary>
        /// <param name="reason">Tells the player why they are back. Empty if they wanted to.</param>
        internal static void Open(Page page, string reason = "")
        {
            firstPage = page;
            firstMessage = reason;
            SceneManager.LoadScene(Scene);
        }

        internal void FreeRoam() => Load();

        internal void Join(string address, string password)
        {
            joining = true;
            OnlineMode.JoinNext(address, password);
            Load();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            firstPage = Page.Home;
            firstMessage = "";
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Only in this scene: the previous Bootstrapper can still be alive for a frame.
            Bootstrapper found = scene.GetRootGameObjects()
                .Select(root => root.GetComponent<Bootstrapper>())
                .FirstOrDefault(candidate => candidate);
            if (!found || StartsWithoutMenu)
            {
                return;
            }

            found.Waits = true;
            var host = new GameObject(nameof(MainMenu));
            DontDestroyOnLoad(host);
            host.AddComponent<MainMenu>().bootstrapper = found;
        }

        // The Editor defines UNITY_SERVER too, after someone built the server in it.
#if UNITY_SERVER && !UNITY_EDITOR
        private static bool StartsWithoutMenu => true;
#else
        private static bool StartsWithoutMenu => OnlineMode.HasArgument("-serve") || OnlineMode.HasArgument("-join")
            || OnlineMode.HasArgument(SmokeTest.Argument);
#endif

        private void Awake()
        {
            connection = new ConnectionForm();
            loadout = new LoadoutForm();
            backdrop = Resources.Load<Texture2D>("MenuBackdrop");
            Current = firstPage;
            message = firstMessage;
            firstPage = Page.Home;
            firstMessage = "";
        }

        private void Load()
        {
            Current = Page.Loading;
            StartCoroutine(CoverUntilPlayable());
        }

        private IEnumerator CoverUntilPlayable()
        {
            bootstrapper.Waits = false;
            while (!bootstrapper.IsReady)
            {
                yield return null;
            }

            if (joining)
            {
                // If it cannot connect, OnlineMode opens a new menu, and this one leaves with the map.
                online = FindAnyObjectByType<OnlineMode>();
                while (online && !online.IsPlaying)
                {
                    yield return null;
                }
            }

            Destroy(gameObject);
        }

        private void OnGUI()
        {
            // In front of the HUD of the map behind it.
            GUI.depth = -10;
            if (backdrop)
            {
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), backdrop, ScaleMode.ScaleAndCrop, false);
            }

            bool back = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape;
            panel.Begin($"v{Application.version}", Title);
            switch (Current)
            {
                case Page.Home:
                    DrawHome();
                    break;
                case Page.Multiplayer:
                    DrawMultiplayer(back);
                    break;
                case Page.Loadout:
                    loadout.Draw(panel);
                    DrawBack(back);
                    break;
                case Page.Loading:
                    DrawLoading(back);
                    break;
            }

            panel.End();
        }

        private string Title => Current switch
        {
            Page.Multiplayer => "Multiplayer",
            Page.Loadout => "Loadout",
            Page.Loading => joining ? "Connecting..." : "Loading...",
            _ => Application.productName,
        };

        private void DrawHome()
        {
            if (panel.Entry(190f, "Free Roam"))
            {
                FreeRoam();
            }

            if (panel.Entry(302f, "Multiplayer"))
            {
                Current = Page.Multiplayer;
            }

            if (panel.Entry(414f, "Loadout"))
            {
                Current = Page.Loadout;
            }

            if (panel.Entry(526f, "Quit"))
            {
                Application.Quit();
            }
        }

        private void DrawMultiplayer(bool back)
        {
            if (connection.Draw(panel))
            {
                Join(connection.Address, connection.Password);
            }

            panel.Text(new Rect(0f, 550f, MenuPage.Width, 222f), message);
            DrawBack(back);
        }

        private void DrawBack(bool back)
        {
            if (panel.Button(new Rect(0f, 806f, 315f, 66f), "Esc   Back") || back)
            {
                GUI.FocusControl(null);
                message = "";
                Current = Page.Home;
            }
        }

        private void DrawLoading(bool back)
        {
            // The map has to load before it can connect, so only then there is something to cancel.
            if (online && (panel.Button(new Rect(0f, 806f, 315f, 66f), "Esc   Cancel") || back))
            {
                online.Leave(Page.Multiplayer);
            }
        }

        private void OnDestroy() => panel.Dispose();
    }
}
