using System;
using System.Collections;
using Game.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Presentation
{
    /// <summary>
    /// Entry point of the Bootstrap scene. It opens the next shipped scene and reports when that one
    /// is running; gameplay does not belong here.
    /// </summary>
    public sealed class Bootstrapper : MonoBehaviour
    {
        private const int FirstPlayableScene = 1;

        /// <summary>True once the first playable scene is running.</summary>
        public bool IsReady { get; private set; }

        /// <summary>While this is on, the next scene does not open. The main menu sets it before Start.</summary>
        public bool Waits { get; set; }

        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            while (Waits)
            {
                yield return null;
            }

            yield return SceneManager.LoadSceneAsync(FirstPlayableScene, LoadSceneMode.Single);

            // One more frame, so that everything in the scene has started.
            yield return null;

            IsReady = true;
            Debug.Log($"{SmokeTest.ReadyMarker}: {SceneManager.GetActiveScene().name}, version {Application.version}");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), SmokeTest.Argument) >= 0)
            {
                Application.Quit(0);
            }

            Destroy(gameObject);
        }
    }
}
