using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation
{
    /// <summary>
    /// Starts the game fullscreen, and lets F11 switch to a window and back. Unity remembers the last
    /// window mode per computer, so without this an automated run in a small window would decide how
    /// the next normal start looks.
    /// </summary>
    public sealed class DisplayMode : MonoBehaviour
    {
        private const string FullscreenArgument = "-screen-fullscreen";
        private const float WindowPart = 0.7f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Application.isEditor)
            {
                return;
            }

            var host = new GameObject(nameof(DisplayMode));
            DontDestroyOnLoad(host);
            host.AddComponent<DisplayMode>();

            // Whoever starts the game with an explicit mode, such as the build tools, gets that mode.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), FullscreenArgument) < 0)
            {
                Apply(fullscreen: true);
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame)
            {
                Apply(!Screen.fullScreen);
            }
        }

        private static void Apply(bool fullscreen)
        {
            int width = Display.main.systemWidth;
            int height = Display.main.systemHeight;
            if (fullscreen)
            {
                Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution((int)(width * WindowPart), (int)(height * WindowPart), FullScreenMode.Windowed);
            }
        }
    }
}
